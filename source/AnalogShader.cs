namespace GameplayRecorder;

public sealed record AnalogOptions(int Grain=28,int Size=30,int Softness=52,int Bleed=45,
    int Wobble=24,int Noise=22,int Tracking=18)
{
    public string Summary(bool film)=>film?$"Amount {Grain}% · Size {Size}%":
        $"Softness {Softness}% · Bleed {Bleed}% · Wobble {Wobble}% · Noise {Noise}% · Tracking {Tracking}%";
}

internal static class AnalogShader
{
    // Carry the source timestamp to the shader in a temporary RGB row.
    // 24 bits at 120 Hz covers the entire supported 24 hour timeline.
    // Keep trim timestamps until after this step. No frame counter or wall clock.
    internal const string Chain="split[image][time];[time]crop=iw:1:0:0:exact=1,"+
        "geq=r='mod(floor(T*120+0.5),256)':g='mod(floor((T*120+0.5)/256),256)':b='floor((T*120+0.5)/65536)'[stamp];"+
        "[image][stamp]vstack=inputs=2,"+CrtRenderer.ShaderFilter+",crop=iw:ih-1:0:0:exact=1";

    internal static string? Build(bool film,AnalogOptions o)
    {
        static string F(int n)=>n is >=0 and <=100?(n/100.0).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture):
            throw new ArgumentOutOfRangeException(nameof(n));
        if(film?o.Grain==0:o is {Softness:0,Bleed:0,Wobble:0,Noise:0,Tracking:0})return null;
        string body=film?$$"""
                vec3 color = readTape(p);
                float scale = 1.0 + 3.5 * {{F(o.Size)}} * {{F(o.Size)}};
                vec2 cell = p/scale;
                vec2 f = fract(cell);
                vec2 i = floor(cell);
                float a = mix(speck(i,tick),speck(i+vec2(1,0),tick),f.x);
                float b = mix(speck(i+vec2(0,1),tick),speck(i+vec2(1,1),tick),f.x);
                vec2 variance = f*f + (1.0-f)*(1.0-f);
                float grain = (mix(a,b,f.y)-0.5) * inversesqrt(variance.x*variance.y);
                float luma = dot(color,weights);
                float response = 0.28 + 0.72*sqrt(max(0.0,4.0*luma*(1.0-luma)));
                color += grain * response * {{F(o.Grain)}} * 0.32;
            """:$$"""
                float t = tick/120.0;
                float y = p.y/max(1.0,HOOKED_size.y-1.0);
                float unit = max(0.45,HOOKED_size.x/720.0);
                float line = floor(y*480.0);
                float jitter = speck(vec2(line,1.0),floor(tick/4.0))-0.5;
                float wave = sin(t*4.8+y*13.0) + 0.5*sin(t*9.2+y*31.0);
                float band = 1.0-smoothstep(0.0,0.024,abs(y-(fract(t*0.17+0.78)*1.1-0.05)));
                float track = {{F(o.Tracking)}}*(band + 0.8*smoothstep(0.978,1.0,y));
                p.x += unit*({{F(o.Wobble)}}*(2.4*wave+1.5*jitter) + track*(14.0*jitter+4.0));
                vec2 dx = vec2(unit,0.0);
                vec3 base = readTape(p);
                vec3 blur = (readTape(p-dx)+readTape(p+dx))*0.32
                          + (readTape(p-2.0*dx)+readTape(p+2.0*dx))*0.18;
                vec3 color = mix(base,blur,0.83*{{F(o.Softness)}});
                // Delay and spread chroma independently of luma.
                vec3 trail = 0.4*readTape(p-2.0*dx)+0.3*readTape(p-4.0*dx)
                           + 0.2*readTape(p-7.0*dx)+0.1*readTape(p+dx);
                vec3 delta = trail-color;
                color += {{F(o.Bleed)}}*(delta-dot(delta,weights));
                float noise = speck(floor(p),tick)-0.5;
                float streak = speck(vec2(floor(p.x/(9.0*unit)),line),tick)-0.5;
                color += {{F(o.Noise)}}*(0.19*noise+0.045*jitter)
                       + track*(0.8*streak+0.28*noise+0.1);
            """;
        return $$"""
            //!HOOK MAIN
            //!BIND HOOKED
            //!DESC Capture and Release - {{(film?"Film grain":"VHS")}}
            const vec3 weights = vec3(0.2126,0.7152,0.0722);
            float speck(vec2 xy,float timeCode) {
                uvec3 q = uvec3(xy+vec2(8192.0),timeCode);
                uint h = q.x*1597334677u ^ q.y*3812015801u ^ q.z*2798796415u;
                h = (h ^ (h >> 16u))*2246822519u;
                h = (h ^ (h >> 13u))*3266489917u;
                return float(h ^ (h >> 16u)) / 4294967296.0;
            }
            vec3 readTape(vec2 p) {
                return HOOKED_tex(clamp(p,vec2(0.5),HOOKED_size-vec2(0.5,1.5))/HOOKED_size).rgb;
            }
            vec4 hook() {
                vec2 p = floor(HOOKED_pos*HOOKED_size)+0.5;
                vec3 bytes = floor(HOOKED_tex(vec2(0.5,HOOKED_size.y-0.5)/HOOKED_size).rgb*255.0+0.5);
                float tick = dot(bytes,vec3(1.0,256.0,65536.0));
                {{body}}
                return vec4(clamp(color,0.0,1.0),1.0);
            }
            """;
    }
}
