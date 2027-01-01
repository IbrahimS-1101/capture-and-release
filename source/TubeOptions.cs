using System.Text.Json;
using System.Globalization;
namespace GameplayRecorder;

public sealed record TubeOptions(int Style=1,int PitchQuarters=0,int Mask=32,int Lines=0,int Beam=80,
    int Spread=78,int Blend=52,int Glow=22,int Brightness=108,bool Curved=false,int Bend=28)
{
    internal static readonly string[] Names={"Aperture grille","Slot mask","Shadow mask"};
    public int Count(int h)=>Lines>0?Lines:Math.Clamp((int)Math.Floor(h/(h<=480?2d:3d)+.5),8,480);
    public string Summary=>$"{Names[Style]} · {(Lines==0?"Auto":Lines.ToString())} lines · {(Curved?"Curved":"Flat")}";
    public void Validate(){
        if(Style is <0 or >2 || (PitchQuarters!=0 && PitchQuarters is <12 or >96) || Lines!=0 && (Lines is <8 or >1080)
            || Brightness is <65 or >175 || new[]{Mask,Beam,Spread,Blend,Glow,Bend}.Any(x=>x<0||x>100))
            throw new ArgumentException("Invalid CRT Studio settings.");
    }
    // Zero follows output height. Older presets store an explicit quarter-pixel pitch.
    internal static int AutoPitch(int h){
        double px=h<=480?4.5:h<=600?4.5+(h-480)/240d:h<=720?5+(h-600)/120d:
            h<=1080?6+(h-720)/360d:Math.Min(24,7+(h-1080)/216d);
        return (int)Math.Floor(px*4+.5);
    }
    internal string Hook(int height){
        Validate();
        string F(double v)=>v.ToString("0.0#####",CultureInfo.InvariantCulture);
        return $"""
            //!HOOK MAIN
            //!BIND HOOKED
            //!DESC CRT Studio
            const int style={Style};
            const float manualRows={F(Lines)}, pitch={F((PitchQuarters==0?AutoPitch(height):PitchQuarters)*.25)}, mask={F(Mask*.01)};
            const float beam={F(Beam*.01)}, spread={F(Spread*.01)}, soft={F(Blend*.01)};
            const float halo={F(Glow*.01)}, bend={F(Curved?Bend*.0008:0)}, drive={F(Brightness*.01)};
            """+"\n"+File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"shaders","tube.glsl"));
    }
    internal string Json()=>JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true});
    internal static TubeOptions Parse(string json){
        using var doc=JsonDocument.Parse(json);
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("PitchQuarters",out _))
            throw new ArgumentException("Choose a CRT Studio preset. For older settings select CRT · Classic.");
        var result=JsonSerializer.Deserialize<TubeOptions>(json,new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow})!;
        result.Validate();return result;
    }
}

internal sealed class FrameFolder(string preferences)
{
    public string Initial(string source){
        try{
            var folder=File.ReadAllText(preferences);
            if(Path.IsPathFullyQualified(folder)&&Directory.Exists(folder))return folder;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
        return Path.GetDirectoryName(source)!;
    }
    public void Remember(string saved){
        // Saving the image has already succeeded. A blocked settings folder is nonfatal.
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(preferences)!);
            File.WriteAllText(preferences,Path.GetDirectoryName(Path.GetFullPath(saved))!);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
    }
}
