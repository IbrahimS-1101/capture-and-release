# Changelog

## 1.0.0

- Start with Record screen or Edit video. Resume an edit or open the last recording from the recorder.
- Scale the recorder and editor for larger Windows display settings. Remember the last PNG destination separately from video exports.
- Choose adaptive CRT Studio with three phosphor layouts, independent curvature and automatic spacing. Classic remains available for existing presets.
- Added EGA and VGA-inspired palettes, optional pixelation, film grain and VHS tape.

- Added optional Preserve details, brightness, contrast and adjustable ordered dithering for both CGA palettes.

- Combined editing actions into one row, added the Crop area / Result switch and made the export summary visible on all video tabs. Size, quality and encoder now live on Export.
- Shared the effect pipeline across still frames, sample clips and video exports. Added two optional four-color CGA-inspired looks with ordered dithering. Original remains the default.

- Added a timeline under the video on all editor tabs. Drag the green trim handles or the blue preview marker. Exact entry and full-video reset remain in Trim.

- Windows capture can wait for a minimized game, fit changing dimensions into one recording and hold the last picture with audio until restored.

- Added optional Windows Graphics Capture for a single window alongside classic Window and Screen capture. Preview, motion warnings, application audio and save-on-interruption work with the new mode.

## 0.4.0 beta 1 — Video tools

- Added trim, precise crop and movable aspect-preset selections.
- Added Original/CRT filters, optional picture-matched presets, still preview and PNG export.
- Added original audio volume/mute, one added audio file with separate level, delay and fades, plus standalone file listening.
- Added temporary in-app video/audio samples up to ten seconds.
- Added aspect-preserving 1080p/720p bounds, quality presets, and CPU/NVIDIA export.
- Number conflicting MP4/PNG names without replacing existing files.
- Added optional coffee/X links in About; application remains free under GPL-3.0-only.
- Moved to supported .NET 10 LTS; retained selected-application audio and documented capture limits.
- Public ZIP continues to obtain FFmpeg separately through checksum-verified setup.

## 0.3.0 beta — first public release

- Renamed to Capture & Release.
- Added an About dialog with author, license and component credits.
- Preserved Screen and supported Window capture, application-only audio, CPU/NVIDIA encoding, preview, countdown, shortcuts and recovery.
- Settings now use a separate CaptureAndRelease folder, with migration from the earlier names.
- Added one-time, SHA-256-verified upstream FFmpeg setup. Public archives do not bundle FFmpeg binaries.
- Added public build instructions, GPL-3.0-only licensing and documented compatibility/validation limits.
- Excluded personal recordings, settings, local logs, development history and debug symbols from public artifacts.

Earlier Gameplay Recorder and Local Screen Recorder versions were personal test builds.
