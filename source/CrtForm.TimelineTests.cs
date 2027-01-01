using System.Runtime.InteropServices;
using System.Text.Json;

namespace GameplayRecorder;

public sealed partial class CrtForm
{
    // Send input only to the test editor's own timeline.
    [DllImport("user32.dll",EntryPoint="SendMessageW")]
    static extern nint SendTimelineInput(nint target,uint message,nint key,nint location);

    internal async Task RunTimelineTestsAsync(string[] args)
    {
        string Arg(string name)=>Path.GetFullPath(args[Array.IndexOf(args,name)+1]);
        var folder=Arg("--timeline-test");
        Directory.CreateDirectory(folder);
        var checks=new List<string>();
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label+" • "+status.Text);
            checks.Add(label);
        }
        void Snapshot(string fileName){
            PerformLayout();Application.DoEvents();
            using var image=new Bitmap(Width,Height);
            DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            image.Save(Path.Combine(folder,fileName));
        }
        async Task Complete(){
            for(int n=0;n<400 && job!=null;n++)await Task.Delay(25);
            Check(job==null && !dirty && timeline.Enabled,"Completed preview");
        }
        async Task Drag(double from,double to,int offset=0){
            int y=timeline.Height-timeline.LogicalToDeviceUnits(22);
            int Loc(double t)=>((y<<16)|(timeline.X(t)+timeline.LogicalToDeviceUnits(offset)));
            SendTimelineInput(timeline.Handle,0x201,1,Loc(from));
            SendTimelineInput(timeline.Handle,0x200,1,Loc(to));
            Check(job==null,"No render while dragging");
            SendTimelineInput(timeline.Handle,0x202,0,Loc(to));
            await Complete();
        }
        try{
            Check(!timeline.Visible && await OpenAsync(Arg("--video")),"Opened video");
            double total=source!.Duration;
            Check(total>=3 && timeline.Visible && timeline.End==total,"Full selection on open");
            await Drag(0,total*.2,-7);
            Check(Math.Abs(timeline.Start-total*.2)<.01*total && seconds.Value==trimStart.Value,"Start previews the new in point");
            await Drag(total,total*.8,7);
            Check(Math.Abs(timeline.End-total*.8)<.01*total && seconds.Value<trimEnd.Value && seconds.Value>=trimStart.Value,"End previews a kept frame");
            var selected=Selection();
            foreach(TabPage page in toolTabs.TabPages){
                toolTabs.SelectedTab=page;
                Check(timeline.Visible && timeline.Enabled,"Available on "+page.Text);
            }
            await Drag(total*.4,total*.6);
            Check(Selection()==selected && Math.Abs(timeline.Position-total*.6)<.01*total,"Seek leaves selection intact");
            toolTabs.SelectedTab=trimPage;
            foreach(var size in new[]{new Size(1220,850),new Size(1000,720)}){
                ClientSize=size;
                Snapshot("timeline-"+size.Width+".png");
                var resetBounds=trimPanel.RectangleToClient(useFullVideo.RectangleToScreen(useFullVideo.ClientRectangle));
                Check(trimPanel.ClientRectangle.Contains(resetBounds),"Reset visible at "+size.Width);
                Check(timeline.Width>400 && timeline.Height>0 && timeline.Top>=viewport.Bottom && timeline.Bottom<=previewStack.Height && !trimPanel.HorizontalScroll.Visible,"Picture and timeline fit at "+size.Width);
            }
            await CheckSummaryAsync(folder,Arg("--video"),Check,Snapshot);
            trimStart.Value=.515m;trimEnd.Value=2.41m;
            Check(timeline.Start==.515 && timeline.End==2.41,"Precise entry updates both handles");
            trimEnd.Value=.1m;
            Check(!export.Enabled,"Invalid typed range disables export");
            trimEnd.Value=2.41m;
            var output=Path.Combine(folder,"kept.mp4");
            Check(await ExportToAsync(output),"Export selected interval");
            var clip=await CrtRenderer.InspectAsync(output,CancellationToken.None);
            Check(Math.Abs(clip.Duration-1.895)<.06 && clip.AudioCodecs.Length>0,"Trimmed duration and audio");
            double position=timeline.Position;
            useFullVideo.PerformClick();
            Check(timeline.Start==0 && timeline.End==total && timeline.Position==position,"Reset preserves position");
            await Drag(total*.6,total-.01);
            Check((double)seconds.Value<=total-.01 && !dirty,"Clamp seek beyond the final frame");
            await Drag(total*.6,total);
            Check((double)seconds.Value<total && (double)seconds.Value>total-.2,"Right edge finds final frame");
            SendTimelineInput(timeline.Handle,0x100,(int)Keys.Home,1);
            SendTimelineInput(timeline.Handle,0x101,(int)Keys.Home,1);
            await Complete();
            Check(timeline.Position==0 && !HasTrim,"Keyboard Home seeks only");
            Check(await OpenAsync(Path.Combine(folder,"timeline-1000.png")) && !timeline.Visible && !exportStrip.Visible,"Still image reclaims timeline space");
            Check(await OpenAsync(Arg("--video")) && timeline.Visible && !HasTrim && timeline.Position==0,"Reopen resets marks");
            checks.Add("PASS");
        }catch(Exception e){checks.Add(e.ToString());Environment.ExitCode=1;}
        finally{
            await File.WriteAllTextAsync(Path.Combine(folder,"timeline.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));
            Close();
        }
    }
    async Task CheckSummaryAsync(string folder,string video,Action<bool,string> check,Action<string> snapshot)
    {
        bool Fits(Control c)=>c.Visible && c.Height>=c.Font.Height && c.Parent!.ClientRectangle.Contains(c.Bounds);
        check(summaryValues.All(Fits),"All export fields visible at minimum size: "+string.Join(" ",summaryValues.Select(v=>v.Bounds.ToString())));
        check(summaryValues[1].Text==TrimSelection.Time(Selection().Duration),"Kept time matches timeline");
        toolTabs.SelectedTab=cropPage;
        SetCrop(new(40,30,400,300));
        check(CropOverview && ReferenceEquals(picture.Image,raw) && summaryValues[0].Text=="400 × 300","Crop changes summary before render");
        check(await ShowResultAsync() && !CropOverview && ReferenceEquals(picture.Image,processed) && processed!.Width==400,"Crop result from same tab");
        snapshot("crop-result.png");
        original.Checked=true;
        check(CropOverview && ReferenceEquals(picture.Image,raw) && ReadEditOptions().Crop==new CropSelection(40,30,400,300),"Crop area retains selection");
        snapshot("crop-area.png");
        cropWidth.Value=401;
        check(!export.Enabled && summaryValues[0].Text=="Check crop","Odd crop flagged");
        cropWidth.Value=400;
        exportEncoder.SelectedIndex=1;qualityPreset.SelectedIndex=1;filterChoice.SelectedIndex=1;
        check(summaryValues[2].Text=="CRT" && summaryValues[3].Text=="NVIDIA · Balanced","Summary tracks live filter, quality and encoder");
        toolTabs.SelectedTab=audioPage;
        muteOriginal.Checked=true;
        check(summaryValues[4].Text=="No audio","Muted source");
        check(await OpenAddedAudioAsync(video) && summaryValues[4].Text.StartsWith("Added · "),"Added sound only");
        muteOriginal.Checked=false;
        check(summaryValues[4].Text=="Mix · "+Path.GetFileName(video),"Mix names active file");
        fadeIn.Value=20;
        check(!export.Enabled && summaryValues[4].Text=="Check audio","Invalid fade flagged");
        fadeIn.Value=.1m;
        snapshot("audio.png");
        toolTabs.SelectedTab=exportPage;
        snapshot("export.png");
        check(Fits(exportEncoder) && Fits(outputSummary) && summaryValues.All(Fits),"Export details fit and labels visible");
        check(new[]{sizePreset,qualityPreset,exportEncoder,filterChoice}.All(c=>c.SelectedIndex>=0 && c.Text.Length>0),"All dropdowns have a selection");
        toolTabs.SelectedTab=audioPage;removeAudio.PerformClick();
        exportEncoder.SelectedIndex=0;qualityPreset.SelectedIndex=0;filterChoice.SelectedIndex=0;
        SetCrop(new(0,0,source!.Width,source.Height));
        toolTabs.SelectedTab=trimPage;
    }
}
