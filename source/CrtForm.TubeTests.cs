namespace GameplayRecorder;
public sealed partial class CrtForm
{
    internal async Task TestTubeAsync(string[] args){
        string Arg(string key)=>Path.GetFullPath(args[Array.IndexOf(args,key)+1]);
        string folder=Arg("--tube-check");Directory.CreateDirectory(folder);
        string FileAt(string name)=>Path.Combine(folder,name);
        void Log(string value)=>File.AppendAllText(FileAt("checks.txt"),value+Environment.NewLine);
        void Check(bool ok,string message){if(!ok)throw new Exception(message+" "+status.Text+" "+help.GetToolTip(status));Log(message);}
        try{
            Check(await OpenAsync(Arg("--image")),"HD loaded");toolTabs.SelectedTab=filtersPage;
            gridChoice.SelectedIndex=2;
            filterChoice.SelectedIndex=Array.FindIndex(VideoEffects.Items,x=>x.Kind==VideoFilterKind.Tube);
            Check(tubePanel.Visible && tubeLines.Value==360 && !tubeLines.Enabled && SelectedGrid==null,"HD auto");
            Check(autoMask.Checked && pitchBar.Value==28 && maskBar.Value==32,"Adaptive HD");
            Check(TubeOptions.AutoPitch(600)==20 && TubeOptions.AutoPitch(2160)==48,"600p and 4K");
            ApplyTube(TubeOptions.Parse("""{"PitchQuarters":36,"Mask":46}"""));
            Check(!autoMask.Checked && pitchBar.Value==36 && maskBar.Value==46 && await ShowResultAsync(),"Legacy Studio");
            SaveCompletedPreview(FileAt("legacy.png"),false);
            ApplyTube(new());
            var hashes=new HashSet<string>();
            string Hash(string name)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(FileAt(name))));
            foreach(int layout in new[]{0,1,2}){
                tubeMask.SelectedIndex=layout;
                Check(await ShowResultAsync() && processed!.Size==new Size(1920,1080),"Render "+layout);
                string file=layout+".png";SaveCompletedPreview(FileAt(file),false);hashes.Add(Hash(file));
            }
            Check(hashes.Count==3,"Different masks");
            tubeCurved.Checked=true;Check(await ShowResultAsync(),"Curved");
            SaveCompletedPreview(FileAt("bend.png"),false);
            tubeCurved.Checked=false;Check(await ShowResultAsync(),"Flat");
            SaveCompletedPreview(FileAt("flat.png"),false);
            Check(Hash("flat.png")==Hash("2.png")&&Hash("flat.png")!=Hash("bend.png"),"Curvature independent");
            string fileName=FileAt("prefs/folder.txt");
            var history=new FrameFolder(fileName);
            string fallback=Path.GetDirectoryName(source!.Path)!;
            Check(history.Initial(source.Path)==fallback,"Initial folder");
            history.Remember(FileAt("flat.png"));
            Check(new FrameFolder(fileName).Initial(source.Path)==folder,"Folder restored");
            history.Remember(FileAt("missing/file.png"));Check(history.Initial(source.Path)==fallback,"Fallback");
            sizePreset.SelectedIndex=2;Check(tubeLines.Value==240 && await ShowResultAsync() && processed!.Width==1280 && pitchBar.Value==24,"Fit 720 updates");
            pitchBar.Value=33;Check(!autoMask.Checked,"Manual pitch");tubeAuto.Checked=false;tubeLines.Value=215;
            var manual=ReadTube();Check(TubeOptions.Parse(manual.Json())==manual,"Preset retained");
            Check(await OpenAsync(Arg("--video")) && tubeLines.Value==215 && pitchBar.Value==33,"Manual lines retained");
            ApplyTube(new());SetCrop(new(40,30,640,480));trimStart.Value=.2m;trimEnd.Value=1.7m;seconds.Value=.2m;
            Check(tubeLines.Value==240 && pitchBar.Value==18 && await ShowResultAsync(),"Auto crop + preview");
            using(var shot=new Bitmap(Width,Height)){DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));shot.Save(FileAt("editor.png"));}
            foreach(int style in new[]{0,1,2}){
                tubeMask.SelectedIndex=style;tubeCurved.Checked=style==2;
                string dest=FileAt(style+".mp4");
                Check(await ExportToAsync(dest),"CPU "+style);
                var info=await CrtRenderer.InspectAsync(dest,CancellationToken.None);
                Check(info.Width==640 && info.Height==480 && info.AudioCodecs.Length==1 && Math.Abs(info.Duration-1.5)<.06,"Size, duration and audio");
            }
            string sample=FileAt("sample.mp4");
            await CrtExporter.ExportAsync(source!,sample,settings,"libx264",null,CancellationToken.None,Selection(),SelectedEffect,ReadEditOptions(),new PreviewSegment(0));
            async Task<string> Frames(string path){
                var r=await Recorder.Run(Recorder.Ffmpeg,new[]{"-v","error","-xerror","-i",path,"-an","-f","framemd5","-"});
                if(r.Code!=0||!r.Out.Contains("0,"))throw new Exception(r.Error);
                return r.Out;
            }
            Check(await Frames(sample)==await Frames(FileAt("2.mp4")),"Sample export match");
            if(args.Contains("--gpu-test")){exportEncoder.SelectedIndex=1;Check(await ExportToAsync(FileAt("gpu.mp4")),"GPU");}
            if(args.Contains("--test-playback"))Check(await PlaySampleAsync(true),"Playback");
            filterChoice.SelectedIndex=1;Check(await ShowResultAsync(),"Classic");
            filterChoice.SelectedIndex=0;Check(SelectedGrid!=null&&ReadEditOptions().Tube==null,"Original restores grid");
            Log("PASS");
        }catch(Exception e){Log(e.ToString());Environment.ExitCode=1;}
        finally{Close();}
    }
}