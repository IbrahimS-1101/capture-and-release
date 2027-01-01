namespace GameplayRecorder;

public sealed partial class CrtForm
{
    readonly Button resultView=new(){Text="Result",AutoSize=false};
    readonly TableLayoutPanel exportStrip=new(){Dock=DockStyle.Fill,Margin=new Padding(3,6,3,4),BackColor=Color.FromArgb(230,241,237),ColumnCount=5,RowCount=2};
    readonly Label[] summaryValues=new Label[5];
    readonly string[] summaryTitles={"Video · MP4","Duration","Filter","Encoder · Quality","Audio"};
    bool wasCrop;

    void InitializePreviewViews()
    {
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(3,2,3,2)};
        row.ColumnStyles.Add(new(SizeType.Absolute,105));
        row.ColumnStyles.Add(new(SizeType.Absolute,92));
        row.ColumnStyles.Add(new(SizeType.Percent,100));
        row.ColumnStyles.Add(new(SizeType.AutoSize));
        original.Appearance=Appearance.Button;
        original.AutoCheck=false;
        original.FlatStyle=FlatStyle.Flat;
        original.AutoSize=false;original.TextAlign=ContentAlignment.MiddleCenter;
        original.UseVisualStyleBackColor=false;
        original.Text="Source";
        StyleButton(resultView,false);
        foreach(var button in new Control[]{original,resultView}){
            button.Margin=new Padding(0,0,0,4);
            button.Dock=DockStyle.Fill;
        }
        actual.Anchor=AnchorStyles.Right;actual.Margin=new Padding(4,0,1,4);
        dimensions.AutoSize=false;dimensions.Dock=DockStyle.Fill;dimensions.AutoEllipsis=true;
        dimensions.Margin=new Padding(10,0,0,4);dimensions.TextAlign=ContentAlignment.MiddleLeft;
        row.Controls.Add(original,0,0);row.Controls.Add(resultView,1,0);
        row.Controls.Add(dimensions,2,0);row.Controls.Add(actual,3,0);
        previewStack.Controls.Add(row,0,0);
        original.Click+=(_,_)=>{original.Checked=true;Display();};
        resultView.Click+=async(_,_)=>await ShowResultAsync();
        help.SetToolTip(original,"Inspect the source frame. In Crop, drag the selection here.");
        help.SetToolTip(resultView,"Apply pending changes and show the finished picture without the crop outline.");
        RefreshViewHeading();
    }

    async Task<bool> ShowResultAsync()
    {
        if(job!=null||source==null)return false;
        if(dirty && !await UpdateAsync())return false;
        if(closeAfter || processed==null)return false;
        StopCropSelection();
        original.Checked=false;
        Display();
        return true;
    }
    void RefreshViewHeading()
    {
        bool showSource=original.Checked;
        bool pending=dirty && source!=null;
        Color green=Color.FromArgb(34,107,87);
        Color gray=Color.FromArgb(207,217,224);
        original.Text=toolTabs.SelectedTab==cropPage?"Crop area":"Source";
        original.BackColor=original.FlatAppearance.CheckedBackColor=showSource?green:Color.White;
        original.ForeColor=showSource?Color.White:Color.FromArgb(40,54,65);
        original.FlatAppearance.BorderColor=showSource?green:gray;
        resultView.BackColor=showSource?Color.White:green;
        resultView.ForeColor=showSource?Color.FromArgb(40,54,65):Color.White;
        resultView.FlatAppearance.BorderColor=showSource?gray:green;
        var shown=showSource?raw:processed;
        dimensions.Text=source==null?"":shown==null?"Preparing preview…":$"{shown.Width} × {shown.Height}"+
            (pending?"  ·  Update pending":showSource?"":$"  ·  {PictureLook(renderedFilter)}");
        dimensions.ForeColor=pending?Color.FromArgb(145,81,12):Color.FromArgb(76,92,103);
        help.SetToolTip(dimensions,dimensions.Text);
    }

    void InitializeEditorFooter(TableLayoutPanel root)
    {
        exportStrip.RowStyles.Add(new(SizeType.Percent,48));
        exportStrip.RowStyles.Add(new(SizeType.Percent,52));
        float[] widths={18,16,15,21,30};
        for(int i=0;i<widths.Length;i++){
            exportStrip.ColumnStyles.Add(new(SizeType.Percent,widths[i]));
            var title=new Label{Text=summaryTitles[i],AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.FromArgb(62,93,85),Font=new Font(Font.FontFamily,9)};
            var content=new Label{AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold),ForeColor=Color.FromArgb(28,72,61),UseMnemonic=false,AccessibleName=summaryTitles[i]};
            summaryValues[i]=content;
            title.Margin=new Padding(12,4,2,0);
            content.Margin=new Padding(12,0,2,4);
            exportStrip.Controls.Add(title,i,0);
            exportStrip.Controls.Add(content,i,1);
        }
        exportStrip.Visible=false;
        root.Controls.Add(exportStrip,0,2);
        var actions=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),ColumnCount=7,RowCount=1};
        for(int i=0;i<7;i++)actions.ColumnStyles.Add(i==4?new(SizeType.Percent,100):new(SizeType.AutoSize));
        var timeLabel=new Label{Text="Preview (s)",AutoSize=true,Anchor=AnchorStyles.Left};
        seconds.Anchor=AnchorStyles.Left;
        seconds.Margin=new Padding(3,3,10,3);
        help.SetToolTip(seconds,"Enter a preview time in seconds, then choose Update preview. This does not change the trim.");
        actions.Controls.Add(timeLabel,0,0);actions.Controls.Add(seconds,1,0);
        actions.Controls.Add(update,2,0);actions.Controls.Add(samplePreview,3,0);
        actions.Controls.Add(save,5,0);actions.Controls.Add(export,6,0);
        InitializePlayback();
        foreach(var b in new[]{update,samplePreview,save,export})b.Anchor=AnchorStyles.Left;
        root.Controls.Add(actions,0,3);
        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        footer.ColumnStyles.Add(new(SizeType.Percent,100));footer.ColumnStyles.Add(new(SizeType.AutoSize));footer.ColumnStyles.Add(new(SizeType.AutoSize));
        status.TextAlign=ContentAlignment.MiddleLeft;
        exportProgress.Dock=DockStyle.None;exportProgress.Anchor=AnchorStyles.Right;exportProgress.Size=new Size(180,12);
        cancel.Anchor=AnchorStyles.Right;cancel.Visible=false;
        footer.Controls.Add(status,0,0);footer.Controls.Add(exportProgress,1,0);footer.Controls.Add(cancel,2,0);
        root.Controls.Add(footer,0,4);
    }

    void ShowExportStrip(bool visible)
    {
        var row=((TableLayoutPanel)exportStrip.Parent!).RowStyles[2];
        int height=visible?LogicalToDeviceUnits(66):0;
        if(row.Height!=height)row.Height=height;
        exportStrip.Visible=visible;
    }

    void RefreshExportSummary()
    {
        RefreshPixels();RefreshTube();
        bool video=source?.Still==false;
        ShowExportStrip(video);
        if(!video || source==null)return;
        void Set(int index,string value,string? detail=null,bool error=false){
            var label=summaryValues[index];
            label.Text=value;label.ForeColor=error?Color.Firebrick:Color.FromArgb(28,72,61);
            help.SetToolTip(label,detail??value);
        }
        var edit=ReadEditOptions();
        var audio=edit.Audio!;
        string quality=edit.Quality switch{ExportQuality.High=>"High",ExportQuality.Balanced=>"Balanced",_=>"Smaller"};
        string encoder=exportEncoder.SelectedIndex==1?"NVIDIA":"CPU";
        var effect=PictureLook(SelectedEffect);
        var detail=edit.Tube?.Summary??edit.Palette?.Summary??edit.Analog?.Summary(SelectedEffect==VideoFilterKind.FilmGrain);
        if(edit.Tube is {} tube)
            detail+=$"\nRGB repeat {pitchBar.Value*.25:0.##} px · Mask {tube.Mask}% · {tubeLines.Value} lines";
        Set(2,effect,detail!=null?effect+"\n"+detail:effect);Set(3,$"{encoder} · {quality}");
        string size="—",range="—",sound="—";
        string? error=null;
        try{
            var output=edit.Dimensions(source.Width,source.Height,true);
            size=$"{output.Width} × {output.Height}";
            Set(0,size,"H.264 video in an MP4 file");
        }catch(Exception ex){Set(0,"Check crop",ex.Message,true);error=ex.Message;}
        try{
            var selected=Selection();
            range=selected.Summary;
            Set(1,TrimSelection.Time(selected.Duration),range);
        }catch(Exception ex){Set(1,"Check trim",ex.Message,true);error??=ex.Message;}
        try{
            var names=AudioDescription(audio,source.AudioCodecs.Length);
            sound=names.Detail;
            if(ValidSelection())audio.Validate(Selection().Duration,source.AudioCodecs.Length);
            Set(4,names.Short,sound);
        }catch(Exception ex){Set(4,"Check audio",ex.Message,true);error??=ex.Message;}
        outputSummary.ForeColor=error==null?Color.FromArgb(38,78,68):Color.Firebrick;
        outputSummary.Text=error??$"H.264 MP4  ·  {size}  ·  {effect}{(detail!=null?"\n"+detail:"")}\n{range}\n{sound}";
        help.SetToolTip(outputSummary,outputSummary.Text);
    }

    static (string Short,string Detail) AudioDescription(AudioEdit audio,int tracks)
    {
        bool keep=tracks>0 && !audio.MuteOriginal && audio.OriginalVolume>0;
        string original=keep?$"Original{(tracks>1?" × "+tracks:"")} · {audio.OriginalVolume*100:0}%":"No audio";
        if(audio.Added==null)return(original,original);
        string name=Path.GetFileName(audio.Added.Path);
        string added=$"{name} · {audio.AddedVolume*100:0}%";
        string track=keep?$"Track {audio.OriginalTrack+1} at {audio.OriginalVolume*100:0}%":"Added audio only";
        string detail=$"{track}\n{added}";
        if(audio.Delay+audio.FadeIn+audio.FadeOut>0)
            detail+=$"\nDelay {audio.Delay:0.##} s · Fades {audio.FadeIn:0.##} / {audio.FadeOut:0.##} s";
        if(audio.AddedVolume==0)return(keep?$"Track {audio.OriginalTrack+1} · Added muted":"Silent track",detail);
        return((keep?"Mix · ":"Added · ")+name,detail);
    }
}
