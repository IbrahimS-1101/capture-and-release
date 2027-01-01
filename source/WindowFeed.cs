using System.Diagnostics;

namespace GameplayRecorder;

// Private, inherited pipes. Only the helper receives the HWND. No screen fallback.
internal sealed class WindowFeed : IDisposable
{
    readonly Process helper=new();
    CaptureJob? job;
    Task<string>? diagnostics;
    string dimensions="";
    public volatile string? Failure;

    internal static async Task<WindowFeed?> OpenAsync(CaptureOptions o)
    {
        if(!o.ModernWindow)return null;
        if(!o.WindowMode || !Native.SameProcess(o.Game))
            throw new InvalidOperationException("Refresh applications and select a window again.");
        var exe=Path.Combine(Recorder.Tools,"WindowCapture.exe");
        if(!File.Exists(exe))throw new IOException("WindowCapture.exe is missing. Try classic Window capture.");
        var feed=new WindowFeed();
        try {
            feed.helper.StartInfo=Recorder.Command(exe,new[]{o.Game.Handle.ToString(),o.Game.Pid.ToString(),o.Fps.ToString(),o.Cursor?"1":"0"});
            feed.helper.Start();
            feed.job=new CaptureJob(feed.helper);
            var header=await feed.helper.StandardError.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
            if(header==null || !header.StartsWith("READY ",StringComparison.Ordinal))
                throw new IOException(header??"Windows capture did not start. Try classic Window capture.");
            feed.dimensions=header[6..];
            feed.diagnostics=feed.helper.StandardError.ReadToEndAsync();
            return feed;
        } catch {feed.Dispose();throw;}
    }

    internal string[] Input(int fps) =>
        new[]{"-nostdin","-f","rawvideo","-pixel_format","bgra","-video_size",dimensions,
              "-framerate",fps.ToString(),"-probesize","32","-analyzeduration","0","-i","pipe:0"};

    internal void Connect(Process encoder,Action<string>? log=null)
    {
        var input=helper.StandardOutput.BaseStream;
        var output=encoder.StandardInput.BaseStream;
        // Preserve backpressure. Never accumulate an unbounded queue of raw frames.
        _=Task.Run(async ()=>{
            try {
                input.CopyTo(output,256*1024);
                var reason=(await diagnostics!).Trim();
                if(reason.Length!=0){Failure=reason;log?.Invoke("window: "+reason);}
            } catch(IOException) { /* The preview encoder exits after one image. */ }
              catch(ObjectDisposedException) { }
            finally {
                // EOF flushes the encoder without inserting a text command into raw video.
                try{output.Close();}catch(IOException){}
            }
        });
    }

    internal Task RequestStopAsync()=>helper.StandardInput.WriteLineAsync("q");

    public void Dispose()
    {
        job?.Dispose();
        try{if(!helper.HasExited)helper.Kill();}catch(InvalidOperationException){}
        helper.Dispose();
    }
}
