namespace GameplayRecorder;

public sealed record PixelGrid(int Width,int Height,bool RotateForPortrait=false)
{
    public (int Width,int Height) Resolve(int width,int height)
    {
        if(Width is <2 or >8192 || Height is <2 or >8192)
            throw new ArgumentException("Pixel grid dimensions must be between 2 and 8192.");
        var (w,h)=RotateForPortrait && height>width?(Height,Width):(Width,Height);
        return (Math.Min(w,width),Math.Min(h,height));
    }
}

public sealed partial class CrtForm
{
    static readonly (string Label,PixelGrid? Grid)[] grids={
        ("Off",null),
        ("Early DOS · 160 × 100",new(160,100,true)),
        ("Classic DOS · 320 × 200",new(320,200,true)),
        ("DOS high resolution · 640 × 400",new(640,400,true)),
        ("Classic PC · 640 × 480",new(640,480,true)),
        ("Custom…",null)
    };
    readonly TableLayoutPanel pixelPanel=new(){Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=3,Margin=new Padding(0,0,0,4)};
    readonly ComboBox gridChoice=new(){DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,AccessibleName="Pixelation"};
    readonly NumericUpDown gridWidth=GridNumber("Grid width",320),gridHeight=GridNumber("Grid height",200);
    readonly FlowLayoutPanel gridFields=new(){AutoSize=true,WrapContents=false,Margin=Padding.Empty,Visible=false};
    readonly Label gridHint=new(){AutoSize=true,ForeColor=Color.DimGray,Margin=new Padding(3,2,3,4)};
    static NumericUpDown GridNumber(string name,int initial)=>new(){Minimum=2,Maximum=8192,Value=initial,Width=80,AccessibleName=name};
    PixelGrid? SelectedGrid=>UsingTube || IsAnalog || SelectedEffect==VideoFilterKind.Crt || gridChoice.SelectedIndex<=0 ? null :
        grids[gridChoice.SelectedIndex].Grid ?? new PixelGrid((int)gridWidth.Value,(int)gridHeight.Value);
    string GridSize(){
        if(SelectedGrid is not {} grid)return "";
        if(source!=null){
            try{
                var size=ReadEditOptions().Dimensions(source.Width,source.Height);
                var (w,h)=grid.Resolve(size.Width,size.Height);
                return $"{w}×{h}";
            }catch(ArgumentException){return "—";}
        }
        return $"{grid.Width}×{grid.Height}";
    }
    string GridSuffix=>SelectedGrid==null?"":"-Pixels-"+GridSize().Replace('×','x');
    string PictureLook(VideoFilterKind kind)=>SelectedGrid==null?VideoEffects.Name(kind):
        (kind==VideoFilterKind.Original?"Pixels":VideoEffects.Name(kind))+" · "+GridSize();

    Control PixelControls()
    {
        pixelPanel.ColumnStyles.Add(new(SizeType.AutoSize));
        pixelPanel.ColumnStyles.Add(new(SizeType.Percent,100));
        for(int i=0;i<3;i++)pixelPanel.RowStyles.Add(new(SizeType.AutoSize));
        pixelPanel.Controls.Add(new Label{Text="Pixelation",AutoSize=true,Anchor=AnchorStyles.Left},0,0);
        gridChoice.Items.AddRange(grids.Select(x=>x.Label).ToArray());
        gridChoice.SelectedIndex=0;
        pixelPanel.Controls.Add(gridChoice,1,0);
        gridFields.Controls.AddRange(new Control[]{
            new Label{Text="Width",AutoSize=true,Margin=new Padding(3,6,2,0)},gridWidth,
            new Label{Text="Height",AutoSize=true,Margin=new Padding(12,6,2,0)},gridHeight});
        pixelPanel.Controls.Add(gridFields,0,1);pixelPanel.SetColumnSpan(gridFields,2);
        pixelPanel.Controls.Add(gridHint,0,2);pixelPanel.SetColumnSpan(gridHint,2);
        help.SetToolTip(gridChoice,"Presets rotate for portrait. Custom uses the exact axes. The grid is capped at the output size. CRT keeps its own settings.");
        void Adjust(object? sender,EventArgs args){Changed();RefreshExportSummary();}
        gridChoice.SelectedIndexChanged+=Adjust;gridWidth.ValueChanged+=Adjust;gridHeight.ValueChanged+=Adjust;
        RefreshPixels();
        return pixelPanel;
    }
    void RefreshPixels(){
        if(gridChoice.SelectedIndex<0)return;
        pixelPanel.Visible=!UsingTube && !IsAnalog && SelectedEffect!=VideoFilterKind.Crt;
        gridFields.Visible=gridChoice.SelectedIndex==grids.Length-1;
        bool active=SelectedGrid!=null;
        gridHint.Visible=active;
        gridHint.Text=active?$"Grid {GridSize()} · Export size and shape stay the same.":"";
        noEffect.Text=active?"Pixelation with original colors\n\nChoose Result to see the enlarged pixels.":
            "Original picture\n\nChoose a filter or pixelation above.";
    }
}
