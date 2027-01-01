using System.Text.Json;

namespace GameplayRecorder;

public sealed partial class CrtForm
{
    internal async Task TestPalettesAsync(string[] args)
    {
        string folder=Path.GetFullPath(args[Array.IndexOf(args,"--palette-check")+1]);
        Directory.CreateDirectory(folder);
        var report=new List<string>();
        void Check(bool ok,string step){
            if(!ok)throw new Exception(step+" • "+status.Text);
            report.Add(step);
        }
        try{
            string image=Path.Combine(folder,"ramps.png");
            using(var bitmap=new Bitmap(384,144)){
                var reference=new[]{0,0x55FFFF,0xFF55FF,0xFFFFFF,0x55FF55,0xFF5555,0xFFFF55,0x808080};
                for(int y=0;y<144;y++)for(int x=0;x<384;x++){
                    int level=x*255/383;
                    bitmap.SetPixel(x,y,y<16?Color.FromArgb(VideoEffects.Items[5].Palette![(y/2)*32+x/12]|unchecked((int)0xff000000)):y<24?Color.FromArgb(VideoEffects.Items[4].Palette![x/24]|unchecked((int)0xff000000)):y<48?Color.FromArgb(reference[x/48]|unchecked((int)0xff000000)):
                        y<96?Color.FromArgb(level,level,level):Color.FromArgb(255-level,level,(y-96)*5));
                }
                bitmap.Save(image);
            }
            Check(await OpenAsync(image),"Test chart opened");
            string before=settings.Json();
            Check(preserve.Checked && dither.Value==30,"Palette defaults");
            preserve.Checked=false;
            toolTabs.SelectedTab=filtersPage;
            foreach(int index in new[]{2,3,4,5}){
                filterChoice.SelectedIndex=index;
                var type=SelectedEffect;
                var colors=VideoEffects.Items[index].Palette!;
                int[]? flat=null;
                foreach(bool pattern in new[]{false,true}){
                    dither.Value=pattern?50:0;
                    string id=type+(pattern?"-ordered":"-flat");
                    Check(await ShowResultAsync() && palettePanel.Visible && !controls.Visible,id+" preview");
                    var pixels=new List<int>();
                    for(int y=0;y<processed!.Height;y++)for(int x=0;x<processed.Width;x++)
                        pixels.Add(processed.GetPixel(x,y).ToArgb()&0xffffff);
                    if(!pattern || index!=5)Check(pixels.Distinct().Order().SequenceEqual(colors.Order()),id+" uses exactly the selected swatches");
                    else Check(pixels.All(colors.Contains),id+" contains only palette colors");
                    if(!pattern){
                        flat=pixels.ToArray();
                        for(int y=0;y<144;y+=3)for(int x=0;x<384;x+=3){
                            var c=raw!.GetPixel(x,y);
                            int Distance(int color){
                                int r=c.R-(color>>16),g=c.G-((color>>8)&255),b=c.B-(color&255);
                                return r*r+g*g+b*b;
                            }
                            if(Distance(pixels[y*384+x])!=colors.Min(Distance))throw new Exception($"Incorrect nearest color at {x},{y}");
                        }
                        report.Add(id+" nearest RGB verified");
                    }else Check(!flat!.SequenceEqual(pixels),id+" changes gradient");
                    SaveCompletedPreview(Path.Combine(folder,id+".png"),false);
                }
            }
            var large=Path.Combine(folder,"wide.png");
            using(var chart=new Bitmap(image))
            using(var wide=new Bitmap(chart,1536,576))wide.Save(large);
            Check(await OpenAsync(large),"Opened large chart");
            sizePreset.SelectedIndex=2;
            Check(await ShowResultAsync() && processed!.Width==1280,"Size preset shrinks chart");
            var expected=VideoEffects.Items[filterChoice.SelectedIndex].Palette!;
            for(int y=0;y<processed!.Height;y+=3)
                for(int x=0;x<processed.Width;x+=3)
                    if(!expected.Contains(processed.GetPixel(x,y).ToArgb()&0xffffff))throw new Exception("Unexpected resized color");
            report.Add("Resized chart preserves palette");
            if(args.Contains("--dark-frame")){
                Check(await OpenAsync(args[Array.IndexOf(args,"--dark-frame")+1]),"Dark source");
                foreach(int index in new[]{2,3,4,5}){
                    filterChoice.SelectedIndex=index;ResetPalette();
                    Check(await ShowResultAsync(),"Preserve details");
                    SaveCompletedPreview(Path.Combine(folder,SelectedEffect+"-details.png"),false);
                    preserve.Checked=false;
                    Check(await ShowResultAsync(),"Unlifted comparison");
                    SaveCompletedPreview(Path.Combine(folder,SelectedEffect+"-normal.png"),false);
                }
            }
            bool pixelTest=args.Contains("--pixel-frame");
            if(pixelTest){
                Check(await OpenAsync(args[Array.IndexOf(args,"--pixel-frame")+1]),"Pixelation reference opened");
                Check(SelectedGrid==null,"Pixelation off by default");
                ResetPalette();gridChoice.SelectedIndex=2;
                foreach(int index in new[]{0,2,3,4,5}){
                    filterChoice.SelectedIndex=index;
                    Check(await ShowResultAsync() && processed!.Size==raw!.Size,SelectedEffect+" full-size pixel preview");
                    SaveCompletedPreview(Path.Combine(folder,SelectedEffect+"-320.png"),false);
                }
                foreach(int grid in new[]{1,3,4,5}){
                    gridChoice.SelectedIndex=grid;
                    if(grid==5){gridWidth.Value=137;gridHeight.Value=81;}
                    Check(dirty && await ShowResultAsync(),"Preset "+grid+" refresh");
                }
                using(var shot=new Bitmap(Width,Height)){
                    DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(folder,"custom.png"));
                }
                Check(SelectedGrid!.Resolve(90,160)==(90,81),"Custom clamps without rotation");
                gridChoice.SelectedIndex=2;
                Check(SelectedGrid!.Resolve(720,1280)==(200,320),"Portrait rotates");
                sizePreset.SelectedIndex=2;
                var fitted=ReadEditOptions().Dimensions(source!.Width,source.Height);
                Check(await ShowResultAsync() && processed!.Size==new Size(fitted.Width,fitted.Height) &&
                    fitted.Width<=1280 && fitted.Height<=720,"Downsized pixelated result");
            }
            string video=Path.GetFullPath(args[Array.IndexOf(args,"--video")+1]);
            Check(await OpenAsync(video),"Video opened");
            SetCrop(new(40,30,640,480));trimStart.Value=.2m;trimEnd.Value=1.7m;seconds.Value=.2m;
            if(pixelTest){
                SetCrop(new(0,0,360,480));
                Check(await ShowResultAsync() && GridSize()=="200×320" && processed!.Size==new Size(360,480),"Portrait crop");
                SetCrop(new(40,30,640,480));
                gridChoice.SelectedIndex=5;gridWidth.Value=160;gridHeight.Value=120;
            }
            foreach(int index in pixelTest?new[]{0,2,3,4,5}:new[]{2,3,4,5}){
                filterChoice.SelectedIndex=index;
                dither.Value=index==3?65:index>=4?30:0;preserve.Checked=true;brightness.Value=6;contrast.Value=12;
                var kind=SelectedEffect;
                string id=kind.ToString();
                Check(await ShowResultAsync() && processed!.Size==new Size(640,480),id+" cropped still");
                SaveCompletedPreview(Path.Combine(folder,id+"-still.png"),false);
                if(pixelTest){
                    var palette=VideoEffects.Items[index].Palette;
                    int blocks=0;
                    for(int y=0;y<480;y++)for(int x=0;x<640;x++){
                        int c=processed!.GetPixel(x,y).ToArgb();
                        if(c!=processed.GetPixel(x-x%4,y-y%4).ToArgb())throw new Exception(id+" mixed block");
                        if(x%4==0 && y%4==0){
                            if(palette!=null&&!palette.Contains(c&0xffffff))throw new Exception("Outside palette");
                            if(x>0 && c!=processed.GetPixel(x-4,y).ToArgb())blocks++;
                        }
                    }
                    Check(blocks>0 && summaryValues[2].Text.Contains("160×120"),id+" uniform 4×4 blocks and live summary");
                }
                using(var shot=new Bitmap(Width,Height)){
                    DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(folder,id+"-editor.png"));
                }
                string exportPath=Path.Combine(folder,id+"-export.mp4");
                string samplePath=Path.Combine(folder,id+"-sample.mp4");
                Check(await ExportToAsync(exportPath),id+" CPU export");
                await CrtExporter.ExportAsync(source!,samplePath,settings,"libx264",null,CancellationToken.None,Selection(),kind,ReadEditOptions(),new PreviewSegment(0));
                string? frames=null;
                foreach(var path in new[]{exportPath,samplePath}){
                    var info=await CrtRenderer.InspectAsync(path,CancellationToken.None);
                    Check(info.Width==640 && info.Height==480 && info.AudioCodecs.Length==1 && Math.Abs(info.Duration-1.5)<.06,id+" duration, size and audio");
                    var decoded=await Recorder.Run(Recorder.Ffmpeg,new[]{"-v","error","-xerror","-i",path,"-an","-f","framemd5","-"});
                    Check(decoded.Code==0 && decoded.Out.Contains("0,") && (frames==null||frames==decoded.Out),id+" decoded frame checksums");
                    frames=decoded.Out;
                }
            }
            if(args.Contains("--gpu-test")){
                exportEncoder.SelectedIndex=1;
                Check(await ExportToAsync(Path.Combine(folder,"palette-gpu.mp4")),"NVIDIA export");
            }
            if(args.Contains("--test-playback"))Check(await PlaySampleAsync(true),"In-app playback");
            filterChoice.SelectedIndex=1;
            Check(SelectedGrid==null && settings.Json()==before && await ShowResultAsync(),"CRT retained");
            filterChoice.SelectedIndex=0;
            if(pixelTest){
                Check(SelectedGrid!=null && pixelPanel.Visible,"Returns to grid after CRT");
                gridChoice.SelectedIndex=0;
            }
            Check(SelectedGrid==null && ReadEditOptions().Palette==null && await ShowResultAsync(),"Original restored");
            report.Add("PASS");
        }catch(Exception e){report.Add(e.ToString());Environment.ExitCode=1;}
        finally{
            await File.WriteAllTextAsync(Path.Combine(folder,"palette.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            Close();
        }
    }
}
