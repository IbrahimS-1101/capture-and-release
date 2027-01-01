namespace GameplayRecorder;
// A reduced preview needs a low-pass filter to prevent the mask from
// beating against the display. Keep native preview, crop overlay and PNG untouched.
internal sealed class StudioPictureBox:PictureBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool FilterDownscale { get; set; }
    protected override void OnPaint(PaintEventArgs e){
        if(FilterDownscale && SizeMode==PictureBoxSizeMode.Zoom && Image is {} img &&
            (img.Width>ClientSize.Width || img.Height>ClientSize.Height)){
            e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
        }
        base.OnPaint(e);
    }
}

public sealed partial class CrtForm
{
    readonly FrameFolder FrameDirectory=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CaptureAndRelease-1","frame-folder.txt"));
    readonly FlowLayoutPanel tubePanel=AnalogPanel();
    readonly ComboBox tubeMask=new(){Width=205,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Phosphor layout"};
    readonly CheckBox autoMask=new(){Text="Auto mask size",AutoSize=true};
    readonly CheckBox tubeAuto=new(){Text="Auto lines",AutoSize=true},tubeCurved=new(){Text="Curvature",AutoSize=true};
    readonly Label tubeInfo=new(){AutoSize=true,Margin=new Padding(8,5,0,0),ForeColor=Color.FromArgb(35,98,78)};
    readonly NumericUpDown tubeLines=new(){Minimum=8,Maximum=1080,Width=80,AccessibleName="Visible scanlines"};
    readonly TrackBar pitchBar=new(),maskBar=new(),beamBar=new(),spreadBar=new(),blendBar=new(),glowBar=new(),lightBar=new(),bendBar=new();
    bool tubeSync;
    bool UsingTube=>SelectedEffect==VideoFilterKind.Tube;
    TubeOptions ReadTube()=>new(tubeMask.SelectedIndex,autoMask.Checked?0:pitchBar.Value,maskBar.Value,tubeAuto.Checked?0:(int)tubeLines.Value,beamBar.Value,
        spreadBar.Value,blendBar.Value,glowBar.Value,lightBar.Value,tubeCurved.Checked,bendBar.Value);
    void TubeChanged(){
        if(tubeSync||!UsingTube)return;
        Changed();RefreshExportSummary();
    }
    void RefreshTube(){
        if(!UsingTube || tubeSync)return;
        tubeLines.Enabled=!tubeAuto.Checked;bendBar.Enabled=tubeCurved.Checked;
        try{
            if(source==null){tubeInfo.Text="Lines";return;}
            var size=ReadEditOptions().Dimensions(source.Width,source.Height);
            if(autoMask.Checked){
                tubeSync=true;
                try{pitchBar.Value=TubeOptions.AutoPitch(size.Height);}finally{tubeSync=false;}
            }
            int count=ReadTube().Count(size.Height);
            if(tubeAuto.Checked){
                tubeSync=true;tubeLines.Value=count;tubeSync=false;
            }
            tubeInfo.Text=count*2>size.Height?"Dense · softened":$"at {size.Height}p";
        }catch(ArgumentException){tubeInfo.Text="Check crop";}
    }
    void ApplyTube(TubeOptions o){
        o.Validate();tubeSync=true;
        try{
            tubeMask.SelectedIndex=o.Style;autoMask.Checked=o.PitchQuarters==0;pitchBar.Value=autoMask.Checked?28:o.PitchQuarters;maskBar.Value=o.Mask;
            tubeAuto.Checked=o.Lines==0;tubeLines.Value=o.Lines==0?240:o.Lines;
            beamBar.Value=o.Beam;spreadBar.Value=o.Spread;blendBar.Value=o.Blend;
            glowBar.Value=o.Glow;lightBar.Value=o.Brightness;tubeCurved.Checked=o.Curved;bendBar.Value=o.Bend;
        }finally{tubeSync=false;}
        TubeChanged();
    }
    void InitializeTube(Panel content){
        var d=new TubeOptions();
        void Row(params Control[] items){
            var line=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
            line.Controls.AddRange(items);tubePanel.Controls.Add(line);
        }
        Button ButtonFor(string text,Action action){
            var b=new Button{Text=text,AutoSize=true};StyleButton(b,false);
            b.Click+=(_,_)=>{try{action();}catch(Exception ex){Error(ex.Message);}};return b;
        }
        void Heading(string text){
            tubePanel.Controls.Add(new Label{AutoSize=true,Text=text,Font=new Font(Font,FontStyle.Bold),
                ForeColor=Color.FromArgb(28,98,81),Margin=new Padding(3,6,0,3)});
        }
        void Bar(TrackBar b,string text,string tip,int min=0,int max=100){
            var line=new TableLayoutPanel{Width=336,Height=30,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            line.RowStyles.Add(new(SizeType.Percent,100));
            line.ColumnStyles.Add(new(SizeType.Absolute,130));
            line.ColumnStyles.Add(new(SizeType.Percent,100));
            line.ColumnStyles.Add(new(SizeType.Absolute,63));
            var caption=new Label{Dock=DockStyle.Fill,Text=text,TextAlign=ContentAlignment.MiddleLeft};
            var value=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight};
            b.AccessibleName=text;b.AccessibleDescription=tip;b.Maximum=max;b.Minimum=min;b.AutoSize=false;
            b.TickStyle=TickStyle.None;b.Dock=DockStyle.Fill;b.Margin=new Padding(0,6,0,0);
            line.Controls.Add(caption,0,0);line.Controls.Add(b,1,0);line.Controls.Add(value,2,0);
            foreach(Control c in line.Controls)help.SetToolTip(c,tip);
            void ShowValue()=>value.Text=b==pitchBar?$"{b.Value*.25:0.##} px":b.Value+"%";
            b.ValueChanged+=(_,_)=>{ShowValue();if(b==pitchBar && !tubeSync && autoMask.Checked)autoMask.Checked=false;else TubeChanged();};ShowValue();tubePanel.Controls.Add(line);
        }
        tubeMask.Items.AddRange(TubeOptions.Names);
        Row(tubeMask,ButtonFor("Reset",()=>ApplyTube(d)));
        help.SetToolTip(tubeMask,"Aperture grille uses vertical stripes, Slot mask uses staggered bars and Shadow mask uses dots.");
        
        help.SetToolTip(tubeAuto,"Match the output height automatically. Uncheck to set a specific scanline count.");
        Row(autoMask);
        help.SetToolTip(autoMask,"Follow export height. Moving RGB repeat switches to manual size.");
        Bar(pitchBar,"RGB repeat","Width of one red, green and blue group. Smaller values make a finer pattern.",12,96);
        Bar(maskBar,"Mask strength","Lower this if colored dots make small text hard to read.");
        Heading("Scanlines");
        Row(tubeAuto,tubeLines,tubeInfo);
        Bar(beamBar,"Scanline depth","Increase the separation between rows of light.");
        Bar(spreadBar,"Bright area spread","Let brighter rows expand into the gaps beside them.");
        Heading("Light and focus");
        Bar(blendBar,"Horizontal blend","Soften hard edges by blending nearby pixels along each row.");
        Bar(glowBar,"Glow","Spread light around bright details.");
        Bar(lightBar,"Brightness","Adjust the overall light level before highlights are compressed.",65,175);
        Row(tubeCurved);
        Bar(bendBar,"Bend","Turn on Curvature to bend the edges. Turning it off keeps this value.");
        Row(ButtonFor("Load preset…",()=>{
            using var picker=new OpenFileDialog{Filter="CRT Studio preset|*.json"};
            if(picker.ShowDialog(this)==DialogResult.OK)ApplyTube(TubeOptions.Parse(File.ReadAllText(picker.FileName)));
        }),ButtonFor("Save preset…",()=>{
            using var picker=new SaveFileDialog{Filter="CRT Studio preset|*.json",FileName="CRT Studio.json"};
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase) || string.Equals(source?.Path,picker.FileName,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a separate .json file.");
            File.WriteAllText(picker.FileName,ReadTube().Json());
        }));

        tubeMask.SelectedIndexChanged+=(_,_)=>TubeChanged();tubeLines.ValueChanged+=(_,_)=>TubeChanged();
        tubeCurved.CheckedChanged+=(_,_)=>TubeChanged();tubeAuto.CheckedChanged+=(_,_)=>TubeChanged();
        autoMask.CheckedChanged+=(_,_)=>TubeChanged();
        ApplyTube(d);content.Controls.Add(tubePanel);
    }
}
