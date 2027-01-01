namespace GameplayRecorder;

internal static class DisplayLayout
{
    // These forms are constructed in 96-DPI design units. Scale only
    // after the full control tree, including the tab pages, is attached.
    internal static void Begin(Form form)
    {
        form.SuspendLayout();
        form.AutoScaleDimensions = new SizeF(96,96);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.AutoScroll = true;
    }

    internal static void Finish(Form form, TableLayoutPanel root, Size minimum)
    {
        root.MinimumSize = minimum;
        form.ResumeLayout(true);
        void FitWorkspace()
        {
            var area = Screen.FromControl(form).WorkingArea;
            var content = form.LogicalToDeviceUnits(minimum);
            root.MinimumSize = content;
            form.AutoScrollMinSize = content;
            var frame = form.Size - form.ClientSize;
            form.MinimumSize = new Size(Math.Min(area.Width,content.Width+frame.Width),
                                        Math.Min(area.Height,content.Height+frame.Height));
            if(form.WindowState==FormWindowState.Normal && !area.Contains(form.Bounds)){
                int w=Math.Min(area.Width,form.Width),h=Math.Min(area.Height,form.Height);
                form.SetBounds(Math.Clamp(form.Left,area.Left,area.Right-w),
                    Math.Clamp(form.Top,area.Top,area.Bottom-h),w,h);
            }
        }
        form.Load+=(_,_)=>FitWorkspace();
        form.DpiChanged+=(_,_)=>form.BeginInvoke((Action)FitWorkspace);
    }
}
