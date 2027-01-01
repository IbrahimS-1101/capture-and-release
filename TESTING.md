# Capture & Release 1.0.0 verification

Use a separate extracted copy. Before setup, run the executable with `--setup-check check-setup` to verify missing-tool guidance. After setup, test window capture, selected audio, trim, movable crop, preview, export and cancellation. Check that a second save leaves existing files intact. Check recorder and editor at 100%, 125% and 150% Windows scaling.

For CRT Studio, use a flat 1080p source with a bright edge and small text. Expect 7 px at 1080p and 6 px at 720p. At 600p expect 5 px. Switch to manual, resize again and verify the pitch stays fixed. Confirm curvature can be toggled separately. Check all three masks and a saved Classic preset.

## Editor checks

Use a fresh output directory for each command. The timeline and palette checks expect a generated 800 × 600 video with audio, three seconds at 30 fps.

    .\app\CaptureAndRelease.exe --palette-check .\.build\palettes --video <video> --gpu-test --test-playback
    .\app\CaptureAndRelease.exe --timeline-test .\.build\editor --video <video>

Omit --gpu-test on PCs without NVIDIA encoding. The palette checks require Vulkan. Check palette.json for four-color CGA, 16-color EGA and 256-color VGA PNG membership, nearest color on the test chart, dithering, resized images, matching sample/export frames, audio and restoration of CRT and Original. Compare the first frame of each MP4 with its corresponding still, allowing for compression. The timeline check includes live summary fields, invalid edits, silent and mixed output settings, the active filename and source/result switching in Crop.

# Development timeline checks

Use a generated three-second 800 × 600 video with audio at 30 fps and a fresh output folder.

    .\app\CaptureAndRelease.exe --timeline-test .\.build\timeline --video <video>

Check timeline.json and both window images. Verify that the green handles change the exact fields, the blue marker leaves the selection unchanged, and the end handle shows the last included frame. Reset should preserve the current position. Opening a still should reclaim the timeline area. On a longer recording, switch to Crop or Audio and seek again. Confirm that a sample and an export use the same range. Check 125% and 150% display scaling separately.

# Development window capture checks

Run one at a time on an interactive Windows desktop with the shortcut free. Each command uses a fresh output folder and records a generated window with a test tone.

    .\app\CaptureAndRelease.exe --ui-self-test .\.build\modern-cpu --modern-test
    .\app\CaptureAndRelease.exe --ui-self-test .\.build\modern-gpu --modern-test --gpu-test
    .\app\CaptureAndRelease.exe --ui-self-test .\.build\modern-cover --covered-test
    .\app\CaptureAndRelease.exe --ui-self-test .\.build\modern-still --modern-test --static-test

Check ui-report.json and play the clips. The moving tests save once normally and once on closing the generated source. The covered test uses a separate magenta window over an 800 × 600 animation at a capture rate of 60 fps. Check for uninterrupted motion with no magenta cover. The second clip starts minimized. Cancel and restart the wait, then restore. Verify one continuous MP4 through 800 × 600, 1280 × 720, minimize, restore, 640 × 480 and back to 800 × 600. Expect bars on the widescreen section, a held picture during minimize, then movement and uninterrupted test tone. Closing should save the clip. Repeat with --covered-test --gpu-test in a fresh directory. The static test checks that the warning appears without interrupting audio or recording.

For a real game or browser, choose Window · Windows capture (test). Check the preview while playing, record 15–20 seconds, then seek through the result. Check the selected window and application audio. Try covering it with a non-sensitive window. Repeat after changing the encoder if needed. Minimize briefly, then restore. Check that movement resumes and the same file contains both parts.

# Development navigation checks

Use a generated 800 × 600 video with audio, at least three seconds long. Use fresh output folders.

    .\app\CaptureAndRelease.exe --navigation-test .\.build\navigation --video <video>
    .\app\CaptureAndRelease.exe --ui-self-test .\.build\recorder --window-test
    .\app\CaptureAndRelease.exe --release-checks .\.build\crop --video <video>

The navigation test uses a known video as the last saved path. The window test separately records its own generated scene and checks availability of the editing action. Test the complete path with a real game as well. Check that dragging a video from Explorer onto Home loads it and that returning Home preserves edits until exit.

# Previous beta validation and limits

Windows 11 x64 beta, tested on one PC. A clean independent second-PC test has not been completed. Raw recordings, desktop captures and local reports are excluded from publication.

## Owner field results

The owner reported DOSBox recording with CPU and Cyberpunk 2077 with CPU/NVIDIA. Background-video sound was excluded from selected-game audio. Fullscreen transitions can interrupt recording, as documented.

Editing field results passed trim + CRT, manual crop, smaller exports, added sound with separate volume/fades/muted original, and a longer combined crop/trim/audio export with sound synchronized throughout. Video files supplied added audio; images without audio were rejected. Persistent crop display, optional picture presets, samples and numbered outputs were also reported working. New drag-to-move behavior is controlled-tested; checking it with the owner's footage remains useful before calling a release stable.

## Controlled checks

- CPU/NVIDIA exports, full stream decode, dimensions/frame times and AAC packet preservation where copied.
- Constant/variable frame rate, nonzero origins, accurate cuts and timed audio-cue sync.
- Crop pixels/dimensions, movement without resizing, edge limits, 100% view and explicit redraw.
- Original processing without Vulkan, approved CRT reference, scaled preview comparison and explicit HDR rejection.
- Volume/mute, multiple tracks, selected-track mixing, delay/fades and short/absent soundtracks.
- In-app sample open/play/pause/seek/resume/cancel, retaining the whole section's audio timeline.
- Standalone MP3/WAV/M4A listening, full-file seeking, unchanged edits and missing/changed-file errors.
- Numbered names, late collisions, frozen edits, locked/changed input protection and temporary cleanup.
- Recorder preview, countdown, shortcut start/stop, unchanged target bounds/focus, interruption saving and shortcut pause around Video tools.
- About text/link destinations, normal/minimum layouts, setup/archive/tool hashes and publication privacy/allowlist review.

This release moves to supported .NET 10 LTS. Recording, export and playback are checked on that runtime. These results establish the listed cases on this PC, not universal game/driver compatibility or performance.

## Developer entry points

Use fresh folders. Some checks need synthetic fixtures, NVIDIA hardware, Vulkan or normal desktop/media access.

```powershell
.\app\CaptureAndRelease.exe --ui-self-test .\.build\recorder-check
.\app\CaptureAndRelease.exe --release-checks .\.build\crop-check --video <synthetic-video>
.\app\CaptureAndRelease.exe --editing-tests .\.build\editing-check --fixtures <fixture-folder> --include-nvidia
.\app\CaptureAndRelease.exe --trim-tests .\.build\trim-check --fixtures <fixture-folder>
.\app\CaptureAndRelease.exe --crt-export-tests .\.build\export-check --fixtures <fixture-folder> --include-nvidia
```

The recorder check creates its own animated/audio window and interrupts its own capture subprocess. It does not send real shortcuts to the user's game. This simulated loss is not an exclusive-fullscreen transition. `source/make-export-fixtures.py` creates basic synthetic media; extended local cases are described in test code. Personal gameplay is neither required nor included.

Remaining limits: clean-PC setup, broader/older/multiple GPUs, anti-cheat games, HDR, extended sessions beyond owner reports and every Windows scaling setting. Known browser/window and fullscreen limitations remain in README.

## Pixelation

Append `--pixel-frame "<landscape PNG>"` to the palette check. Use a large landscape image for the 720p fit check. This also tests preset and custom grids, portrait rotation, size limits, CRT bypass, and single-color 4 × 4 blocks in a 640 × 480 crop. Sample and export checks then run with a custom 160 × 120 grid on Original colors and all palette filters. Run without this option to test normal unpixelated output. Inspect small text in motion at 320 × 200 and 640 × 400.

## Film grain, VHS and CRT

    .\app\CaptureAndRelease.exe --analog-check .\.build\analog --image <PNG> --video <video> --gpu-test --test-playback

Use the generated 800 × 600 test clip described above. Inspect checks.txt, zero and default stills, CPU/GPU outputs and playback. The test compares overlapping uncompressed frames at different trim starts and checks the preview against the first frame of the later sample. Repeat on a constant gray clip to check that the noise evolves. A separate run with --comparison <short-video> and --vfr <variable-frame-rate-video> plus --video <video-with-audio> exports four full comparison clips and two timing tests.

In CRT, compare Smooth curves and fine patterns on and off at 100%, then review a smaller MP4 at playback size. Inspect borders, HUD lettering, dense stripes, scanlines, curvature, shadows and bloom. Old settings should reproduce the original look. Match this picture enables smoothing. Check preset save and reload.
