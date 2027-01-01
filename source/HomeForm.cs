using System.Drawing.Drawing2D;

namespace GameplayRecorder;

// A single session owns both tools. Only the visible recorder may own a shortcut.
internal sealed partial class HomeForm : Form
{
    readonly bool testing;
    MainForm? recorder;
    CrtForm? editor;
    readonly TaskCard record = new(true, "Record screen", "Capture a monitor or one window with the selected app’s sound.");
    readonly TaskCard edit = new(false, "Edit video", "Trim, crop, adjust sound or add a CRT effect to a saved video.");
    readonly Button last = new() { Text="Edit last recording", AutoSize=true, Visible=false };
    readonly Label hint = new() { AutoSize=true, Anchor=AnchorStyles.Left, ForeColor=Color.FromArgb(76,94,106) };

    internal HomeForm(bool testing=false)
    {
        this.testing=testing;
        Text="Capture & Release · 1.0.0";
        Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
        Font=new Font("Segoe UI",10);
        BackColor=Color.FromArgb(244,248,249);
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(750,405);
        MinimumSize=Size;
        MaximizeBox=false;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(30,24,30,18),ColumnCount=2,RowCount=4};
        layout.ColumnStyles.Add(new(SizeType.Percent,50));
        layout.ColumnStyles.Add(new(SizeType.Percent,50));
        foreach(int height in new[]{52,46})layout.RowStyles.Add(new(SizeType.Absolute,height));
        layout.RowStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Absolute,58));
        Controls.Add(layout);
        var title=new Label{Text="Capture & Release",UseMnemonic=false,AutoSize=true,Font=new Font("Segoe UI",22,FontStyle.Bold),ForeColor=Color.FromArgb(22,44,52),Anchor=AnchorStyles.Left};
        var about=new Button{Text="About…",AutoSize=true,Anchor=AnchorStyles.Right,FlatStyle=FlatStyle.Flat,BackColor=Color.White};
        about.FlatAppearance.BorderColor=Color.FromArgb(204,217,222);
        about.Click+=(_,_)=>{using var dialog=new AboutForm();dialog.ShowDialog(this);};
        layout.Controls.Add(title,0,0);layout.Controls.Add(about,1,0);
        var prompt=new Label{Text="What would you like to do?",AutoSize=true,ForeColor=hint.ForeColor,Font=new Font("Segoe UI",12)};
        layout.Controls.Add(prompt,0,1);layout.SetColumnSpan(prompt,2);
        layout.Controls.Add(record,0,2);layout.Controls.Add(edit,1,2);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,12,0,0),WrapContents=false};
        hint.Margin=new Padding(3,7,12,0);
        footer.Controls.AddRange(new Control[]{hint,last});
        layout.Controls.Add(footer,0,3);layout.SetColumnSpan(footer,2);
        record.TabIndex=0;edit.TabIndex=1;footer.TabIndex=2;about.TabIndex=3;
        record.Click+=(_,_)=>ShowRecorder();
        edit.Click+=(_,_)=>ShowEditor();
        last.Click+=(_,_)=>OpenLast();
        FileDrop.Enable(this,()=>true,path=>ShowEditor(path));
        RefreshHome();
        FormClosed+=(_,_)=>{recorder?.Dispose();editor?.Dispose();};
    }

    void RefreshHome()
    {
        edit.Text=editor?.HasSource==true?"Resume editing":"Edit video";
        edit.Description=editor?.HasSource==true?"Return to your open file or choose another video.":"Trim, crop, adjust sound or add a CRT effect to a saved video.";
        hint.Text="Drop a video or image here to edit it.";
        last.Visible=File.Exists(recorder?.LastRecording);
    }

    void GoHome(Form tool)
    {
        tool.Hide();
        RefreshHome();
        Show();
        Activate();
    }

    void OpenLast()
    {
        if(recorder?.LastRecording is string path && File.Exists(path))ShowEditor(path);
        else { RefreshHome(); hint.Text="The last recording has been moved or deleted."; }
    }

    internal void ShowRecorder()
    {
        if(recorder==null){
            recorder=new MainForm(testing);
            recorder.HomeRequested+=()=>GoHome(recorder);
            recorder.EditRequested+=ShowEditor;
            recorder.FormClosed+=ToolClosed;
        }
        Hide();
        recorder.Show();
        recorder.Activate();
    }

    internal void ShowEditor(string? path=null)
    {
        if(editor==null){
            editor=new CrtForm(testing){StartPosition=FormStartPosition.CenterScreen};
            editor.HomeRequested+=()=>GoHome(editor);
            editor.FormClosed+=ToolClosed;
        }
        bool choose=path!=null&&!editor.IsCurrentFile(path);
        if(choose && editor.HasSource && !editor.ConfirmReplacement(recorder?.Visible==true?recorder:this))return;
        recorder?.Hide();
        Hide();
        editor.Show();
        editor.Activate();
        if(choose)_=editor.OpenAsync(path!);
    }

    void ToolClosed(object? sender,FormClosedEventArgs e)
    {
        if(sender==recorder)recorder=null;
        if(sender==editor)editor=null;
        Close();
    }
}

internal static class FileDrop
{
    internal static void Enable(Control target,Func<bool> available,Action<string> open)
    {
        string? FilePath(DragEventArgs e) =>
            available() && e.Data?.GetData(DataFormats.FileDrop) is string[] {Length:1} paths &&
            File.Exists(paths[0]) ? paths[0] : null;
        target.AllowDrop=true;
        target.DragEnter+=(_,e)=>e.Effect=FilePath(e)!=null?DragDropEffects.Copy:DragDropEffects.None;
        target.DragDrop+=(_,e)=>{if(FilePath(e) is string path)open(path);};
    }
}

internal sealed class TaskCard : Button
{
    readonly bool capture;
    readonly Font titleFont=new("Segoe UI",16,FontStyle.Bold);
    bool hover;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Description {set{AccessibleDescription=value;Invalidate();}}

    internal TaskCard(bool capture,string title,string description)
    {
        this.capture=capture;
        Text=title;Description=description;
        Dock=DockStyle.Fill;
        Margin=capture?new Padding(3,3,9,3):new Padding(9,3,3,3);
        Cursor=Cursors.Hand;
        FlatStyle=FlatStyle.Flat;
        DoubleBuffered=true;
    }

    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void Dispose(bool disposing){if(disposing)titleFont.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        float scale=DeviceDpi/96f;
        int Px(int n)=>(int)Math.Round(n*scale);
        var accent=capture?Color.FromArgb(15,112,90):Color.FromArgb(41,89,160);
        bool active=hover||Focused;
        g.Clear(active?(capture?Color.FromArgb(231,248,242):Color.FromArgb(235,243,255)):Color.White);
        using var border=new Pen(active?accent:Color.FromArgb(207,220,225),active?2:1);
        g.DrawRectangle(border,1,1,Width-3,Height-3);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(scale,scale);
        using var pen=new Pen(accent,2.2f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        using var fill=new SolidBrush(accent);
        if(capture){
            g.DrawRectangle(pen,24,23,39,26);g.DrawLine(pen,44,49,44,56);g.DrawLine(pen,34,56,54,56);
            g.FillEllipse(fill,38,30,12,12);
        }else{
            g.DrawRectangle(pen,24,23,39,32);g.DrawLine(pen,24,31,63,31);g.DrawLine(pen,24,47,63,47);
            for(int i=32;i<63;i+=8){g.DrawLine(pen,i,23,i,31);g.DrawLine(pen,i,47,i,55);}
            g.FillPolygon(fill,new Point[]{new(40,34),new(40,44),new(49,39)});
        }
        int right=(int)(Width/scale)-26;
        g.DrawLine(pen,right-20,39,right,39);g.DrawLine(pen,right-7,32,right,39);g.DrawLine(pen,right-7,46,right,39);
        g.ResetTransform();
        TextRenderer.DrawText(g,Text,titleFont,new Point(Px(20),Px(71)),Color.FromArgb(22,44,52));
        TextRenderer.DrawText(g,AccessibleDescription,Font,new Rectangle(Px(22),Px(111),Width-Px(44),Height-Px(119)),
            Color.FromArgb(66,85,98),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6));
    }
}
