using System.Drawing.Drawing2D;

namespace GameplayRecorder;

// Times are seconds in the original source. The slider never quantizes the
// numeric fields until the user actually moves a mark.
internal sealed class ClipTimeline : Control
{
    internal enum Part { Position, Start, End }
    internal event Action<Part,double>? Moved;
    internal event Action<Part>? Committed;
    internal double Duration {get; private set;}
    internal double Start {get; private set;}
    internal double End {get; private set;}
    internal double Position {get; private set;}
    Part? drag;
    int grabOffset;
    double initial;
    bool keyboardSeek;
    static readonly Color Green=Color.FromArgb(28,111,88);
    static readonly Color Blue=Color.FromArgb(26,91,184);
    static readonly Color Ink=Color.FromArgb(40,54,65);

    public ClipTimeline()
    {
        DoubleBuffered=true;
        SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
        BackColor=Color.White;
        Margin=new Padding(3,0,3,3);
        Dock=DockStyle.Fill;
        TabStop=true;
        AccessibleName="Video timeline";
        AccessibleRole=AccessibleRole.Slider;
        AccessibleDescription="Arrows seek by a tenth of a second. Use the Trim tab for exact start and end times.";
    }
    internal void Sync(double duration,double start,double end,double position)
    {
        Duration=duration;Start=start;End=end;Position=position;
        Invalidate();
    }

    int D(int pixels)=>LogicalToDeviceUnits(pixels);
    int LeftEdge=>D(22);
    int Span=>Math.Max(1,ClientSize.Width-2*LeftEdge);
    int BarTop=>Height-D(32);
    internal int X(double value)=>LeftEdge+(int)Math.Round(Span*Math.Clamp(value/Math.Max(.000001,Duration),0,1));
    double TimeAt(int x)=>Math.Clamp((x-LeftEdge)/(double)Span,0,1)*Duration;
    Rectangle Grip(Part part)=>new(X(part==Part.Start?Start:End)-(part==Part.Start?D(15):0),
        BarTop-D(3),D(15),D(25));
    Part Hit(Point point)
    {
        // Handles face outwards so a very short selection can still be opened.
        if(Grip(Part.Start).Contains(point))return Part.Start;
        if(Grip(Part.End).Contains(point))return Part.End;
        return Part.Position;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(Duration<=0 || Width<=2*LeftEdge)return;
        var g=e.Graphics;
        int a=X(Start),b=X(End),cursor=X(Position);
        bool valid=End>Start;
        Color selected=valid?Green:Color.Firebrick;
        using var range=new SolidBrush(selected);
        using var play=new SolidBrush(Blue);
        using var digits=new Font(Font,FontStyle.Bold);
        using var labels=new Font(Font.FontFamily,8.25f);
        using var ruler=new Pen(Color.FromArgb(148,166,179));
        using var track=new SolidBrush(Color.FromArgb(223,231,236));
        using var fill=new SolidBrush(Color.FromArgb(197,234,220));
        using var outline=new Pen(selected,D(1));
        using var marker=new Pen(Blue,D(2));
        using var edge=new Pen(Color.FromArgb(215,224,231));
        g.DrawRectangle(edge,0,0,Width-1,Height-1);
        void Readout(int column,string name,double time,Color color)
        {
            int x=column*Width/4,w=Width/4;
            const TextFormatFlags align=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g,name,labels,new Rectangle(x,D(3),w,D(17)),color,align);
            TextRenderer.DrawText(g,time<0?"—":TrimSelection.Time(time),digits,new Rectangle(x,D(19),w,D(19)),color,align);
        }
        Readout(0,"Preview",Position,Blue);
        Readout(1,"Start",Start,selected);
        Readout(2,"End",End,selected);
        Readout(3,"Kept",valid?End-Start:-1,valid?Ink:selected);
        int top=BarTop,h=D(19);
        g.FillRectangle(track,LeftEdge,top,Span,h);
        for(int i=0;i<=40;i++){
            int x=LeftEdge+(int)Math.Round(i*Span/40.0);
            g.DrawLine(ruler,x,top-D(i%5==0?7:3),x,top-D(1));
        }
        if(valid){
            g.FillRectangle(fill,a,top,b-a,h);
            g.DrawRectangle(outline,a,top,b-a,h);
        }
        foreach(var part in new[]{Part.Start,Part.End}){
            var r=Grip(part);
            g.FillRectangle(range,r);
            foreach(int offset in new[]{6,9})
                g.DrawLine(Pens.White,r.Left+D(offset),r.Top+D(7),r.Left+D(offset),r.Bottom-D(7));
        }
        g.DrawLine(marker,cursor,top-D(5),cursor,top+h+D(5));
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.FillPolygon(play,new[]{new Point(cursor-D(6),top-D(12)),new Point(cursor+D(6),top-D(12)),new Point(cursor,top-D(4))});
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-2,-2));
    }
    void MovePart(Part part,double time)
    {
        double value=time>=Duration?Duration:Math.Round(Math.Clamp(time,0,Duration),3);
        // Preserve the exact right endpoint, including sub-millisecond durations.
        value=Math.Min(value,Duration);
        double gap=Math.Min(.001,Duration);
        if(part==Part.Start)value=Math.Min(value,Math.Max(0,End-gap));
        if(part==Part.End)value=Math.Max(value,Math.Min(Duration,Start+gap));
        Moved?.Invoke(part,value);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || Duration<=0 || e.Y<BarTop-D(15))return;
        Focus();
        var part=Hit(e.Location);
        initial=part switch{Part.Start=>Start,Part.End=>End,_=>Position};
        grabOffset=part==Part.Position?0:e.X-X(initial);
        drag=part;Capture=true;
        if(part==Part.Position)MovePart(part,TimeAt(e.X));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(drag is Part part)MovePart(part,TimeAt(e.X-grabOffset));
        else Cursor=e.Y<BarTop-D(15)?Cursors.Default:Hit(e.Location)==Part.Position?Cursors.Hand:Cursors.SizeWE;
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left || drag is not Part part)return;
        drag=null;Capture=false;
        int x=e.X-grabOffset;
        if(part!=Part.Position && x==X(initial))Moved?.Invoke(part,initial);
        else MovePart(part,TimeAt(x));
        Committed?.Invoke(part);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if(!Capture && drag is Part part){
            drag=null;
            Moved?.Invoke(part,initial);
        }
    }
    static bool SeekKey(Keys key)=>key is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown;
    protected override bool IsInputKey(Keys keyData)=>SeekKey(keyData&Keys.KeyCode) || (drag!=null && keyData==Keys.Escape) || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(e.KeyCode==Keys.Escape && drag!=null){Capture=false;e.Handled=true;return;}
        if(!SeekKey(e.KeyCode)||drag!=null)return;
        double value=e.KeyCode switch{
            Keys.Home=>0,Keys.End=>Duration,Keys.Left=>Position-.1,Keys.Right=>Position+.1,
            Keys.PageUp=>Position-5,_=>Position+5
        };
        keyboardSeek=true;
        MovePart(Part.Position,value);
        e.Handled=true;
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if(!keyboardSeek || !SeekKey(e.KeyCode))return;
        keyboardSeek=false;
        Committed?.Invoke(Part.Position);
    }
}
