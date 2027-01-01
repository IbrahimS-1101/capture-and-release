namespace GameplayRecorder;

// Fixed swatches, evaluated on the cropped picture. The optional Bayer
// pattern is anchored to pixels, independent of source time and frame rate.
internal static class PaletteShader
{
    public static string Build(int[] palette,PaletteOptions options)
    {
        if(palette.Length is not (4 or 16 or 256))throw new ArgumentException("Choose a supported palette.");
        static string Rgb(int rgb)=>FormattableString.Invariant($"vec3({(rgb>>16)&255}.0,{(rgb>>8)&255}.0,{rgb&255}.0) / 255.0");
        string colors=string.Join(", ",palette.Select(Rgb));
        if(Math.Abs(options.Brightness)>100 || Math.Abs(options.Contrast)>100 || options.Strength is <0 or >100)
            throw new ArgumentOutOfRangeException(nameof(options));
        string F(double value)=>value.ToString("0.000000",System.Globalization.CultureInfo.InvariantCulture);
        string pattern=options.Strength>0?$$"""
            const float offsets[16] = float[16](
                 0., 8., 2.,10., 12., 4.,14., 6.,
                 3.,11., 1., 9., 15., 7.,13., 5.);
            ivec2 pt = ivec2(floor(HOOKED_pos * HOOKED_size)) % 4;
            float shift = ((offsets[pt.y * 4 + pt.x] + 0.5) / 16.0 - 0.5) * {{F(options.Strength/100.0)}};

            """:"float shift = 0.0;";
        string adjust=options.Brightness==0 && options.Contrast==0?"":$$"""
                rgb = clamp((rgb - 0.5) * {{F(Math.Pow(2,options.Contrast/50.0))}} + {{F(.5+options.Brightness/200.0)}}, 0.0, 1.0);
                """;
        // Compare shadow-lifted brightness to evenly spaced tone ranks.
        // Both CGA palettes are ordered black, green/cyan, red/magenta, highlight.
        string metric=options.Preserve?"""
                    float rank = i==1 ? 0.666667 : (i==2 ? 0.333333 : float(i)/3.0);
                    float score = (tone-rank)*(tone-rank) + 0.018*dot(diff,diff);
            """:"float score = dot(diff, diff);";
        string tones=options.Preserve?"""
                float lum = dot(rgb,vec3(0.2126,0.7152,0.0722));
                float tone = clamp(mix(lum,sqrt(lum),0.65) + shift * 0.666667,0.0,1.0);
            """:"rgb = clamp(rgb + shift, 0.0, 1.0);";
        // Lift EGA shadows with a common gain to retain hue. Its smaller
        // color steps need less dithering than the four-color presets.
        if(palette.Length==16){
            metric="float score = dot(diff,diff);";
            tones=(options.Preserve ? """
                float peak = max(rgb.r,max(rgb.g,rgb.b));
                rgb *= mix(peak,sqrt(peak),0.18) / max(peak,0.00001);
                """ : "") + " rgb = clamp(rgb + shift * 0.5,0.0,1.0);";
        }
        if(palette.Length==256){
            // Project onto the nearest cube point and nearest gray separately.
            // Comparing these two candidates avoids scanning 256 colors per pixel.
            string lift=options.Preserve?"rgb *= 1.0 + 0.20 * (1.0 - max(rgb.r,max(rgb.g,rgb.b)));":"";
            return $$"""
                //!HOOK MAIN
                //!BIND HOOKED
                //!DESC Capture and Release - VGA-inspired 256
                vec4 hook() {
                    vec4 px = HOOKED_tex(HOOKED_pos);
                    vec3 rgb = px.rgb;
                    {{adjust}}
                    {{pattern}}
                    {{lift}}
                    rgb = clamp(rgb + shift * 0.2,0.0,1.0);
                    vec3 cube = floor(rgb * 5.0 + 0.5) / 5.0;
                    float mean = dot(rgb,vec3(85.0));
                    float indexGray = clamp(floor((mean - 8.0)/6.0 + 0.5),0.0,39.0);
                    vec3 gray = vec3((8.0 + 6.0 * indexGray)/255.0);
                    vec3 a = rgb - cube, b = rgb - gray;
                    return vec4(dot(a,a)<=dot(b,b) ? cube : gray,px.a);
                }
                """;
        }
        return $$"""
            //!HOOK MAIN
            //!BIND HOOKED
            //!DESC Capture and Release - {{palette.Length}} color palette
            vec4 hook() {
                vec4 px = HOOKED_tex(HOOKED_pos);
                vec3 rgb = px.rgb;
                {{adjust}}
                {{pattern}}
                {{tones}}
                const vec3 swatches[{{palette.Length}}] = vec3[{{palette.Length}}]({{colors}});
                vec3 closest = swatches[0];
                float best = 4.0;
                for (int i = 0; i < {{palette.Length}}; ++i) {
                    vec3 diff = rgb - swatches[i];
                    {{metric}}
                    if (score < best) {
                        best = score;
                        closest = swatches[i];
                    }
                }
                return vec4(closest, px.a);
            }
            """;
    }
}

public sealed partial class CrtForm
{
    readonly FlowLayoutPanel palettePanel=new(){Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false,BackColor=Color.White,Padding=new Padding(10)};
    readonly CheckBox preserve=new(){Text="Preserve details",AutoSize=true,Margin=new Padding(4,5,4,4)};
    readonly TrackBar brightness=new(),contrast=new(),dither=new();
    void PaletteChanged(){
        if(UsingPalette){Changed();RefreshExportSummary();}
    }
    void AddSlider(string name,TrackBar slider,int minimum,string tip,FlowLayoutPanel? analogPanel=null)
    {
        var row=new TableLayoutPanel{Width=328,Height=48,RowCount=2,ColumnCount=2,Margin=Padding.Empty};
        row.ColumnStyles.Add(new(SizeType.Percent,100));row.ColumnStyles.Add(new(SizeType.Absolute,75));
        row.RowStyles.Add(new(SizeType.Absolute,21));row.RowStyles.Add(new(SizeType.Percent,100));
        var value=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight};
        row.Controls.Add(new Label{Text=name,AutoSize=true},0,0);row.Controls.Add(value,1,0);
        slider.AccessibleName=name;slider.Minimum=minimum;slider.Maximum=100;slider.TickStyle=TickStyle.None;
        slider.AutoSize=false;slider.Dock=DockStyle.Fill;slider.Margin=Padding.Empty;
        row.Controls.Add(slider,0,1);row.SetColumnSpan(slider,2);
        void Readout()=>value.Text=slider.Value+(minimum==0?"%":"");
        Readout();slider.ValueChanged+=(_,_)=>{Readout();if(analogPanel==null)PaletteChanged();else if(IsAnalog){Changed();RefreshExportSummary();}};
        help.SetToolTip(slider,tip);(analogPanel??palettePanel).Controls.Add(row);
    }
    readonly Label[] swatches=new Label[16];
    readonly Label paletteTitle=new(){AutoSize=true,Margin=new Padding(4,4,4,8)};
    void ResetPalette(){
        var defaults=new PaletteOptions();
        preserve.Checked=defaults.Preserve;
        brightness.Value=defaults.Brightness;
        contrast.Value=defaults.Contrast;
        dither.Value=defaults.Strength;
    }
    bool UsingPalette=>VideoEffects.Items[Math.Max(0,filterChoice.SelectedIndex)].Palette!=null;

    Control PaletteControls()
    {
        void Note(string text)=>palettePanel.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(327,0),Text=text,ForeColor=Color.FromArgb(76,86,99),Margin=new Padding(4,4,4,10)});
        paletteTitle.Font=new Font(Font,FontStyle.Bold);palettePanel.Controls.Add(paletteTitle);
        var row=new FlowLayoutPanel{Width=334,Height=56,WrapContents=true,Margin=Padding.Empty};
        for(int i=0;i<swatches.Length;i++){
            swatches[i]=new Label{Width=77,Height=44,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(4,4,2,4)};
            row.Controls.Add(swatches[i]);
        }
        palettePanel.Controls.Add(row);
        palettePanel.Controls.Add(preserve);
        preserve.CheckedChanged+=(_,_)=>PaletteChanged();
        Note("Lift shadows and use brightness to keep shapes visible in dark scenes.");
        AddSlider("Brightness",brightness,-100,"Lighten or darken the picture before mapping colors.");
        AddSlider("Contrast",contrast,-100,"Separate light and dark areas. Zero keeps the original contrast.");
        AddSlider("Dithering strength",dither,0,"0% disables the pattern. Higher values mix more dots into gradients.");
        var reset=new Button{Text="Reset palette",AutoSize=true};StyleButton(reset,false);
        reset.Click+=(_,_)=>ResetPalette();
        ResetPalette();
        palettePanel.Controls.Add(reset);
        Note("Choose Result to preview. Requires Vulkan.");
        return palettePanel;
    }
    void RefreshPalette()
    {
        var colors=VideoEffects.Items[filterChoice.SelectedIndex].Palette!;
        bool vga=colors.Length==256;
        if(vga)colors=new[]{0,180,30,5,210,185,35,215,216,222,227,233,238,244,249,255}.Select(i=>colors[i]).ToArray();
        bool ega=colors.Length==16;
        paletteTitle.Text=vga?"VGA · 256 colors (sample)":ega?"EGA · 16 colors":"CGA-inspired palette";
        for(int i=0;i<swatches.Length;i++){
            swatches[i].Visible=i<colors.Length;
            if(i>=colors.Length)continue;
            swatches[i].Size=ega?new Size(35,19):new Size(77,44);
            var c=colors[i];
            swatches[i].BackColor=Color.FromArgb((c>>16)&255,(c>>8)&255,c&255);
            swatches[i].AccessibleName=$"Color #{c:X6}";
            help.SetToolTip(swatches[i],$"#{c:X6}");
        }
    }
}
