# Podcast Video Generator

A Windows desktop app that generates MP4 video clips from podcast audio samples, with animated waveform visualizations — ready to post on social media.

You provide an MP3 clip, a template image, a waveform background, and some text, and the app produces a video with a dancing waveform synced to the audio.

## Requirements

- **Windows 10/11**
- **.NET 8 SDK** — [Download](https://dotnet.microsoft.com/download/dotnet/8.0)
- **FFmpeg** — required for video encoding. The app will not start without it.

### Installing FFmpeg

Option 1 — via winget:
```
winget install Gyan.FFmpeg
```

Option 2 — download from [ffmpeg.org](https://ffmpeg.org/download.html), extract, and add the `bin` folder to your system PATH.

Verify it's installed:
```
ffmpeg -version
```

## Building

```
cd PodcastVideoGenerator
dotnet build
```

## Running

```
cd PodcastVideoGenerator
dotnet run
```

Or open `PodcastVideoGenerator.csproj` in Visual Studio and run from there.

## How It Works

The app composites a video frame-by-frame:

1. The **template image** fills the entire frame and defines the output video resolution.
2. The **waveform background image** is scaled into the bottom half of the frame.
3. The **icon image** (optional) is drawn on top at a user-defined position and size.
4. The **two text lines** are rendered in white (with a drop shadow) straddling a user-defined vertical position.
5. For each frame, an **animated waveform** is drawn over the bottom half, based on the audio amplitude at that point in time.
6. The frames are piped to FFmpeg, which encodes them as H.264 video with the MP3 re-encoded as AAC audio.

## UI Controls

| Control | Description |
|---|---|
| **MP3 File** | The audio file for the video. The video duration matches the MP3 length. |
| **Template Image** | The background image used for every frame. Its dimensions set the output video resolution (displayed as **Output Size** once selected). The bottom half of this image should be plain white or a solid color, as it will be covered by the waveform background and animated waveform. |
| **Waveform BG Image** | A background image placed behind the animated waveform in the bottom half of the video. |
| **Icon Image** | Optional. A logo or artwork overlaid on the video (rendered as a square). |
| **Icon Position — Left edge** | Horizontal position of the icon's left edge, as a percentage from the left edge of the image (0 = far left, 100 = far right). |
| **Icon Position — Top edge** | Vertical position of the icon's top edge, as a percentage from the top edge of the image (0 = top, 100 = bottom). |
| **Icon Position — Size** | Width and height of the icon as a percentage of the root image width. |
| **Text Line 1** | Primary text (e.g. podcast name). Rendered in bold white, auto-sized to fit. Positioned just above the text Y center. |
| **Text Line 2** | Secondary text (e.g. episode title). Rendered smaller, just below the text Y center. |
| **Text Y Position** | Vertical center point for the two text lines, as a percentage from the top of the image. 50 = dead center. |
| **Output MP4** | Where to save the generated video file. |
| **Frame Rate (FPS)** | Video frame rate — 15, 24, or 30 fps. Higher values produce smoother waveform animation but take longer to render. Defaults to 30. |

## Settings Persistence

All fields, slider positions, and the window position are automatically saved when the app closes and restored on next launch. Settings are stored in `%LOCALAPPDATA%\PodcastVideoGenerator\settings.json`.

## Dependencies

- [NAudio](https://github.com/naudio/NAudio) — MP3 decoding and audio sample extraction
- [SkiaSharp](https://github.com/mono/SkiaSharp) — frame rendering (images, text, waveform bars)
- [FFmpeg](https://ffmpeg.org/) — video encoding (external, must be installed separately)
