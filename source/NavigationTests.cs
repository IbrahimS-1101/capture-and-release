using System.Text.Json;

namespace GameplayRecorder;

internal sealed partial class HomeForm
{
    internal async Task TestNavigationAsync(string[] args)
    {
        string output=Path.GetFullPath(args[Array.IndexOf(args,"--navigation-test")+1]);
        var report=new List<string>();
        Directory.CreateDirectory(output);
        void Check(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            report.Add(name);
        }
        void Capture(Form window,string name){
            using var image=new Bitmap(window.Width,window.Height);
            window.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            image.Save(Path.Combine(output,name+".png"));
        }
        static void Home(Form window)=>((Button)window.Controls.Find("goHome",true).Single()).PerformClick();
        try{
            await Task.Delay(150);
            Check(Visible && recorder==null && editor==null,"Home creates neither tool");
            Capture(this,"home");
            edit.PerformClick();
            await Task.Delay(150);
            Check(!Visible && editor!.Visible && recorder==null,"Edit without launching recorder");
            Capture(editor!,"edit");
            var video=Path.GetFullPath(args[Array.IndexOf(args,"--video")+1]);
            Check(await editor!.OpenAsync(video),"Open video");
            editor.SetTestTrim();
            Home(editor);
            Check(Visible&&!editor.Visible && edit.Text=="Resume editing","Home offers resume");
            record.PerformClick();
            await Task.Delay(150);
            Check(!Visible && recorder!.Visible && !editor.Visible,"Recorder is the only visible tool");
            recorder!.CheckRecorderLayout(output);
            report.Add("Recorder rows and shortcut fit at minimum and default sizes, with and without warning");
            recorder!.CheckNavigationControls();
            bool active=recorder.ShortcutActive;
            Home(recorder);
            Check(Visible&&!recorder.Visible&&!recorder.ShortcutActive,"Release shortcut at Home");
            edit.PerformClick();
            Check(editor.Visible && editor.IsCurrentFile(video) && editor.TestTrimKept,"Preserve source and trim across switches");
            Home(editor);
            record.PerformClick();
            Check(recorder.ShortcutActive==active,"Restore shortcut availability");
            Home(recorder);
            editor.Dispose();editor=null;
            recorder.SimulateSavedPath(video);
            RefreshHome();
            Check(last.Visible,"Offer last recording");
            last.PerformClick();
            for(int i=0; i<200 && editor?.PreviewComplete!=true;i++)await Task.Delay(50);
            Check(editor?.IsCurrentFile(video)==true && editor.PreviewComplete,"Edit last recording loads the saved path");
            await editor!.CheckPendingExportAsync(output,video);
            report.Add("Pending crop exported with new dimensions and invalid audio replacement identified");
            Home(editor!);
            recorder.SimulateSavedPath(video+".missing");
            last.PerformClick();
            Check(!last.Visible && Visible,"Handle a moved file");
            report.Add("PASS");
        }catch(Exception err){report.Add(err.ToString());Environment.ExitCode=1;}
        finally{
            File.WriteAllText(Path.Combine(output,"navigation.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            Close();
        }
    }
}
public sealed partial class CrtForm
{
    internal async Task CheckPendingExportAsync(string output,string video)
    {
        SetCrop(new(10,20,400,300));
        string path=Path.Combine(output,Guid.NewGuid().ToString("N")+".mp4");
        if(!dirty || !export.Enabled || save.Enabled || !await ExportToAsync(path))throw new Exception("Pending export: "+status.Text);
        var result=await CrtRenderer.InspectAsync(path,CancellationToken.None);
        if(result.Width!=400 || result.Height!=300 || dirty)throw new Exception("Stale export");
        if(!await OpenAddedAudioAsync(video))throw new Exception(status.Text);
        if(await OpenAddedAudioAsync(Path.Combine(output,"home.png")) || addedAudio?.Path!=video ||
            !status.Text.Contains(Path.GetFileName(video)))throw new Exception("Unclear replacement: "+status.Text);
    }
    internal void SetTestTrim()=>trimStart.Value=.25m;
    internal bool TestTrimKept=>trimStart.Value==.25m;
    internal bool PreviewComplete=>job==null && !dirty && processed!=null;
}
public partial class MainForm
{
    internal void CheckRecorderLayout(string output)
    {
        var initial=Size;
        bool warning=shortcutWarning.Visible;
        string path=folder.Text;
        folder.Text=@"C:\Recordings";
        try{
            foreach(var size in new[]{MinimumSize,initial})
            foreach(bool conflict in new[]{false,true}){
                Size=size;
                shortcutWarning.Visible=conflict;
                PerformLayout();
                Application.DoEvents();
                using var bitmap=new Bitmap(Width,Height);
                DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
                bitmap.Save(Path.Combine(output,"record"+(size==initial?"":"-small")+(conflict?"-warning":"")+".png"));
                Rectangle BoundsOf(Control c)=>RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                void Aligned(params Control[] row){
                    var centers=row.Select(c=>BoundsOf(c).Top+BoundsOf(c).Height/2).ToArray();
                    if(centers.Max()-centers.Min()>2)throw new Exception("Misaligned row: "+row[0].Text);
                }
                Aligned(mode,monitors);Aligned(games,refresh);Aligned(folder,browse);
                Aligned(fps,quality,encoder,cursor,compatibility);
                Aligned(start,previewButton,crtPreview,timerText);
                Aligned(hotkey,delay);
                if(!hotkey.Visible || hotkey.Width<140 || hotkey.Height<20)throw new Exception("Shortcut collapsed");
                foreach(Control item in hotkey.Parent!.Controls){
                    if(!item.Visible)continue;
                    var rect=BoundsOf(item);
                    if(rect.Right>ClientSize.Width-20 || rect.Bottom>ClientSize.Height-20 || rect.Left<20)
                        throw new Exception("Footer outside margins: "+item.Text+" "+rect+" in "+ClientSize);
                }

            }
        }finally{Size=initial;shortcutWarning.Visible=warning;folder.Text=path;}
    }
    internal void SimulateSavedPath(string path){if(testing)lastOutput=path;}
    internal void CheckNavigationControls()
    {
        if(start.Enabled||previewButton.Enabled)throw new Exception("Recording needs a target");
        mode.SelectedIndex=1;
        if(monitors.Enabled||!instructions.Text.Contains("Chrome"))throw new Exception("Incorrect window scope");
        mode.SelectedIndex=0;
        if(!monitors.Enabled||!instructions.Text.Contains("everything visible"))throw new Exception("Incorrect monitor scope");
        if(games.Items.Count>0){
            games.SelectedIndex=0;
            if(!start.Enabled||!previewButton.Enabled)throw new Exception("Selection did not enable recording");
            games.SelectedIndex=-1;
        }
    }
}
