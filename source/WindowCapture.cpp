// Windows Graphics Capture for one HWND. stdout is packed BGRA video.
// stderr carries the dimensions and errors. Any input requests a clean stop.
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <atomic>
#include <memory>
#include <thread>
#include <vector>

using namespace winrt;
using namespace winrt::Windows::Graphics::Capture;
using namespace winrt::Windows::Graphics::DirectX;
using namespace winrt::Windows::Graphics::DirectX::Direct3D11;
using Access = ::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess;

static int fail(const char* reason) {
    fprintf(stderr,"%s\n",reason);
    return 1;
}

static bool sameWindow(HWND window, DWORD pid) {
    DWORD owner=0;
    return GetWindowThreadProcessId(window,&owner) && owner==pid;
}

using Size = winrt::Windows::Graphics::SizeInt32;

// The pipe and MP4 keep the first real frame's dimensions. The source pool
// changes independently. Sample pixel centers to preserve sharp DOS artwork.
struct Canvas {
    Size size{};
    std::vector<uint32_t> pixels;
    std::vector<int> columns;
    void update(const D3D11_MAPPED_SUBRESOURCE& map, Size source) {
        if(pixels.empty()) {
            size=source;
            pixels.resize(size_t(size.Width)*size.Height);
            columns.resize(size.Width);
        }
        const int w=size.Width, h=size.Height;
        const auto base=static_cast<const BYTE*>(map.pData);
        if(w==source.Width && h==source.Height) {
            for(int y=0;y<h;y++)
                memcpy(pixels.data()+size_t(y)*w,base+size_t(y)*map.RowPitch,size_t(w)*4);
            return;
        }
        int fitW=std::clamp(source.Width*h/source.Height,1,w);
        int fitH=std::clamp(source.Height*w/source.Width,1,h);
        int left=(w-fitW)/2, top=(h-fitH)/2;
        std::fill(pixels.begin(),pixels.end(),0xff000000u);
        for(int x=0;x<fitW;x++)columns[x]=((2*x+1)*source.Width)/(2*fitW);
        for(int y=0;y<fitH;y++) {
            int sy=((2*y+1)*source.Height)/(2*fitH);
            auto row=reinterpret_cast<const uint32_t*>(base+size_t(sy)*map.RowPitch);
            auto dest=pixels.data()+size_t(y+top)*w+left;
            for(int x=0;x<fitW;x++)dest[x]=row[columns[x]];
        }
    }
};

static int capture(HWND window,DWORD pid,int fps,bool cursor) {
    if(!GraphicsCaptureSession::IsSupported()) return fail("Windows capture is unavailable. Try classic Window capture.");
    if(!sameWindow(window,pid)) return fail("The selected window closed. Refresh applications.");
    auto factory=get_activation_factory<GraphicsCaptureItem,IGraphicsCaptureItemInterop>();
    GraphicsCaptureItem item{nullptr};
    check_hresult(factory->CreateForWindow(window,guid_of<GraphicsCaptureItem>(),put_abi(item)));
    if(!sameWindow(window,pid)) return fail("The selected window changed. Refresh applications.");
    auto closed=std::make_shared<std::atomic_bool>(false);
    auto subscription=item.Closed(auto_revoke,[closed](auto&&,auto&&){closed->store(true);});
    auto size=item.Size();
    if(size.Width<2 || size.Height<2 || size.Width>16384 || size.Height>16384)
        return fail("Restore the selected window to a supported size.");
    com_ptr<ID3D11Device> device;
    com_ptr<ID3D11DeviceContext> context;
    check_hresult(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
        nullptr,0,D3D11_SDK_VERSION,device.put(),nullptr,context.put()));
    IDirect3DDevice projected{nullptr};
    check_hresult(CreateDirect3D11DeviceFromDXGIDevice(device.as<IDXGIDevice>().get(),
        reinterpret_cast<IInspectable**>(put_abi(projected))));
    auto pool=Direct3D11CaptureFramePool::CreateFreeThreaded(projected,
        DirectXPixelFormat::B8G8R8A8UIntNormalized,2,size);
    auto session=pool.CreateCaptureSession(item);
    session.IsCursorCaptureEnabled(cursor);

    D3D11_TEXTURE2D_DESC desc{};
    desc.Width=size.Width; desc.Height=size.Height;
    desc.MipLevels=desc.ArraySize=desc.SampleDesc.Count=1;
    desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
    desc.Usage=D3D11_USAGE_STAGING; desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
    com_ptr<ID3D11Texture2D> staging;
    Canvas canvas;
    using Clock=std::chrono::steady_clock;
    const auto period=std::chrono::nanoseconds(1000000000/fps);
    bool ready=false;
    session.StartCapture();
    auto next=Clock::now();
    const auto deadline=next+std::chrono::seconds(6);
    for(;;) {
        DWORD available=0;
        if(!PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE),nullptr,0,nullptr,&available,nullptr) || available) break;
        if(*closed || !sameWindow(window,pid)) return fail("The selected window closed or stopped sharing.");
        if(!IsIconic(window)) {
            auto frame=pool.TryGetNextFrame();
            if(frame) {
                if(auto newer=pool.TryGetNextFrame()) frame=std::move(newer);
                auto current=frame.ContentSize();
                if(current.Width>=2 && current.Height>=2 && !IsIconic(window)) {
                    com_ptr<ID3D11Texture2D> tex;
                    check_hresult(frame.Surface().as<Access>()->GetInterface(__uuidof(ID3D11Texture2D),tex.put_void()));
                    D3D11_TEXTURE2D_DESC src{};
                    tex->GetDesc(&src);
                    if(src.Format!=desc.Format)return fail("Unsupported window pixel format.");
                    // A frame already queued by the compositor can still carry
                    // an old, clipped surface after the pool has been resized.
                    bool clipped=src.Width<UINT(current.Width) || src.Height<UINT(current.Height);
                    if(clipped || current.Width!=size.Width || current.Height!=size.Height) {
                        if(current.Width>16384 || current.Height>16384)return fail("Window dimensions are too large.");
                        tex=nullptr;
                        frame.Close();
                        frame=nullptr;
                        staging=nullptr;
                        size=current;
                        pool.Recreate(projected,DirectXPixelFormat::B8G8R8A8UIntNormalized,2,size);
                    } else {
                        if(!staging) {
                            desc.Width=current.Width; desc.Height=current.Height;
                            check_hresult(device->CreateTexture2D(&desc,nullptr,staging.put()));
                        }
                        D3D11_BOX region{0,0,0,UINT(current.Width),UINT(current.Height),1};
                        context->CopySubresourceRegion(staging.get(),0,0,0,0,tex.get(),0,&region);
                        D3D11_MAPPED_SUBRESOURCE map{};
                        check_hresult(context->Map(staging.get(),0,D3D11_MAP_READ,0,&map));
                        canvas.update(map,current);
                        context->Unmap(staging.get(),0);
                        if(!ready) {
                            fprintf(stderr,"READY %dx%d\n",canvas.size.Width,canvas.size.Height);
                            fflush(stderr);
                            ready=true;
                            next=Clock::now();
                        }
                    }
                }
            }
        }
        if(!ready) {
            if(Clock::now()>deadline) return fail("No picture arrived. Try classic Window capture.");
            Sleep(5);
            continue;
        }
        // A static window may produce no new frames. Continue at the requested
        // cadence so audio, duration and the recorder's motion check keep working.
        const DWORD bytes=DWORD(canvas.pixels.size()*sizeof(uint32_t));
        DWORD written=0;
        if(!WriteFile(GetStdHandle(STD_OUTPUT_HANDLE),canvas.pixels.data(),bytes,&written,nullptr)
            || written!=bytes) break;
        next+=period;
        if(next<Clock::now()) next=Clock::now();
        std::this_thread::sleep_until(next);
    }
    session.Close();
    pool.Close();
    return 0;
}

int wmain(int argc,wchar_t** argv) {
    if(argc!=5) return 2;
    int fps=_wtoi(argv[3]);
    if(fps!=30 && fps!=60) return 2;
    try {
        init_apartment(apartment_type::multi_threaded);
        return capture(reinterpret_cast<HWND>(_wcstoui64(argv[1],nullptr,10)),wcstoul(argv[2],nullptr,10),fps,_wtoi(argv[4])!=0);
    } catch(const hresult_error& e) {
        fprintf(stderr,"Windows could not capture this window (0x%08X). Try classic Window capture.\n",unsigned(e.code().value));
        return 1;
    } catch(...) {return fail("Windows capture failed. Try classic Window capture.");}
}
