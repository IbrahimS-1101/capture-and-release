namespace GameplayRecorder;

public sealed partial class CrtForm
{
    static FlowLayoutPanel AnalogPanel()=>new(){Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,
        WrapContents=false,Visible=false,BackColor=Color.White,Padding=new Padding(10)};
    readonly FlowLayoutPanel filmPanel=AnalogPanel(),tapePanel=AnalogPanel();
    readonly TrackBar grain=new(),grainSize=new(),softness=new(),bleed=new(),wobble=new(),tapeNoise=new(),tracking=new();
    bool IsAnalog=>SelectedEffect is VideoFilterKind.FilmGrain or VideoFilterKind.Vhs;
    AnalogOptions? ReadAnalog()=>IsAnalog?new(grain.Value,grainSize.Value,softness.Value,bleed.Value,wobble.Value,tapeNoise.Value,tracking.Value):null;
    void InitializeAnalog(Panel content){
        var d=new AnalogOptions();
        void Build(FlowLayoutPanel panel,string title,string note,params (TrackBar Bar,string Label,int Default,string Hint)[] items){
            panel.Controls.Add(new Label{Text=title,AutoSize=true,Font=new Font(Font,FontStyle.Bold),Margin=new Padding(4,4,4,8)});
            void Note(string text)=>panel.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(326,0),Text=text,
                ForeColor=Color.FromArgb(76,86,99),Margin=new Padding(4,4,4,10)});
            Note(note);
            foreach(var item in items){
                item.Bar.Maximum=100;item.Bar.Value=item.Default;
                AddSlider(item.Label,item.Bar,0,item.Hint,panel);
            }
            var reset=new Button{Text=title=="VHS"?"Reset VHS":"Reset grain",AutoSize=true};StyleButton(reset,false);
            reset.Click+=(_,_)=>{foreach(var item in items)item.Bar.Value=item.Default;};
            panel.Controls.Add(reset);
            Note("Choose Result for a still or play a sample to see motion. Requires Vulkan.");
            content.Controls.Add(panel);
        }
        Build(filmPanel,"Film grain","Moving monochrome texture. Use 100% view to judge fine grain.",
            (grain,"Amount",d.Grain,"Adds fine light and dark variations. Zero removes grain."),
            (grainSize,"Grain size",d.Size,"Move right for larger, softer grains."));
        Build(tapePanel,"VHS","Simulate analog tape playback. The audio stays unchanged.",
            (softness,"Softness",d.Softness,"Soften horizontal detail."),
            (bleed,"Color bleed",d.Bleed,"Spread color past the edges of bright objects."),
            (wobble,"Horizontal wobble",d.Wobble,"Bend vertical edges slightly as the tape plays."),
            (tapeNoise,"Tape noise",d.Noise,"Add moving static and fine horizontal streaks."),
            (tracking,"Tracking distortion",d.Tracking,"Add a traveling band of distortion and bottom-edge flutter."));
    }
}