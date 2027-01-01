namespace GameplayRecorder;
public sealed partial class CrtForm
{
    internal async Task TestAnalogAsync(string[] args){
        string Arg(string key)=>Path.GetFullPath(args[Array.IndexOf(args,key)+1]);
        string folder=Arg("--analog-check");Directory.CreateDirectory(folder);
        string PathFor(string name)=>Path.Combine(folder,name);
        void Log(string message)=>File.AppendAllText(PathFor("checks.txt"),message+Environment.NewLine);
        void Check(bool ok,string step){if(!ok)throw new Exception(step+" "+status.Text);Log(step);}
        try{
            if(args.Contains("--comparison")){
                var clip=await CrtRenderer.InspectAsync(Arg("--comparison"),CancellationToken.None);
                foreach(var kind in new[]{VideoFilterKind.Original,VideoFilterKind.FilmGrain,VideoFilterKind.Vhs,VideoFilterKind.Crt}){
                    var style=new CrtSettings{SmoothRaster=true};style.Enable("curvature",true);
                    string file=PathFor(kind+".mp4");
                    await CrtExporter.ExportAsync(clip,file,style,"libx264",null,CancellationToken.None,filterKind:kind);
                    Log(kind+" comparison clip");
                }
                if(args.Contains("--vfr")){
                    var vfr=await CrtRenderer.InspectAsync(Arg("--vfr"),CancellationToken.None);
                    var added=await CrtRenderer.InspectAudioAsync(Arg("--video"),CancellationToken.None);
                    await CrtExporter.ExportAsync(vfr,PathFor("variable.mp4"),new CrtSettings(),"libx264",null,CancellationToken.None,
                        filterKind:VideoFilterKind.Vhs);
                    await CrtExporter.ExportAsync(vfr,PathFor("mix.mp4"),new CrtSettings(),"libx264",null,CancellationToken.None,
                        new TrimSelection(.25,2.75),VideoFilterKind.FilmGrain,new(Audio:new(Added:added)));
                    Log("Variable frame rate and audio mix exported");
                }
                Log("PASS");return;
            }
            Check(await OpenAsync(Arg("--image")),"Frame loaded");
            toolTabs.SelectedTab=filtersPage;
            gridChoice.SelectedIndex=2;
            foreach(var kind in new[]{VideoFilterKind.FilmGrain,VideoFilterKind.Vhs}){
                filterChoice.SelectedIndex=Array.FindIndex(VideoEffects.Items,x=>x.Kind==kind);
                string name=kind.ToString();
                Check(SelectedGrid==null && !pixelPanel.Visible && await ShowResultAsync(),name+" still");
                SaveCompletedPreview(PathFor(name+".png"),false);
                foreach(var bar in (kind==VideoFilterKind.Vhs?tapePanel:filmPanel).Controls.OfType<TableLayoutPanel>().SelectMany(p=>p.Controls.OfType<TrackBar>()))bar.Value=0;
                Check(dirty && await ShowResultAsync(),name+" zero");
                SaveCompletedPreview(PathFor(name+"-zero.png"),false);
                (kind==VideoFilterKind.Vhs?tapePanel:filmPanel).Controls.OfType<Button>().Single().PerformClick();
                Check(ReadAnalog()==new AnalogOptions(),name+" reset");
            }
            Check(await OpenAsync(Arg("--video")),"Video loaded");
            toolTabs.SelectedTab=filtersPage;
            SetCrop(new(40,30,640,480));trimStart.Value=.2m;trimEnd.Value=1.7m;seconds.Value=.7m;
            foreach(var kind in new[]{VideoFilterKind.FilmGrain,VideoFilterKind.Vhs}){
                filterChoice.SelectedIndex=Array.FindIndex(VideoEffects.Items,x=>x.Kind==kind);
                string name=kind.ToString();
                Check(await ShowResultAsync() && processed!.Size==new Size(640,480),name+" cropped preview");
                SaveCompletedPreview(PathFor(name+"-preview.png"),false);
                using(var shot=new Bitmap(Width,Height)){
                    DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));shot.Save(PathFor(name+"-editor.png"));
                }
                var edit=ReadEditOptions();
                string cpu=PathFor(name+"-cpu.mp4"),sample=PathFor(name+"-sample.mp4");
                exportEncoder.SelectedIndex=0;
                Check(await ExportToAsync(cpu),name+" CPU export");
                await CrtExporter.ExportAsync(source!,sample,settings,"libx264",null,CancellationToken.None,Selection(),kind,edit,new PreviewSegment(.5));
                foreach(string path in new[]{cpu,sample}){
                    var info=await CrtRenderer.InspectAsync(path,CancellationToken.None);
                    Check(info.Width==640 && info.Height==480 && info.AudioCodecs.Length==1 &&
                        Math.Abs(info.Duration-(path==cpu?1.5:1.0))<.06,name+" duration, size, audio");
                }
                var effect=VideoEffects.Prepare(kind,settings,null,edit.Analog);
                await effect.WriteAsync(folder,CancellationToken.None);
                async Task<string[]> Frames(string start){
                    string vf="trim=start="+start+":end=1.7,"+edit.VisualFilter(source!.Width,source.Height,effect);
                    var a=new List<string>{"-v","error"};effect.AddDevice(a);
                    a.AddRange(new[]{"-copyts","-start_at_zero","-i",source.Path,"-vf",vf,"-an","-pix_fmt","rgb24","-f","framemd5","-"});
                    var r=await CrtRenderer.RunAsync(Recorder.Ffmpeg,a,folder,CancellationToken.None);
                    if(r.Code!=0)throw new Exception(r.Error);
                    return r.Out.Split('\n').Where(l=>l.StartsWith("0,")).Select(l=>l.Split(',').Last().Trim()).ToArray();
                }
                var full=await Frames("0.2");var part=await Frames("0.7");
                Check(part.Length>5 && full.Length>part.Length && full.TakeLast(part.Length).SequenceEqual(part),name+" exact uncompressed overlap");
                var still=await Recorder.Run(Recorder.Ffmpeg,new[]{"-v","error","-i",PathFor(name+"-preview.png"),"-pix_fmt","rgb24","-f","framemd5","-"});
                Check(still.Out.Contains(part.First()),name+" preview matches first sample frame");
                if(args.Contains("--gpu-test")){
                    exportEncoder.SelectedIndex=1;Check(await ExportToAsync(PathFor(name+"-gpu.mp4")),name+" NVIDIA");
                }
            }
            if(args.Contains("--test-playback"))Check(await PlaySampleAsync(true),"Playback");
            filterChoice.SelectedIndex=0;Check(SelectedGrid!=null && ReadAnalog()==null,"Restore pixelation");
            Log("PASS");
        }catch(Exception ex){Log(ex.ToString());Environment.ExitCode=1;}
        finally{Close();}
    }
}