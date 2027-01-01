namespace GameplayRecorder;

// One effect choice drives the editor, still frames, samples and final exports.
// A render owns its shader text. Later UI changes cannot alter an active job.
internal static class VideoEffects
{
    internal sealed record Choice(VideoFilterKind Kind,string Label,string Name,string Suffix, int[]? Palette=null);
    internal static readonly Choice[] Items={
        new(VideoFilterKind.Original,"Original colors","Original",""),
        new(VideoFilterKind.Crt,"CRT · Classic","CRT","-CRT"),
        new(VideoFilterKind.CgaCyan,"CGA · Cyan and magenta","CGA · Cyan","-CGA-Cyan",new[]{0x000000,0x55FFFF,0xFF55FF,0xFFFFFF}),
        new(VideoFilterKind.CgaGreen,"CGA · Green and red","CGA · Green","-CGA-Green",new[]{0x000000,0x55FF55,0xFF5555,0xFFFF55}),
        new(VideoFilterKind.Ega16,"EGA · 16 colors","EGA · 16","-EGA-16",new[]{
            0x000000,0x0000AA,0x00AA00,0x00AAAA,0xAA0000,0xAA00AA,0xAA5500,0xAAAAAA,
            0x555555,0x5555FF,0x55FF55,0x55FFFF,0xFF5555,0xFF55FF,0xFFFF55,0xFFFFFF}),
        new(VideoFilterKind.Vga256,"VGA-inspired · 256 colors","VGA · 256","-VGA-256",VgaPalette()),
        new(VideoFilterKind.FilmGrain,"Film grain","Film grain","-Grain"),
        new(VideoFilterKind.Vhs,"VHS tape","VHS","-VHS"),
        new(VideoFilterKind.Tube,"CRT · Studio","CRT Studio","-CRT-Studio")
    };
    // 216 RGB cube entries and 40 additional neutral tones.
    static int[] VgaPalette(){
        var colors=new List<int>(256);
        for(int r=0;r<=255;r+=51)
            for(int g=0;g<=255;g+=51)
                for(int b=0;b<=255;b+=51)
                    colors.Add((r<<16)|(g<<8)|b);
        for(int i=0;i<40;i++)colors.Add((8+6*i)*0x010101);
        return colors.ToArray();
    }
    static Choice Find(VideoFilterKind kind)=>Items.FirstOrDefault(x=>x.Kind==kind)
        ??throw new ArgumentException("Choose a supported filter.");
    internal static string Name(VideoFilterKind kind)=>Find(kind).Name;
    internal static string Suffix(VideoFilterKind kind)=>Find(kind).Suffix;
    internal static EffectRender Prepare(VideoFilterKind kind,CrtSettings settings,PaletteOptions? palette,AnalogOptions? analog=null,TubeOptions? tube=null,int height=0)=>new(kind switch{
        VideoFilterKind.Original=>null,
        VideoFilterKind.Tube=>(tube??new TubeOptions()).Hook(height),
        VideoFilterKind.Crt=>settings.Clone().Hook(),
        VideoFilterKind.FilmGrain or VideoFilterKind.Vhs=>AnalogShader.Build(kind==VideoFilterKind.FilmGrain,analog??new()),
        _=>PaletteShader.Build(Find(kind).Palette??throw new ArgumentException("Missing palette."),palette??new())
    },Find(kind).Palette!=null,kind is VideoFilterKind.FilmGrain or VideoFilterKind.Vhs,
        kind==VideoFilterKind.Tube || kind==VideoFilterKind.Crt && settings.SmoothRaster);
}
internal sealed record EffectRender(string? Hook,bool Palette,bool Timed=false,bool SmoothCrt=false)
{
    internal const string Original="format=gbrp,setparams=range=full:color_primaries=bt709:color_trc=iec61966-2-1:colorspace=gbr";
    internal string Chain=>Hook==null?Original:Timed?Original+","+AnalogShader.Chain:CrtRenderer.ShaderFilter;
    internal Task WriteAsync(string folder,CancellationToken token)=>Hook==null?Task.CompletedTask:
        File.WriteAllTextAsync(Path.Combine(folder,"effect.hook"),Hook,token);
    internal void AddDevice(List<string> args)
    {
        if(Hook!=null)args.AddRange(new[]{"-init_hw_device","vulkan=vk:0","-filter_hw_device","vk"});
    }
}
