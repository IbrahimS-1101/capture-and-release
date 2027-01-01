# Capture & Release · 1.0.0

A lightweight Windows screen/window recorder with selected-application audio, plus tools to trim, crop, filter and adjust saved videos.

Created by **[Ibrahim Samir](https://github.com/IbrahimS-1101)**, with development assistance from OpenAI Codex. Free and open source under [GPL-3.0-only](LICENSE).

## Windows setup

Download **Capture-and-Release-1.0.0-windows-x64.zip** from [GitHub Releases](https://github.com/IbrahimS-1101/capture-and-release/releases). The source archive is for building the app.

You’ll need **Windows 11 x64**, **[.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)** and enough free space. Install the Desktop Runtime rather than only the base runtime. NVIDIA encoding needs a compatible GPU/driver. CRT, CGA, EGA, VGA, film grain and VHS require Vulkan, including with CPU encoding. Original works without Vulkan.

1. Extract the entire ZIP to a writable folder and keep its files together.
2. Install the .NET 10 Desktop Runtime if missing. Microsoft's installer may ask for permission.
3. Run **Setup Recording Tools.cmd** once. It obtains FFmpeg 8.0.1 from [Gyan Doshi's release](https://github.com/GyanD/codexffmpeg/releases/tag/8.0.1), verifies a pinned SHA-256 and installs FFmpeg/ffprobe with notices. Download: about 234 MB; extraction needs additional space. This script does not request administrator access.
4. Run **Start Capture & Release.cmd** to start the app, or **Start Video Tools.cmd** for editing.

The public package **does not bundle FFmpeg or .NET**. Setup needs internet once. Recording and editing then work locally. No automatic media uploads or update downloads. About links open only when clicked. The app is unsigned. Windows may show an unfamiliar-app warning.

For offline dependency setup, obtain the exact FFmpeg ZIP above and run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Install-RecordingTools.ps1 -ArchivePath .\ffmpeg-8.0.1-full_build.zip
```

The execution-policy override applies to that process only. Manual setup: copy the archive's `bin/ffmpeg.exe` and `bin/ffprobe.exe` to `app/tools` and retain LICENSE/README. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Start here

Open **Start Capture & Release.cmd** to choose **Record screen** or **Edit video**. You can also drop one video or image onto Home or the editor. Use **Start Recorder.cmd** or **Start Video Tools.cmd** to go directly to a tool.

Use **Home** to switch tasks. An open edit stays in memory until you replace the file or exit the application. Use **Resume editing** to return to it. The recorder shortcut is only active while the recorder is open, including when minimized. After saving, **Edit last recording** opens the most recent recording from this session. Export applies pending picture edits automatically. Use **Update preview** to see changes before saving a frame.

## Record one window

Under **Picture source**, use **Window · classic** for the existing method. If the picture freezes or turns black, try **Window · Windows capture (test)**. This experimental option uses Windows Graphics Capture. Both modes keep the picture limited to the selected window and use the same application audio. Neither switches to the desktop on failure.

**Windows capture (test)** can wait for a minimized game. Select the actual game window, start recording, then restore it. Once the countdown finishes, recording waits until the window is visible and its size has settled. Cancel the wait with the same shortcut or **Cancel start**. No sound or pictures are recorded while waiting.

- During capture, minimizing holds the last picture and keeps the selected application's audio. Restore the window to resume the picture. The time spent minimized stays in the MP4.
- Size changes fit inside the first captured frame. A different aspect ratio adds black bars. A small starting window limits the final resolution, so use the countdown to enter fullscreen first if you want the larger resolution.
- If the selected window closes or the application replaces it with a new one, capture can end. The recorder tries to save the captured part. Select the new window manually. The app never restores the game or switches to another window for you.

Windows may show a capture border. Protected content may be black. Test a short clip with motion and sound before a long recording. Use 30 fps first, especially with large windows. The new method transfers uncompressed frames through memory even with NVIDIA encoding.

## Check window motion

With a visibly moving scene, use Check preview. Window mode samples about 2.4 seconds. During recording, 12 seconds of very little picture change can trigger a status warning and one desktop notification per recording. Windows may suppress notifications during games. Recording continues. Check the saved clip before editing.

A still menu can trigger the warning. A moving overlay or cursor can hide a freeze. If the game is moving but the video stays still or black, try the other Window option. If both fail and you can show the whole monitor, switch manually to Screen and test a short clip with the game fullscreen. Screen includes other visible windows and notifications. Audio still follows the selected application and related processes. The app never switches modes automatically.

## Record

1. Open the game/application, refresh and select its actual window under App for audio or Window + audio. Select the game/DOSBox process rather than its launcher.
2. Choose **Screen** for the whole monitor or **Window** for the selected window where supported. Screen includes other visible windows/notifications; application selection determines audio.
3. Choose encoding, frame rate, quality, countdown and destination. Check preview. Enter fullscreen before recording starts.
4. Start or use **Ctrl + Shift + F9**. The shortcut cancels a countdown or stops/saves a recording. Wait for the saved confirmation.

Only the selected application's process-tree audio is captured. There is no microphone or system-wide fallback. Browser tabs can share a process tree, so window selection does not isolate a tab's sound.

## Video tools

Open a saved video. **Original colors** is selected initially with pixelation off. Sources and existing outputs are protected.

- **Timeline** — Click below the picture or drag the blue marker from any tab. Release to refresh the preview. This leaves the selected section unchanged. With the timeline focused, the arrow keys seek by 0.1 seconds, Page Up and Page Down by five seconds, and Home and End go to the first and last frames.
- **Trim** — Drag the green handles to choose what to keep. Release the left handle to preview the start or the right one to preview the last kept frame. Start is included and end is excluded. Enter precise times in seconds on the Trim tab or use **Set start here** and **Set end here**. **Use full video** resets the selection while preserving the preview position. Cuts follow the source frames.
- **Crop** — Choose Square, 16:9 or 9:16, enter pixel coordinates or draw with **Select on preview**. Drag inside the blue outline to move it. Switch between **Crop area** and **Result** above the picture without leaving the tab. Result applies pending edits. The outline stays out of the export.
- **Filters & effects** — Pick one look. Choose Original colors to keep the source colors. CRT offers softening, scanlines, phosphor mask, bloom and curvature. **Match this picture** applies a mild preset at the output size, keeps the curvature toggle and enables **Smooth curves and fine patterns**. This option softens curved edges and reduces false patterns from fine scanlines and RGB stripes. It can make the screen texture less visible. Defaults and legacy presets keep smoothing off. Only new presets with smoothing enabled need this build or later. The selected effect and its settings carry over when opening another source.
- **CRT · Studio** — Choose Aperture grille, Slot mask or Shadow mask. Auto lines follows the cropped output height, including changes to the export size. Auto mask size follows output height independently, using 5 px at 600p and 7 px at 1080p. Mask strength starts at 32%. Moving RGB repeat locks the size until you re-enable Auto mask size. Old Studio presets keep their saved size and strength. Switch Auto lines off to set a count by hand. Curvature works separately. Judge the mask at 100% view. Studio preserves the selected export resolution. Save or load Studio JSON presets in this panel. Choose **CRT · Classic** to use older CRT presets.
- **Film grain** — Use Amount for intensity and Grain size for texture. Inspect a still at 100% and play a sample to see motion. Set Amount to zero to remove grain.
- **VHS tape** — Adjust Softness, Color bleed, Horizontal wobble, Tape noise and Tracking distortion. Tracking adds a moving band and bottom-edge flutter. Set all five controls to zero for a clean picture. The filter leaves audio alone.
- **Motion and file size** — Both effects use the original timeline. Still images show a single instant. Moving grain and static can substantially increase MP4 size. Try less grain or noise, or choose Balanced under Export.
- **Pixelation** — Select Original colors or a palette and choose Early DOS (160 × 100), Classic DOS (320 × 200), DOS high resolution (640 × 400), Classic PC (640 × 480) or Custom. Click **Result**. A smaller grid produces larger blocks and can make text harder to read. Presets rotate on portrait crops. Custom takes width and height as entered (2–8192 each). The grid never exceeds either output dimension. The whole crop fills the export at its usual aspect ratio, so blocks may be rectangular. For square blocks, use a grid matching the crop ratio such as 320 × 180 for 16:9. Choose **Off** to remove pixelation. CRT, film grain and VHS skip pixelation. Switching back restores the grid.
- **CGA, EGA and VGA palettes** — Choose CGA cyan and magenta, CGA green and red (four colors each), EGA (16 colors), or VGA-inspired (256 colors). The VGA preset combines 216 RGB colors with 40 additional gray levels. The panel shows a sample. Game-specific palettes can differ. **Reset palette** restores Preserve details, 30% dithering and neutral brightness and contrast. CGA uses brightness to separate shapes. EGA lifts shadows while retaining hue before color matching. For direct nearest-color mapping, turn off Preserve details and set all three sliders to zero. Choose **Result** after adjusting. These are visual styles and keep the output resolution you select. H.264 compression and video playback scaling can soften the pattern or introduce intermediate colors.
- **Audio:** adjust/mute original sound or add one file. Video files can supply audio; files without audio are rejected. Added sound has a separate level, clip-relative start and fades. It plays once and ends with the section. With an added file, one chosen original track and added sound become one stereo AAC track; without one, original tracks stay separate.
- **Listen to file:** identify the selected file alone, with pause/restart/full-file seeking. Mix edits are not applied.
- **Export** — Choose picture size, quality and CPU or NVIDIA encoding on the Export tab. The summary below the picture follows changes on every tab. It shows target dimensions, kept duration, filter, encoder, quality and active audio. Hover for details or read the Export tab for track levels, added file, delay and fades. Actual cut length can vary by a frame. Fit presets preserve proportions and never enlarge a picture.
- **Bottom controls** — Update the preview, play a sample, save a PNG or export a separate H.264 MP4. Cancel appears beside progress during an operation.


**Update preview** applies picture changes to a still frame. **Play 10 s sample** renders current edits to a temporary clip and plays it inside the app. It starts at Preview time if inside the kept section, otherwise at its beginning. Audio delay/fades remain aligned to the full saved section when sampling its middle/end. Close, adjust and regenerate to compare. This is rendered sampling, not a live timeline/mixer.

Playback supports pause/replay, restart and seeking through Windows media components. Open in player is available for unsupported playback. Samples are cleaned on close on a best-effort basis if another player holds them open. Cancel preparation/export beside progress.

Save frame PNG remembers the last successful folder on this PC independently of MP4 export. If unavailable, the source folder is used. PNG saves include completed picture edits. Saved JSON is CRT-only, not an editing project. New sources reset trim, crop, added sound, size and quality while retaining the chosen look and encoder. Crop comes first. CRT Studio, film grain, VHS and smoothed Classic CRT work at export size. Legacy CRT runs before resizing. CGA, EGA and VGA map colors at the chosen grid size before sharp enlargement, or at export size when pixelation is off. Conflicting MP4/PNG names are numbered, including conflicts arising during encoding; completion shows the actual saved name.

## Why encoder file sizes differ

CPU uses x264; NVIDIA uses NVENC. Both encode H.264 but choose predictions, motion representations and remaining picture detail differently. Our presets target quality rather than a fixed file size; matching names/numbers do not promise identical quality or size across encoders. Nearly identical-looking pictures can therefore use different amounts of data. A larger file alone is not proof of a better picture.

## Limits, files and recovery

- Classic Window capture of Chrome can be black while audio/pointer work. Try Windows capture first. Screen mode with the browser fullscreen is a workaround; anything covering it remains visible.
- Alt-Tab, display/fullscreen changes or source closure can interrupt recording. The captured portion is saved where possible; automatic reconnect is unavailable. Stop before switching away.
- DOSBox may leave fullscreen or close during switching. Windows capture can follow size changes while the same window stays available. Check a moving scene after loading. The recorder does not send Alt-Tab/Alt-Enter or resize the game.
- Window support varies; keep it restored and test a short clip. Compatibility capture is an alternate Screen method, not a guaranteed fullscreen fix.
- Editing supports completed opaque SDR, square pixels, up to 32 megapixels/frame and 24 hours. Tagged PQ/HLG HDR and non-square pixels are rejected; untagged HDR is not always identifiable. MP4 requires even dimensions.
- Unchanged whole-video AAC can be copied; cuts/audio edits encode AAC at 192 kb/s. Empty audio tracks in a cut may be omitted. A limiter handles boosts/mixes but cannot repair existing distortion.
- Curved/fine CRT patterns can alias after compression/display scaling. Judge the sample/output at intended size. PNG preview does not simulate H.264 compression exactly.
- One kept section, one rectangular crop and one added file. No streaming, automatic upload, tab-specific capture, animated crop, multi-clip timeline or frame interpolation. Subtitles/chapters/source metadata are not copied.
- At least 1 GB free to start; large jobs need more. Recording limit: five and a half hours. Abrupt exits can leave owned intermediate folders.

Recordings default to Videos / Screen Recordings. Preferences use `%LOCALAPPDATA%\CaptureAndRelease-1\settings.json`, with older preferences read for migration. The last successful PNG destination is stored in frame-folder.txt beside those preferences. No personal settings are bundled.

A `.recording-…` folder beside each recording holds intermediate media, timing and logs. If finalization was interrupted, use Recover recording and select its `session.json`. Keep intermediates until recovery succeeds. Recovery after disk/power failure is not guaranteed. Logs can contain paths/application names; review before sharing.

Editing exports lock/check inputs, use a unique temporary folder by the destination and commit without overwriting. Original sources are not modified.

## Build and validation

Install .NET 10 SDK (10.0.402 or a later compatible feature band), Visual Studio C++ desktop build tools and a recent Windows SDK:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\source\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\Install-RecordingTools.ps1
```

The native build uses C++/WinRT from the Windows SDK and builds both ProcessAudio.exe and WindowCapture.exe in app/tools. No third-party managed packages are needed. Intermediates stay in `.build`. See [TESTING.md](TESTING.md), [CHANGELOG.md](CHANGELOG.md) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Local checks do not establish broad hardware or clean second-PC compatibility.

## Optional support

The program is free to use. Sharing anywhere is appreciated; a mention on **[X](https://x.com/isamirDM)** or **[a coffee](https://buymeacoffee.com/isamir)** is welcome. Support is optional and unlocks no features. Bug reports/improvements are welcome; no response time is promised.
