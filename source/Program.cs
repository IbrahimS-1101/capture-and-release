using System.Diagnostics;
using System.Text.Json;

namespace GameplayRecorder;
internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args.Contains("--setup-check")){SetupTests.RunAsync(args[Array.IndexOf(args,"--setup-check")+1]).GetAwaiter().GetResult();return;}
        if(args.Contains("--tube-check")){
            using var form=new CrtForm(testing:true);form.Shown+=async(_,_)=>await form.TestTubeAsync(args);Application.Run(form);return;
        }
        if(args.Contains("--analog-check")){
            using var form=new CrtForm(testing:true);form.Shown+=async(_,_)=>await form.TestAnalogAsync(args);Application.Run(form);return;
        }
        if(args.Contains("--palette-check")){
            using var form=new CrtForm(testing:true);form.Shown+=async(_,_)=>await form.TestPalettesAsync(args);Application.Run(form);return;
        }
        if(args.Contains("--timeline-test")){
            using var form=new CrtForm(testing:true);form.Shown+=async(_,_)=>await form.RunTimelineTestsAsync(args);Application.Run(form);return;
        }
        if(args.Contains("--release-checks")){
            using var form=new CrtForm(testing:true);form.Shown+=async(_,_)=>await form.RunReleaseChecksAsync(args);Application.Run(form);return;
        }
        if(args.Contains("--listen-self-test")){
            using var form=new CrtForm(testing:true);
            form.Shown+=async(_,_)=>await form.RunAudioListenSelfTestAsync(args);
            Application.Run(form);return;
        }
        if(args.Contains("--feedback-tests")){FeedbackTests.RunAsync(args).GetAwaiter().GetResult();return;}
        if(args.Contains("--editing-tests")){EditingTests.RunAsync(args).GetAwaiter().GetResult();return;}
        if(args.Contains("--crt-export-tests")){CrtExportTests.RunAsync(args).GetAwaiter().GetResult();return;}
        
        if(args.Contains("--trim-tests")){TrimTests.RunAsync(args).GetAwaiter().GetResult();return;}
        if(args.Contains("--crt-self-test")){
            using var form=new CrtForm(testing:true);
            form.Shown+=async(_,_)=>await form.RunSelfTestAsync(args);
            Application.Run(form);return;
        }
        if(args.Contains("--render-about")) {
            using var dialog=new AboutForm();
            dialog.Shown+=(_,_)=>{using var bitmap=new Bitmap(dialog.Width,dialog.Height);dialog.DrawToBitmap(bitmap,new Rectangle(0,0,dialog.Width,dialog.Height));bitmap.Save(args[Array.IndexOf(args,"--render-about")+1]);dialog.Close();};
            Application.Run(dialog);return;
        }
        if(args.Contains("--self-test")) { SelfTest.RunAsync(args).GetAwaiter().GetResult(); return; }
        if(args.Contains("--interruption-test")) {SelfTest.InterruptAsync(args[Array.IndexOf(args,"--interruption-test")+1]).GetAwaiter().GetResult();return;}
        if(args.Contains("--recover-test")) {
            string path=Path.GetFullPath(args[Array.IndexOf(args,"--recover-test")+1]);
            var session=Directory.GetDirectories(path,".recording-*").Single();
            using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(session,"session.json")));
            Recorder.FinalizeAsync(session,json.RootElement.GetProperty("audioStart").GetDouble(),Path.Combine(path,"recovered.mp4")).GetAwaiter().GetResult();return;
        }
        if(args.Contains("--test-scene")) {Application.Run(new TestScene(args));return;}
        if(args.Contains("--ui-self-test")) {
            using var form=new MainForm(testing:true);
            form.Shown+=async(_,_)=>await form.RunUiSelfTestAsync(args[Array.IndexOf(args,"--ui-self-test")+1]);
            Application.Run(form);return;
        }
        if(args.Contains("--render-ui")) {
            using var form=new MainForm(testing:true);using var capture=new System.Windows.Forms.Timer{Interval=1000};
            capture.Tick+=(_,_)=>{capture.Stop();using var bitmap=new Bitmap(form.Width,form.Height);using var g=Graphics.FromImage(bitmap);
                g.Dispose();form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));
                bitmap.Save(args[Array.IndexOf(args,"--render-ui")+1]);form.Close();};
            form.Shown+=(_,_)=>capture.Start();Application.Run(form);return;
        }
        Application.ThreadException+=(_,e)=>MessageBox.Show(e.Exception.Message,"Capture & Release",MessageBoxButtons.OK,MessageBoxIcon.Error);
        using var home=new HomeForm(args.Contains("--navigation-test"));
        if(args.Contains("--navigation-test"))
            home.Shown+=async(_,_)=>await home.TestNavigationAsync(args);
        else if(args.Contains("--video-tools")||args.Contains("--crt-preview"))
            home.Shown+=(_,_)=>home.ShowEditor();
        else if(args.Contains("--record"))
            home.Shown+=(_,_)=>home.ShowRecorder();
        Application.Run(home);
    }
}
public record Preferences(string Folder="", int Fps=30, int Height=1080, int Crf=23, int Delay=8,
    string Hotkey="Ctrl + Shift + F9", bool Cursor=false, bool Compatibility=false, string Encoder="libx264");
public partial class MainForm : Form
{
    readonly ComboBox games=new(),monitors=new(),mode=new(),fps=new(),quality=new(),encoder=new(),hotkey=new();
    readonly NumericUpDown delay=new(){Minimum=0,Maximum=30,Value=8,Width=65};
    readonly CheckBox compatibility=new(){Text="Compatibility capture",AutoSize=true},cursor=new(){Text="Include pointer",AutoSize=true};
    readonly TextBox folder=new(){ReadOnly=true};
    readonly Button start=new(){Text="Start recording",AutoSize=true},previewButton=new(){Text="Check preview",AutoSize=true},refresh=new(){Text="Refresh applications",AutoSize=true},browse=new(){Text="Choose folder…",AutoSize=true};
    readonly Button crtPreview=new(){Text="Edit video",AutoSize=true};
    readonly Button editLast=new(){Text="Edit last recording",AutoSize=true,Visible=false};
    readonly Label shortcutWarning=new(){Text="Shortcut unavailable",ForeColor=Color.Firebrick,AutoSize=true,Visible=false};
    internal event Action? HomeRequested;
    internal event Action<string?>? EditRequested;
    internal string? LastRecording=>lastOutput;
    internal bool ShortcutActive=>hotkeyRegistered;
    readonly Label status=new(){Dock=DockStyle.Fill,Text="Ready",ForeColor=Color.FromArgb(42,92,78),AutoEllipsis=true},timerText=new(){AutoSize=true,Text="00:00:00"};
    readonly Label instructions=new(){Dock=DockStyle.Fill,ForeColor=Color.FromArgb(76,86,99),Padding=new Padding(0,5,0,0)};
    readonly PictureBox preview=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(233,237,241)};
    readonly Label previewHint=new(){Text="Check a preview before your first recording.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.DimGray};
    readonly NotifyIcon tray=new(){Icon=SystemIcons.Application,Text="Capture & Release",Visible=false};
    readonly System.Windows.Forms.Timer timer=new(){Interval=500};
    readonly List<Control> settings=new();
    readonly string preferencesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CaptureAndRelease-1","settings.json");
    readonly string stablePreferencesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CaptureAndRelease-VideoTools","settings.json");
    readonly string releasePreferencesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CaptureAndRelease","settings.json");
    readonly string previousPreferencesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalScreenRecorder","settings.json");
    readonly string legacyPreferencesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GameplayRecorder","settings.json");
    Recorder? recorder;
    CancellationTokenSource? countdown;
    bool busy,closing,hotkeyRegistered;
    DateTime began;
    string? lastOutput;
    bool showingStillWarning, notifiedStill, holdingPicture;
    string recordingStatus="";
    static readonly Color WarningColor=Color.FromArgb(146,87,0);
    string StillAdvice=>mode.SelectedIndex==1
        ? "Little picture change detected. If the game is moving, try Window · Windows capture (test)."
        : "Little picture change detected. If the game is moving, try Window · classic.";
    readonly bool testing;

    public MainForm(bool testing=false)
    {
        DisplayLayout.Begin(this);
        this.testing=testing;
        Text="Capture & Release · Record screen · 1.0.0"; Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(247,249,251);
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??SystemIcons.Application;tray.Icon=Icon;
        ClientSize=new Size(900,780); MinimumSize=new Size(780,740); StartPosition=FormStartPosition.CenterScreen;
        // All rows share the same outer gutters. Only the preview expands vertically.
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=10,Padding=new Padding(24,14,24,24)};
        root.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(int height in new[]{58,44,44,52,80,48})root.RowStyles.Add(new(SizeType.Absolute,height));
        root.RowStyles.Add(new(SizeType.Percent,100));
        root.RowStyles.Add(new(SizeType.Absolute,56));
        root.RowStyles.Add(new(SizeType.Absolute,54));
        root.RowStyles.Add(new(SizeType.AutoSize));
        Controls.Add(root);
        var heading=new Label{Text="Record screen",Anchor=AnchorStyles.Left,Margin=Padding.Empty,UseMnemonic=false,Font=new Font("Segoe UI",20,FontStyle.Bold),AutoSize=true};var titleRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=new Padding(0)};
        titleRow.ColumnStyles.Add(new(SizeType.Percent,100));titleRow.ColumnStyles.Add(new(SizeType.Absolute,85));
        titleRow.ColumnStyles.Add(new(SizeType.Absolute,85));
        var home=new Button{Name="goHome",Text="Home",AutoSize=true,Anchor=AnchorStyles.Right};
        home.Click+=(_,_)=>HomeRequested?.Invoke();
        settings.Add(home);
        var about=new Button{Text="About…",AutoSize=true,Anchor=AnchorStyles.Right};
        about.Click+=(_,_)=>{using var dialog=new AboutForm();dialog.ShowDialog(this);};
        titleRow.Controls.Add(heading,0,0);titleRow.Controls.Add(home,1,0);titleRow.Controls.Add(about,2,0);root.Controls.Add(titleRow,0,0);
        SetupCombo(games);SetupCombo(monitors);SetupCombo(mode);SetupCombo(fps);SetupCombo(quality);SetupCombo(encoder);SetupCombo(hotkey);
        var appRow=Row("App for audio",games,refresh);
        root.Controls.Add(appRow,0,2);
        mode.Items.AddRange(new object[]{"Screen · entire monitor","Window · classic","Window · Windows capture (test)"});mode.SelectedIndex=0;
        foreach(var screen in Screen.AllScreens) monitors.Items.Add(new MonitorTarget(screen.DeviceName,screen.Bounds));
        monitors.SelectedIndex=Math.Max(0,Array.FindIndex(Screen.AllScreens,s=>s.Primary));
        root.Controls.Add(Row("Picture source",mode,monitors),0,1);
        var choices=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=5,RowCount=1};
        choices.ColumnStyles.Add(new(SizeType.Absolute,90));
        choices.ColumnStyles.Add(new(SizeType.Percent,50));
        choices.ColumnStyles.Add(new(SizeType.Percent,50));
        choices.ColumnStyles.Add(new(SizeType.AutoSize));
        choices.ColumnStyles.Add(new(SizeType.AutoSize));
        compatibility.Anchor=cursor.Anchor=AnchorStyles.Left;
        compatibility.Margin=cursor.Margin=new Padding(8,0,4,0);
        fps.Items.AddRange(new object[]{"30 fps","60 fps"});fps.SelectedIndex=0;fps.Width=90;
        quality.Items.AddRange(new object[]{"1080p · balanced","1080p · higher quality","720p · smaller files","Original size"});quality.SelectedIndex=0;quality.Width=185;
        encoder.Items.AddRange(new object[]{"CPU · reliable default","NVIDIA GPU"});encoder.SelectedIndex=0;encoder.Width=185;
        choices.Controls.AddRange(new Control[]{fps,quality,encoder,compatibility,cursor});root.Controls.Add(choices,0,3);
        instructions.Padding=Padding.Empty;instructions.TextAlign=ContentAlignment.MiddleLeft;
        root.Controls.Add(instructions,0,4);
        folder.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Screen Recordings");
        root.Controls.Add(Row("Save to",folder,browse),0,5);
        var box=new Panel{Dock=DockStyle.Fill,Padding=new Padding(1),BackColor=Color.FromArgb(215,222,230)};
        box.Controls.Add(preview);preview.Controls.Add(previewHint);root.Controls.Add(box,0,6);
        var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=Padding.Empty};
        for(int i=0;i<4;i++)bottom.ColumnStyles.Add(new(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var item in new Control[]{start,previewButton,crtPreview,editLast})item.Anchor=AnchorStyles.Left;
        timerText.Anchor=AnchorStyles.Right;
        timerText.Font=new Font("Consolas",12,FontStyle.Bold);
        timerText.ForeColor=Color.FromArgb(49,68,80);
        start.BackColor=Color.FromArgb(34,107,87);start.ForeColor=Color.White;start.FlatStyle=FlatStyle.Flat;start.Padding=new Padding(12,3,12,3);
        start.EnabledChanged+=(_,_)=>start.BackColor=start.Enabled?Color.FromArgb(34,107,87):Color.FromArgb(229,234,237);
        var crt=crtPreview;settings.Add(crt);
        crt.Click+=(_,_)=>{if(busy||recorder!=null||countdown!=null)return;if(EditRequested!=null){EditRequested(null);return;}if(hotkeyRegistered){Native.UnregisterHotKey(Handle,1);hotkeyRegistered=false;}try{using var dialog=new CrtForm();dialog.ShowDialog(this);}finally{RegisterShortcut();}};
        settings.Add(editLast);
        editLast.Click+=(_,_)=>{
            if(!File.Exists(lastOutput)){editLast.Visible=false;status.Text="The last recording was moved or deleted.";return;}
            EditRequested?.Invoke(lastOutput);
        };
        bottom.Controls.Add(start,0,0);
        bottom.Controls.Add(previewButton,1,0);
        bottom.Controls.Add(crt,2,0);
        bottom.Controls.Add(editLast,3,0);
        bottom.Controls.Add(timerText,4,0);
        root.Controls.Add(bottom,0,7);
        root.Controls.Add(status,0,8);
        // Keep the shortcut in its own column, independent of the optional warning.
        var shortcuts=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            ColumnCount=6,RowCount=2,Margin=Padding.Empty};
        shortcuts.RowStyles.Add(new(SizeType.AutoSize));
        shortcuts.RowStyles.Add(new(SizeType.AutoSize));
        shortcuts.ColumnStyles.Add(new(SizeType.AutoSize));
        shortcuts.ColumnStyles.Add(new(SizeType.AutoSize));
        for(int i=0;i<4;i++)shortcuts.ColumnStyles.Add(new(SizeType.AutoSize));
        foreach(var mod in new[]{"Ctrl + Shift + ","Ctrl + Alt + "})
            foreach(var key in new[]{"F8","F9","F10","F11","F12"})hotkey.Items.Add(mod+key);
        hotkey.SelectedItem="Ctrl + Shift + F9";
        hotkey.Width=158;hotkey.MinimumSize=new Size(158,0);
        var keyLabel=new Label{Text="Start / stop",AutoSize=true,Anchor=AnchorStyles.Left};
        var countdownLabel=new Label{Text="Delay (s)",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(12,3,3,3)};
        delay.Anchor=AnchorStyles.Left;
        var open=new Button{Text="Open recordings",AutoSize=true,Anchor=AnchorStyles.Right,Margin=new Padding(12,3,3,3)};
        var recover=new Button{Text="Recover recording…",AutoSize=true,Anchor=AnchorStyles.Right};
        settings.Add(recover);
        shortcuts.Controls.AddRange(new Control[]{keyLabel,hotkey,countdownLabel,delay,open,recover});
        shortcuts.Controls.Add(shortcutWarning,1,1);
        shortcuts.SetColumnSpan(shortcutWarning,5);
        root.Controls.Add(shortcuts,0,9);
        foreach(var utility in new[]{refresh,browse,previewButton,crt,open,recover,about,home,editLast}){utility.FlatStyle=FlatStyle.Flat;utility.FlatAppearance.BorderColor=Color.FromArgb(210,218,225);utility.FlatAppearance.BorderSize=1;utility.BackColor=Color.White;utility.ForeColor=Color.FromArgb(40,54,65);}

        settings.AddRange(new Control[]{games,refresh,mode,monitors,fps,quality,encoder,compatibility,cursor,folder,browse,previewButton,hotkey,delay});
        LoadPreferences(); RefreshGames();UpdateSourceHint();
        refresh.Click+=(_,_)=>{RefreshGames();ClearPreview();status.Text=games.SelectedItem!=null?"List refreshed. Your selected application is still available.":$"List refreshed: {games.Items.Count} windows. Select an application from the dropdown.";};
        browse.Click+=(_,_)=>{using var picker=new FolderBrowserDialog{SelectedPath=folder.Text};if(picker.ShowDialog(this)==DialogResult.OK){folder.Text=picker.SelectedPath;SavePreferences();}};
        open.Click+=(_,_)=>{Directory.CreateDirectory(folder.Text);Process.Start(new ProcessStartInfo("explorer.exe",folder.Text){UseShellExecute=true});};
        recover.Click+=async(_,_)=>await RecoverAsync();
        start.Click+=async(_,_)=>await ToggleAsync();
        previewButton.Click+=async(_,_)=>await PreviewAsync();
        hotkey.SelectedIndexChanged+=(_,_)=>{if(Visible) RegisterShortcut();};
        mode.SelectedIndexChanged+=(_,_)=>{appRow.Controls[0].Text=mode.SelectedIndex==0?"App for audio":"Window + audio";monitors.Enabled=mode.SelectedIndex==0;compatibility.Enabled=mode.SelectedIndex==0;UpdateSourceHint();ClearPreview();ShowScope();};
        games.SelectedIndexChanged+=(_,_)=>{
            UpdateSourceHint();ClearPreview();
            if(!busy && recorder==null)ShowScope();
        };
        monitors.SelectedIndexChanged+=(_,_)=>{ClearPreview();ShowScope();};cursor.CheckedChanged+=(_,_)=>ClearPreview();compatibility.CheckedChanged+=(_,_)=>ClearPreview();
        timer.Tick+=(_,_)=>{
            if(recorder?.Active==true) {
                var elapsed=DateTime.Now-began;timerText.Text=elapsed.ToString(@"hh\:mm\:ss");tray.Text="Recording · "+timerText.Text;
                Text="● Recording "+timerText.Text+" · Capture & Release";
                bool minimized=recorder.WindowMinimized;
                bool warn=!minimized && recorder.StillWindow;
                if(!busy && (holdingPicture!=minimized || showingStillWarning!=warn)){
                    holdingPicture=minimized;
                    showingStillWarning=warn;
                    status.Text=holdingPicture?"Recording audio · Window minimized. Restore it to resume the picture.":showingStillWarning?"Recording continues. "+StillAdvice:recordingStatus;
                    status.ForeColor=holdingPicture||showingStillWarning?WarningColor:Color.FromArgb(42,92,78);
                    if(showingStillWarning && !notifiedStill){
                        notifiedStill=true;
                        if(!testing)tray.ShowBalloonTip(5000,"Check window capture",
                            "The picture has barely changed for 12 seconds. Recording continues. Check playback if the game is moving.",ToolTipIcon.Warning);
                    }
                }
                if(elapsed.TotalHours>=5.5) _=StopAsync("Recording reached its file-size safety limit.");
            }
        };timer.Start();
        var menu=new ContextMenuStrip();menu.Items.Add("Show recorder",null,(_,_)=>{Show();WindowState=FormWindowState.Normal;Activate();});
        menu.Items.Add("Start / stop",null,async(_,_)=>await ToggleAsync());
        menu.Items.Add("Exit",null,(_,_)=>Close());tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(_,_)=>{Show();WindowState=FormWindowState.Normal;Activate();};
        VisibleChanged+=(_,_)=>{
            if(closing||IsDisposed||Disposing)return;
            tray.Visible=Visible;
            if(Visible){
                RefreshGames();ClearPreview();UpdateSourceHint();RegisterShortcut();
                editLast.Visible=File.Exists(lastOutput);
            }else{
                if(hotkeyRegistered)Native.UnregisterHotKey(Handle,1);
                hotkeyRegistered=false;SavePreferences();
            }
        };
        DisplayLayout.Finish(this,root,new Size(868,625));
        FormClosing+=OnClosing;
        Disposed+=(_,_)=>{timer.Dispose();tray.Dispose();menu.Dispose();preview.Image?.Dispose();};
    }
    static void SetupCombo(ComboBox c) {c.DropDownStyle=ComboBoxStyle.DropDownList;c.Anchor=AnchorStyles.Left|AnchorStyles.Right;c.Width=220;}
    static Control Row(string label,Control middle,Control right)
    {
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=new Padding(0)};
        row.ColumnStyles.Add(new(SizeType.Absolute,150));row.ColumnStyles.Add(new(SizeType.Percent,100));row.ColumnStyles.Add(new(SizeType.Absolute,235));
        row.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,0);middle.Anchor=AnchorStyles.Left|AnchorStyles.Right;row.Controls.Add(middle,1,0);right.Anchor=AnchorStyles.Left|AnchorStyles.Right;row.Controls.Add(right,2,0);return row;
    }
    void RefreshGames()
    {
        var previous=games.SelectedItem as GameWindow;games.Items.Clear();games.Items.AddRange(Native.Windows().ToArray());
        for(int i=0;i<games.Items.Count;i++) if(previous is not null && games.Items[i] is GameWindow w && w.Handle==previous.Handle && w.Pid==previous.Pid){games.SelectedIndex=i;return;}
        // Require explicit selection rather than capturing an arbitrary application's audio.
        games.SelectedIndex=-1;
    }
    void UpdateSourceHint()
    {
        instructions.Text=mode.SelectedIndex==0
            ? "Picture: everything visible on the selected monitor, including other windows and notifications.\nAudio: only the selected application and related processes. No microphone.\nEnter fullscreen before recording starts. Switching away may interrupt capture; the captured part is saved."
            : mode.SelectedIndex==2
            ? "Picture: only the selected window. Windows may outline it during capture.\nAudio: this application and related processes, including other browser tabs. No microphone.\nResizes fit the first frame. Starts on restore. While minimized, the picture holds and audio continues."
            : "Picture: only the application window selected above. Keep that window restored.\nAudio: that application and related processes; browser audio can include other tabs. No microphone.\nIf a game or Chrome freezes or appears black, try Window · Windows capture (test).";
    }
    void ClearPreview()
    {
        var old=preview.Image;
        preview.Image=null;
        old?.Dispose();
        previewHint.Visible=true;
        previewHint.Text=games.SelectedItem==null
            ?"Select an application above to enable preview and recording."
            :"Check the picture before recording.";
        if(!busy && recorder==null)start.Enabled=previewButton.Enabled=games.SelectedItem!=null;
    }
    void ShowScope()
    {
        if(busy || recorder!=null)return;
        status.ForeColor=Color.FromArgb(42,92,78);
        if(games.SelectedItem is not GameWindow app){
            status.Text=mode.SelectedIndex==0?"Choose which app’s sound to record.":"Choose the window to record.";
            return;
        }
        string picture=mode.SelectedIndex==0?$"Entire monitor · {monitors.Text}":$"One window · {app.ProcessName}";
        status.Text=$"{picture}    •    Audio from {app.ProcessName} and related processes";
    }
    CaptureOptions Options()
    {
        if(games.SelectedItem is not GameWindow game) throw new InvalidOperationException("Open your application, click Refresh applications, then select its window from the dropdown.");
        if(monitors.SelectedItem is not MonitorTarget monitor) throw new InvalidOperationException("Select a monitor.");
        string[] codecs={"libx264","h264_nvenc"};
        return new(game,monitor,mode.SelectedIndex>0,mode.SelectedIndex==0 && compatibility.Checked,fps.SelectedIndex==1?60:30,
            quality.SelectedIndex==2?720:quality.SelectedIndex==3?16384:1080,quality.SelectedIndex==1?19:23,
            codecs[Math.Max(0,encoder.SelectedIndex)],cursor.Checked,folder.Text,mode.SelectedIndex==2);
    }
    void SetSettings(bool enabled)
    {
        foreach(var c in settings)c.Enabled=enabled;
        if(enabled){editLast.Visible=File.Exists(lastOutput);monitors.Enabled=mode.SelectedIndex==0;compatibility.Enabled=mode.SelectedIndex==0;}
    }
    void RegisterShortcut()
    {
        if(hotkeyRegistered)Native.UnregisterHotKey(Handle,1);
        string text=hotkey.Text;var key=(Keys)Enum.Parse(typeof(Keys),text.Split(' ').Last());
        hotkeyRegistered=Native.RegisterHotKey(Handle,1,(text.Contains("Shift")?0x6u:0x3u)|0x4000u,(uint)key);
        shortcutWarning.Visible=!hotkeyRegistered;
        ShowScope();
        SavePreferences();
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x0312 && m.WParam==1){if(Visible&&hotkeyRegistered&&Enabled)_=ToggleAsync();return;}base.WndProc(ref m);
    }
    async Task WaitForWindowAsync(GameWindow game,CancellationToken cancel)
    {
        // Don't force a restore or touch focus. No audio, video or session
        // files until the chosen window has a stable, visible size.
        start.Text="Cancel start";
        Native.Rect? previous=null;
        long stableSince=0;
        while(true){
            cancel.ThrowIfCancellationRequested();
            if(!Native.SameProcess(game))throw new InvalidOperationException("Window closed. Refresh applications and select it again.");
            if(Native.IsIconic(game.Handle) || !Native.IsWindowVisible(game.Handle) ||
               !Native.GetWindowRect(game.Handle,out var rect) || rect.Right-rect.Left<2 || rect.Bottom-rect.Top<2){
                previous=null;
                status.Text="Waiting for the selected window. Restore it to start recording.";
            }else{
                if(previous is not { } last || last.Right-last.Left!=rect.Right-rect.Left || last.Bottom-last.Top!=rect.Bottom-rect.Top){
                    previous=rect;
                    stableSince=Environment.TickCount64;
                    status.Text="Waiting for the window size to settle…";
                }else if(Environment.TickCount64-stableSince>=250)return;
            }
            await Task.Delay(80,cancel);
        }
    }
    async Task ToggleAsync()
    {
        if(!Visible||!Enabled)return;
        if(countdown!=null){countdown.Cancel();return;}
        if(busy)return;
        if(recorder==null && games.SelectedItem==null){status.Text="Select an application before recording.";return;}
        if(recorder?.Active==true){await StopAsync();return;}
        CaptureOptions o;
        try{o=Options();}catch(Exception e){ShowError(e.Message);return;}
        busy=true;SetSettings(false);SavePreferences();countdown=new();start.Text="Cancel countdown";
        try {
            for(int left=(int)delay.Value;left>0;left--){status.Text=$"Recording in {left}s — return to your application";await Task.Delay(1000,countdown.Token);}
            if(o.ModernWindow)await WaitForWindowAsync(o.Game,countdown.Token);
            countdown.Dispose();countdown=null;start.Enabled=false;status.Text="Starting capture…";
            recorder?.Dispose();recorder=new();
            recorder.Failed+=message=>{if(!IsDisposed && IsHandleCreated)BeginInvoke(async()=>await StopAsync(message));};
            await recorder.StartAsync(o);
            holdingPicture=showingStillWarning=notifiedStill=false;
            began=DateTime.Now;status.ForeColor=Color.FromArgb(42,92,78);status.Text=recordingStatus=$"Recording · {(o.WindowMode?"selected window":"entire monitor")} · {o.Game.ProcessName} audio only";start.Text="Stop & save";start.Enabled=true;
            // No Activate, Focus, Restore, game keystrokes, or foreground-window calls here.
        } catch(OperationCanceledException){status.Text="Recording start cancelled";ResetIdle();}
        catch(Exception e){ShowError(e.Message+RecoveryMessage());recorder?.Dispose();recorder=null;ResetIdle();}
        finally{countdown?.Dispose();countdown=null;busy=false;}
    }
    string RecoveryMessage()=>recorder?.RecoveryPath is string p ? "\n\nSession files: "+p : "";
    async Task StopAsync(string? reason=null)
    {
        if(busy || recorder==null)return;busy=true;start.Enabled=false;status.Text="Saving MP4…";
        try{
            lastOutput=await recorder.StopAsync(reason);
            status.Text=CaptureMessages.Saved(lastOutput,reason);
            if(reason==null && recorder.SawStillWindow)
                status.Text+="\nPicture barely changed for at least 12 seconds. Check playback before editing.";
            status.ForeColor=reason==null&&!recorder.SawStillWindow?Color.FromArgb(42,92,78):WarningColor;
        }
        catch(Exception e){ShowError(e.Message+RecoveryMessage());status.Text="Save failed · session files kept";}
        finally{recorder.Dispose();recorder=null;busy=false;ResetIdle(preserveStatus:true);}
    }
    void ResetIdle(bool preserveStatus=false)
    {
        SetSettings(true);start.Enabled=previewButton.Enabled=games.SelectedItem!=null;start.Text="Start recording";Text="Capture & Release · Record screen · 1.0.0";tray.Text="Capture & Release";
        if(!preserveStatus && status.Text.StartsWith("Starting")) status.Text="Ready";
    }
    async Task PreviewAsync()
    {
        if(busy)return;busy=true;SetSettings(false);start.Enabled=false;
        string temp=Path.Combine(Path.GetTempPath(),"LocalScreenRecorder-preview-"+Guid.NewGuid().ToString("N")+".png");
        try {
            var target=Options();
            if(target.ModernWindow && Native.IsIconic(target.Game.Handle)){
                ClearPreview();
                status.Text="Restore the window to preview it. Start recording can wait for you to restore it.";
                return;
            }
            status.Text=target.WindowMode?"Checking for movement over 2.4 seconds…":"Checking capture…";
            bool still=await Recorder.PreviewAsync(target,temp);
            using var image=Image.FromFile(temp);var old=preview.Image;preview.Image=new Bitmap(image);old?.Dispose();previewHint.Visible=false;
            status.ForeColor=still?WarningColor:Color.FromArgb(42,92,78);
            status.Text=still?StillAdvice:target.WindowMode?"Picture changed during preview. Check that it shows the game.":"Preview ready — check the picture";
        }catch(Exception e){ShowError(e.Message);status.Text="Preview failed";}
        finally{if(File.Exists(temp))File.Delete(temp);busy=false;SetSettings(true);start.Enabled=previewButton.Enabled=games.SelectedItem!=null;}
    }
    async Task RecoverAsync()
    {
        if(busy || recorder!=null)return;
        using var picker=new OpenFileDialog{Title="Open session.json in an interrupted .recording folder",Filter="Recording session (session.json)|session.json",InitialDirectory=folder.Text};
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        busy=true;SetSettings(false);start.Enabled=false;status.Text="Recovering recording…";
        try {
            using var data=JsonDocument.Parse(File.ReadAllText(picker.FileName));
            var sessionFolder=Path.GetDirectoryName(picker.FileName)!;
            var audioTime=data.RootElement.GetProperty("audioStart").GetDouble();
            string output=Path.Combine(Path.GetDirectoryName(sessionFolder)!,"Recovered-"+DateTime.Now.ToString("yyyy-MM-dd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..4]+".mp4");
            lastOutput=await Recorder.FinalizeAsync(sessionFolder,audioTime,output);
            status.Text="Recovered · "+Path.GetFileName(output);
        }catch(Exception e){ShowError(e.Message);status.Text="Recovery failed · original files kept";}
        finally{busy=false;SetSettings(true);start.Enabled=previewButton.Enabled=games.SelectedItem!=null;}
    }
    void ShowError(string message)
    {
        // Capture failures must not pull a fullscreen game out of focus.
        if(Native.GetForegroundWindow()==Handle)MessageBox.Show(this,message,"Capture & Release",MessageBoxButtons.OK,MessageBoxIcon.Information);
        else {status.Text=message.Split('\n')[0];tray.Text="Capture & Release · needs attention";}
    }
    async void OnClosing(object? sender,FormClosingEventArgs e)
    {
        if(closing)return;
        if(busy && countdown==null){e.Cancel=true;status.Text="Please wait for the current operation to finish";return;}
        if(countdown!=null){e.Cancel=true;countdown.Cancel();return;}
        if(recorder!=null){e.Cancel=true;await StopAsync();BeginInvoke((Action)Close);return;}
        closing=true;SavePreferences();timer.Stop();tray.Visible=false;if(hotkeyRegistered)Native.UnregisterHotKey(Handle,1);
    }
    void LoadPreferences()
    {
        if(testing)return;
        try{string path=File.Exists(preferencesPath)?preferencesPath:File.Exists(stablePreferencesPath)?stablePreferencesPath:File.Exists(releasePreferencesPath)?releasePreferencesPath:File.Exists(previousPreferencesPath)?previousPreferencesPath:legacyPreferencesPath;if(!File.Exists(path))return;
            var p=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));if(p==null)return;
            if(!string.IsNullOrWhiteSpace(p.Folder))folder.Text=p.Folder;fps.SelectedIndex=p.Fps==60?1:0;
            quality.SelectedIndex=p.Height==720?2:p.Height>1080?3:p.Crf==19?1:0;delay.Value=Math.Clamp(p.Delay,0,30);
            if(hotkey.Items.Contains(p.Hotkey))hotkey.SelectedItem=p.Hotkey;cursor.Checked=p.Cursor;compatibility.Checked=p.Compatibility;
            encoder.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{"libx264","h264_nvenc"},p.Encoder));
        }catch{}
    }
    void SavePreferences()
    {
        if(testing)return;
        try{Directory.CreateDirectory(Path.GetDirectoryName(preferencesPath)!);string[] codecs={"libx264","h264_nvenc"};
            var p=new Preferences(folder.Text,fps.SelectedIndex==1?60:30,quality.SelectedIndex==2?720:quality.SelectedIndex==3?16384:1080,
                quality.SelectedIndex==1?19:23,(int)delay.Value,hotkey.Text,cursor.Checked,compatibility.Checked,codecs[Math.Max(0,encoder.SelectedIndex)]);
            File.WriteAllText(preferencesPath,JsonSerializer.Serialize(p,new JsonSerializerOptions{WriteIndented=true}));
        }catch{}
    }
    internal async Task RunUiSelfTestAsync(string path)
    {
        string testFolder=Path.GetFullPath(path);Directory.CreateDirectory(testFolder);
        var report=new Dictionary<string,object>();Process? scene=null;
        async Task Until(Func<bool> condition,int seconds=25) {
            var timeout=DateTime.UtcNow.AddSeconds(seconds);
            while(!condition()){if(DateTime.UtcNow>timeout)throw new TimeoutException("UI check timed out: "+status.Text);await Task.Delay(50);}
        }
        try {
            await Task.Delay(300);
            var layoutSizes=new[]{new Size(900,780),new Size(780,740)};
            foreach(var size in layoutSizes) {
                ClientSize=size;PerformLayout();Application.DoEvents();
                foreach(var c in settings.Append(start)) {
                    if(c.Parent==null||!c.Visible)continue;
                    var bounds=RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                    if(bounds.Right>ClientSize.Width || bounds.Bottom>ClientSize.Height || bounds.Left<0 || bounds.Top<0)
                        throw new Exception("A control is outside the window: "+c.Text);
                }
            }
            ClientSize=new Size(900,780);report["layoutAtTwoSizes"]=true;
            using(var aboutDialog=new AboutForm()) {
                if(!AboutForm.Credits.Contains("Ibrahim Samir") || !AboutForm.Credits.Contains("GPL-3.0") || !AboutForm.Credits.Contains("FFmpeg"))throw new Exception("About credits are incomplete");
                report["aboutCredits"]=true;
            }
            mode.SelectedIndex=1;UpdateSourceHint();
            if(!instructions.Text.Contains("Chrome") || monitors.Enabled)throw new Exception("Window source guidance is missing");
            mode.SelectedIndex=0;UpdateSourceHint();
            if(!instructions.Text.Contains("everything visible") || !monitors.Enabled)throw new Exception("Screen source guidance is missing");
            report["screenWindowGuidance"]=true;
            // Another recorder may still be open. Test with a free shortcut without
            // changing either app's saved preferences or sending real keyboard input.
            if(!hotkeyRegistered) foreach(var candidate in hotkey.Items.Cast<string>()) {
                hotkey.SelectedItem=candidate;if(hotkeyRegistered)break;
            }
            if(!hotkeyRegistered)throw new Exception("No test shortcut could be registered");
            bool shortcutPaused=false;
            using(var closeCrt=new System.Windows.Forms.Timer{Interval=150}){
                closeCrt.Tick+=(_,_)=>{var dialog=Application.OpenForms.OfType<CrtForm>().FirstOrDefault();if(dialog==null)return;shortcutPaused=!hotkeyRegistered;dialog.Close();closeCrt.Stop();};
                closeCrt.Start();crtPreview.PerformClick();
            }
            if(!shortcutPaused||!hotkeyRegistered)throw new Exception("CRT dialog did not pause/restore the recorder shortcut");
            report["crtDialogPausesAndRestoresShortcut"]=true;
            bool covered=Environment.GetCommandLineArgs().Contains("--covered-test");
            using var cover=covered ? new Form {FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
                BackColor=Color.Magenta,TopMost=true,ShowInTaskbar=false} : null;
            bool staticTest=Environment.GetCommandLineArgs().Contains("--static-test");
            scene=Process.Start(new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,ArgumentList={"--test-scene","--tone=440","--owner="+Environment.ProcessId,covered?"--small-scene":"--full-scene",staticTest?"--fixed-picture":"--animated"}})!;
            await Task.Delay(1500);RefreshGames();
            games.SelectedItem=games.Items.Cast<GameWindow>().First(w=>w.Pid==scene.Id);
            var selectedHandle=((GameWindow)games.SelectedItem!).Handle;RefreshGames();
            if((games.SelectedItem as GameWindow)?.Handle!=selectedHandle)throw new Exception("Refresh changed the selected window");
            encoder.SelectedIndex=0;fps.SelectedIndex=0;quality.SelectedIndex=0;compatibility.Checked=false;
            if(staticTest||Environment.GetCommandLineArgs().Contains("--window-test"))mode.SelectedIndex=1;
            bool modernTest=covered||Environment.GetCommandLineArgs().Contains("--modern-test");
            if(modernTest)mode.SelectedIndex=2;
            if(cover!=null){
                fps.SelectedIndex=1;
                Native.GetWindowRect(selectedHandle,out var rect);
                cover.Bounds=new Rectangle(rect.Left+80,rect.Top+80,400,320);
                cover.Show();await Task.Delay(300);
            }
            if(modernTest && (compatibility.Enabled||monitors.Enabled||!Options().ModernWindow||!Options().WindowMode))
                throw new Exception("Unexpected scope for Windows capture");
            if(Environment.GetCommandLineArgs().Contains("--gpu-test"))encoder.SelectedIndex=1;
            report["captureMode"]=mode.Text;report["encoder"]=encoder.Text;
            folder.Text=testFolder;var game=(GameWindow)games.SelectedItem!;
            await PreviewAsync();if(preview.Image==null)throw new Exception("UI preview did not load");
            report["previewLoaded"]=true;
            if(covered){
                var pixel=((Bitmap)preview.Image).GetPixel(160,240);
                if(pixel.R>150 && pixel.B>150 && pixel.G<100)throw new Exception("Cover visible in preview");
                report["coveredWindowPreview"]=true;
            }
            if(mode.SelectedIndex>0){
                if((status.Text==StillAdvice)!=staticTest)throw new Exception("Unexpected motion result: "+status.Text);
                report["motionPreview"]=status.Text;
            }
            delay.Value=3;
            Native.PostMessage(Handle,0x0312,1,0);await Until(()=>countdown!=null);
            await Task.Delay(200);Native.PostMessage(Handle,0x0312,1,0);await Until(()=>!busy && countdown==null);
            if(Directory.EnumerateDirectories(testFolder,".recording-*").Any())throw new Exception("Cancelled countdown started a capture");
            report["countdownCancellation"]=true;
            Native.GetWindowRect(game.Handle,out var before);var foreground=Native.GetForegroundWindow();
            delay.Value=0;Native.PostMessage(Handle,0x0312,1,0);await Until(()=>recorder?.Active==true);
            if(start.Text!="Stop & save" || games.Enabled || crtPreview.Enabled)throw new Exception("Incorrect recording controls");
            if(staticTest){
                await Until(()=>showingStillWarning,18);
                if(recorder?.Active!=true || !status.Text.Contains("Recording continues"))throw new Exception("Static warning stopped capture");
                report["staticWarningWhileRecording"]=true;
            }else await Task.Delay(2500);
            Native.PostMessage(Handle,0x0312,1,0);await Until(()=>!busy && recorder==null);
            if(lastOutput==null || !File.Exists(lastOutput))throw new Exception("Shortcut stop did not save a video");
            Native.GetWindowRect(game.Handle,out var after);
            if(!before.Equals(after)||foreground!=Native.GetForegroundWindow())throw new Exception("UI capture changed target bounds or focus");
            if(!start.Enabled || !games.Enabled || !editLast.Visible)throw new Exception("Controls were not restored after saving");
            report["shortcutRegistered"]=hotkeyRegistered;report["hotkeyMessageStartStop"]=true;
            report["windowBoundsAndFocusUnchanged"]=true;report["output"]=lastOutput;
            if(!status.Text.StartsWith("Saved:") || status.Text.Contains("interrupted"))throw new Exception("Normal stop was labelled as an interruption");
            if(status.Text.Contains("Check playback")!=staticTest)throw new Exception("Incorrect saved warning: "+status.Text);
            if(staticTest){report["savedWithWarning"]=true;report["success"]=true;return;}
            if(covered){
                var info=await Recorder.Run(Recorder.Ffprobe,new[]{"-v","error","-select_streams","v:0","-show_entries","stream=width,height","-of","csv=p=0",lastOutput});
                if(info.Out.Trim()!="800,600")throw new Exception("Unexpected covered video size "+info.Out);
                var check=await Recorder.Run(Recorder.Ffmpeg,new[]{"-v","error","-i",lastOutput,"-an","-vf","crop=360:130:100:260,scale=80:-2","-enc_time_base","1:1000","-fps_mode","passthrough","-f","framemd5","-"});
                if(check.Code!=0 || check.Out.Split('\n').Where(l=>l.StartsWith("0,")).Select(l=>l.Split(',').Last()).Distinct().Count()<10)
                    throw new Exception("Insufficient motion behind cover");
                report["coveredWindowVideo"]=true;
            }
            // Exercise the generated window closing or resizing. Classic mode simulates display loss.
            if(covered){
                if(!Native.SameProcess(game) || game.Pid!=scene.Id)throw new Exception("Unexpected target");
                Native.PostMessage(selectedHandle,0x8001,1,0);
                await Until(()=>Native.IsIconic(selectedHandle));
                int sessions=Directory.EnumerateDirectories(testFolder,".recording-*").Count();
                for(int i=0;i<2;i++){
                    Native.PostMessage(Handle,0x0312,1,0);
                    await Until(()=>status.Text.StartsWith("Waiting for the selected"));
                    await Task.Delay(400);
                    if(!start.Enabled || recorder!=null || Directory.EnumerateDirectories(testFolder,".recording-*").Count()!=sessions)
                        throw new Exception("Unexpected capture during wait");
                    if(i==0){
                        Native.PostMessage(Handle,0x0312,1,0);
                        await Until(()=>!busy && countdown==null);
                    }
                }
                report["minimizedWaitAndCancel"]=true;
                Native.PostMessage(selectedHandle,0x8001,2,0);
            }else Native.PostMessage(Handle,0x0312,1,0);
            await Until(()=>recorder?.Active==true);
            await Task.Delay(2000);
            if(covered){
                void ChangeTestWindow(int operation){
                    if(scene.HasExited || !Native.SameProcess(game) || game.Pid!=scene.Id ||
                       !Native.PostMessage(selectedHandle,0x8001,operation,0))throw new Exception("Lost the test window");
                }
                ChangeTestWindow(3);
                await Task.Delay(1600);
                ChangeTestWindow(1);
                await Until(()=>holdingPicture,4);
                await Task.Delay(1200);
                ChangeTestWindow(2);
                await Until(()=>!holdingPicture,4);
                await Task.Delay(1500);
                ChangeTestWindow(4);
                await Task.Delay(1500);
                ChangeTestWindow(5);
                await Task.Delay(1500);
                if(recorder?.Active!=true)throw new Exception("Resize or minimize ended recording: "+status.Text);
                report["continuedAfterResizeAndRestore"]=true;
            }
            if(modernTest)scene.CloseMainWindow();
            else recorder!.InterruptVideoForTest();
            await Until(()=>!busy && recorder==null);
            if(!status.Text.Contains(modernTest?"window closed":"fullscreen or display change") || !status.Text.Contains("Saved captured part:") || !File.Exists(lastOutput))
                throw new Exception("Interrupted capture did not save with a clear reason: "+status.Text);
            if(covered){
                if(Directory.GetFiles(testFolder,"*.mp4").Length!=2)throw new Exception("Unexpected output count");
                report["adaptiveOutput"]=lastOutput;
            }
            report["simulatedCaptureLossSaved"]=true;report["interruptionMessage"]=status.Text;report["success"]=true;
        }catch(Exception e){report["success"]=false;report["error"]=e.ToString();Environment.ExitCode=1;}
        finally {
            if(recorder!=null)await StopAsync();try{if(scene is {HasExited:false})scene.Kill(true);}catch{}scene?.Dispose();
            await File.WriteAllTextAsync(Path.Combine(testFolder,"ui-report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            Close();
        }
    }
}
