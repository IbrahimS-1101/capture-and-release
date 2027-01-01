namespace GameplayRecorder;

public sealed partial class CrtForm
{
    readonly TabControl toolTabs=new(){Dock=DockStyle.Fill};
    readonly TabPage trimPage=new("Trim"),filtersPage=new("Filters & effects");
    readonly ComboBox filterChoice=new(){DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    readonly Label noEffect=new(){Dock=DockStyle.Fill,Text="Original picture\n\nChoose a filter above to change the look.",TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.DimGray};
    readonly FlowLayoutPanel trimPanel=new(){Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
    readonly Button useFullVideo=new(){Text="Use full video",AutoSize=true};
    readonly NumericUpDown trimStart=new(){DecimalPlaces=3,Maximum=86400,Width=160,Increment=.1m},trimEnd=new(){DecimalPlaces=3,Maximum=86400,Width=160,Increment=.1m};
    readonly ClipTimeline timeline=new();
    readonly TableLayoutPanel previewStack=new(){Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=1,RowCount=2};
    readonly Label rangeSummary=new(){AutoSize=true,MaximumSize=new Size(340,0)};
    readonly FlowLayoutPanel rangeControls=new(){Width=350,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
    VideoFilterKind SelectedEffect=>VideoEffects.Items[Math.Max(0,filterChoice.SelectedIndex)].Kind;
    VideoFilterKind renderedFilter=VideoFilterKind.Original;
    bool resettingRange,seekToEnd;
    bool HasTrim=>source?.Still==false&&((double)trimStart.Value!=0||Math.Abs((double)trimEnd.Value-source.Duration)>.000001);

    void InitializeVideoTools()
    {
        toolTabs.TabPages.AddRange(new[]{trimPage,filtersPage});trimPage.Padding=new Padding(8);filtersPage.Padding=new Padding(2);
        var filterLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};filterLayout.RowStyles.Add(new(SizeType.Absolute,78));filterLayout.RowStyles.Add(new(SizeType.AutoSize));filterLayout.RowStyles.Add(new(SizeType.Percent,100));
        filterLayout.ColumnStyles.Add(new(SizeType.Percent,100));
        var choicePanel=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Margin=new Padding(0)};
        choicePanel.ColumnStyles.Add(new(SizeType.Percent,100));
        choicePanel.RowStyles.Add(new(SizeType.Absolute,22));choicePanel.RowStyles.Add(new(SizeType.Absolute,30));choicePanel.RowStyles.Add(new(SizeType.Absolute,24));
        choicePanel.Controls.Add(new Label{Text="Choose a filter",AutoSize=true},0,0);
        filterChoice.Items.AddRange(VideoEffects.Items.Select(item=>item.Label).ToArray());filterChoice.SelectedIndex=0;choicePanel.Controls.Add(filterChoice,0,1);
        var hint=new Label{Text="Your selected look carries over to the next source.",Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Color.DimGray};
        choicePanel.Controls.Add(hint,0,2);
        var content=new Panel{Dock=DockStyle.Fill};content.Controls.Add(controls);content.Controls.Add(noEffect);controls.Visible=false;noEffect.BringToFront();
        content.Controls.Add(PaletteControls());InitializeAnalog(content);InitializeTube(content);
        filterLayout.Controls.Add(choicePanel,0,0);filterLayout.Controls.Add(PixelControls(),0,1);filterLayout.Controls.Add(content,0,2);filtersPage.Controls.Add(filterLayout);
        filterChoice.SelectedIndexChanged+=(_,_)=>{
            hint.Text=SelectedEffect switch{
                VideoFilterKind.Tube=>"Use 100% view for detail. Requires Vulkan.",
                VideoFilterKind.Crt=>"Original CRT shader. Load older CRT presets here.",
                VideoFilterKind.Vhs=>"Play a sample to see wobble and tracking in motion.",
                VideoFilterKind.FilmGrain=>"Play a sample to see the grain change over time.",
                _ when UsingPalette=>"Try Preserve details if shadows turn black.",
                _=>"Your selected look carries over to the next source."
            };
            tubePanel.Visible=UsingTube;
            controls.Visible=SelectedEffect==VideoFilterKind.Crt;
            noEffect.Visible=SelectedEffect==VideoFilterKind.Original;
            palettePanel.Visible=UsingPalette;
            filmPanel.Visible=SelectedEffect==VideoFilterKind.FilmGrain;
            tapePanel.Visible=SelectedEffect==VideoFilterKind.Vhs;
            if(UsingPalette)RefreshPalette();
            RefreshPixels();
            Changed();RefreshExportSummary();
        };
        trimPage.Controls.Add(trimPanel);
        void Explain(string text)=>trimPanel.Controls.Add(new Label{Text=text,MaximumSize=new Size(340,0),AutoSize=true,Margin=new Padding(3,5,3,5),ForeColor=Color.FromArgb(76,86,99)});
        Explain("Drag the green handles below the picture to trim. Click the timeline to preview any moment.");
        Control TimeRow(string label,NumericUpDown number){var row=new FlowLayoutPanel{AutoSize=true,MinimumSize=new Size(340,36),Margin=Padding.Empty,WrapContents=false};row.Controls.Add(new Label{Text=label,AutoSize=true,MinimumSize=new Size(154,0),Anchor=AnchorStyles.Left});row.Controls.Add(number);return row;}
        rangeControls.Controls.Add(TimeRow("Start (seconds)",trimStart));rangeControls.Controls.Add(TimeRow("End (seconds)",trimEnd));
        Button markStart=new(){Text="Set start here",AutoSize=true},markEnd=new(){Text="Set end here",AutoSize=true};
        Button jumpStart=new(){Text="Preview start",AutoSize=true},jumpEnd=new(){Text="Last kept frame",AutoSize=true};
        foreach(var button in new[]{markStart,markEnd,jumpStart,jumpEnd,useFullVideo}){
            StyleButton(button,false);
            button.AutoSize=true;button.MinimumSize=new Size(154,38);button.Padding=new Padding(4,3,4,3);
        }
        var marks=new FlowLayoutPanel{AutoSize=true,Margin=Padding.Empty,WrapContents=false};marks.Controls.AddRange(new Control[]{markStart,markEnd});rangeControls.Controls.Add(marks);
        var jumps=new FlowLayoutPanel{AutoSize=true,Margin=Padding.Empty,WrapContents=false};jumps.Controls.AddRange(new Control[]{jumpStart,jumpEnd});rangeControls.Controls.Add(jumps);
        var resetRow=new FlowLayoutPanel{AutoSize=true,Margin=Padding.Empty,WrapContents=false};
        rangeSummary.AutoSize=true;rangeSummary.MinimumSize=new Size(166,42);
        rangeSummary.TextAlign=ContentAlignment.MiddleLeft;
        resetRow.Controls.AddRange(new Control[]{useFullVideo,rangeSummary});
        rangeControls.Controls.Add(resetRow);useFullVideo.Click+=(_,_)=>ResetRange(resetPosition:false);
        help.SetToolTip(useFullVideo,"Resets start/end to the full video without changing the preview position or filter.");
        trimPanel.Controls.Add(rangeControls);
        Explain("The start is included. The end is the first moment left out. Audio follows the same cut.");
        help.SetToolTip(markStart,"Use the current preview time as the start of your clip.");
        markStart.Click+=(_,_)=>trimStart.Value=Math.Min(seconds.Value,trimStart.Maximum);markEnd.Click+=(_,_)=>trimEnd.Value=Math.Min(seconds.Value,trimEnd.Maximum);
        jumpStart.Click+=async(_,_)=>{seconds.Value=Math.Min(trimStart.Value,seconds.Maximum);await UpdateAsync();};jumpEnd.Click+=async(_,_)=>await PreviewLastFrameAsync();
        trimStart.ValueChanged+=(_,_)=>RangeChanged();trimEnd.ValueChanged+=(_,_)=>RangeChanged();
        seconds.ValueChanged+=(_,_)=>SyncTimeline();
        timeline.Moved+=(part,time)=>{
            if(job!=null || source?.Still!=false)return;
            decimal value=(decimal)time;
            if(part==ClipTimeline.Part.Start)trimStart.Value=Math.Clamp(value,0,trimStart.Maximum);
            else if(part==ClipTimeline.Part.End)trimEnd.Value=Math.Clamp(value,0,trimEnd.Maximum);
            else{
                seekToEnd=time>=source.Duration;
                seconds.Value=Math.Clamp(value,0,seconds.Maximum);
            }
        };
        timeline.Committed+=async part=>{
            if(job!=null || source?.Still!=false)return;
            if(part==ClipTimeline.Part.End){await PreviewLastFrameAsync();return;}
            if(part==ClipTimeline.Part.Start)seconds.Value=Math.Min(trimStart.Value,seconds.Maximum);
            else if(seekToEnd || source.Duration-(double)seconds.Value<.15){
                await PreviewLastFrameAsync(whole:true,requested:seekToEnd?null:(double)seconds.Value);
                return;
            }
            await UpdateAsync();
        };
        help.SetToolTip(timeline,"Drag green handles to trim. Click or drag the blue marker to seek. Arrow keys move 0.1 s, Page Up and Page Down move 5 s.");
        help.SetToolTip(trimEnd,"End is the first time excluded from the clip. It must be after Start.");
        help.SetToolTip(markEnd,"Sets the exclusive end time from the current preview position.");
        RangeChanged();
    }
    TrimSelection Selection()
    {
        if(source==null||source.Still||source.Duration<=0)throw new ArgumentException("Open a completed video to select a range.");
        var value=new TrimSelection((double)trimStart.Value,(double)trimEnd.Value);value.Validate(source.Duration);return value;
    }
    bool ValidSelection(){try{Selection();return true;}catch{return false;}}
    void SyncTimeline()
    {
        if(resettingRange)return;
        timeline.Sync(source?.Still==false?source.Duration:0,(double)trimStart.Value,(double)trimEnd.Value,(double)seconds.Value);
    }
    void ResetRange(bool resetPosition=true)
    {
        resettingRange=true;trimStart.Value=0;
        decimal duration=(decimal)Math.Max(0,source?.Duration??0);trimStart.Maximum=duration;trimEnd.Maximum=duration;trimEnd.Value=duration;if(resetPosition){seconds.Value=0;seekToEnd=false;}
        bool show=source?.Still==false && duration>0;
        previewStack.RowStyles[2].Height=show?LogicalToDeviceUnits(94):0;
        timeline.Visible=show;
        resettingRange=false;RangeChanged();
    }
    void RangeChanged()
    {
        if(resettingRange)return;
        SyncTimeline();
        try{var r=Selection();rangeSummary.ForeColor=Color.FromArgb(42,92,78);rangeSummary.Text=$"Source length\n{TrimSelection.Time(source!.Duration)}";if(job==null){status.ForeColor=dirty?Color.FromArgb(76,86,99):Color.FromArgb(42,92,78);status.Text=dirty?PendingPreview:"Export keeps: "+r.Summary;help.SetToolTip(status,"");}}
        catch(Exception e){rangeSummary.ForeColor=Color.Firebrick;rangeSummary.Text=source?.Still==false?"End must follow start.":"Videos only";if(job==null&&source?.Still==false)Error(e.Message);}
        export.Text=HasTrim?"Export selection…":"Export video…";
        RefreshEditSummary();
        if(job==null)SetBusy(false);
    }
    async Task PreviewLastFrameAsync(bool whole=false,double? requested=null)
    {
        if(source==null||source.Still||job!=null)return;
        job=new();SetBusy(true);status.Text="Finding the last kept frame…";double? time=null;
        try{var range=whole?new TrimSelection(0,source.Duration):Selection();time=await CrtRenderer.LastFrameTimeAsync(source,range,job.Token);}
        catch(OperationCanceledException){status.Text="Frame lookup cancelled.";}catch(Exception e){Error(e.Message);}
        finally{job.Dispose();job=null;SetBusy(false);}
        if(closeAfter){Close();return;}if(time!=null){seconds.Value=Math.Clamp((decimal)Math.Min(requested??time.Value,time.Value),0,seconds.Maximum);await UpdateAsync();}
    }
}
