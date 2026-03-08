using System.Diagnostics;
using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SkiaSharp;

namespace PodcastVideoGenerator;

public class VideoGenerator
{
    public async Task GenerateAsync(
        VideoSettings settings,
        IProgress<(double percent, string message)> progress)
    {
        // Load audio samples and get duration
        progress.Report((0, "Reading audio file..."));
        var audioData = await Task.Run(() => ReadMp3Samples(settings.Mp3Path));
        var samples = audioData.samples;
        var sampleRate = audioData.sampleRate;
        var duration = audioData.duration;

        // Load images
        progress.Report((2, "Loading images..."));
        using var templateBitmap = SKBitmap.Decode(settings.TemplateImagePath);
        using var waveformBgBitmap = SKBitmap.Decode(settings.WaveformBgPath);
        SKBitmap? iconBitmap = null;
        if (!string.IsNullOrEmpty(settings.IconPath))
            iconBitmap = SKBitmap.Decode(settings.IconPath);

        try
        {
            int width = templateBitmap.Width;
            int height = templateBitmap.Height;
            int totalFrames = (int)(duration.TotalSeconds * settings.Fps);

            // The bottom half is the waveform area
            int waveformTop = height / 2;
            int waveformHeight = height - waveformTop;

            // Text center Y position based on user percentage
            float textCenterY = height * (settings.TextYPercent / 100f);

            // Icon dimensions and position
            // X% = left edge of icon from left edge of image
            // Y% = top edge of icon from top edge of image
            // Size% = icon width (and height, square) as % of image width
            int iconSize = (int)(width * (settings.IconSizePercent / 100f));
            int iconX = (int)(width * (settings.IconXPercent / 100f));
            int iconY = (int)(height * (settings.IconYPercent / 100f));

            // Pre-render the base frame
            progress.Report((3, "Building base frame..."));
            byte[] baseFramePixels;
            using (var baseFrame = new SKBitmap(width, height))
            {
                using (var canvas = new SKCanvas(baseFrame))
                {
                    // Draw template image as full background
                    canvas.DrawBitmap(templateBitmap, 0, 0);

                    // Draw waveform background in the bottom half, scaled to fit
                    var waveformBgDest = new SKRect(0, waveformTop, width, height);
                    canvas.DrawBitmap(waveformBgBitmap, waveformBgDest);

                    // Draw text lines straddling the text center position
                    DrawTextOverlay(canvas, settings.TextLine1, settings.TextLine2, width, textCenterY);

                    // Draw icon LAST so it's always on top of everything
                    if (iconBitmap != null)
                    {
                        var iconDest = new SKRect(iconX, iconY, iconX + iconSize, iconY + iconSize);
                        using var iconPaint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };
                        canvas.DrawBitmap(iconBitmap, iconDest, iconPaint);
                    }
                }
                baseFramePixels = baseFrame.Bytes;
            }

            // Find ffmpeg
            var ffmpegPath = FindFfmpeg();

            // Build ffmpeg process
            progress.Report((5, "Starting FFmpeg..."));
            var ffmpegArgs = $"-y -f rawvideo -pix_fmt bgra -s {width}x{height} -r {settings.Fps} -i - " +
                             $"-i \"{settings.Mp3Path}\" " +
                             $"-c:v libx264 -preset medium -crf 20 -pix_fmt yuv420p " +
                             $"-c:a aac -b:a 192k -shortest " +
                             $"\"{settings.OutputPath}\"";

            using var ffmpeg = new Process();
            ffmpeg.StartInfo = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = ffmpegArgs,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true
            };

            var errorOutput = new System.Text.StringBuilder();
            ffmpeg.ErrorDataReceived += (_, args) =>
            {
                if (args.Data != null) errorOutput.AppendLine(args.Data);
            };

            ffmpeg.Start();
            ffmpeg.BeginErrorReadLine();

            var stdin = ffmpeg.StandardInput.BaseStream;
            var samplesPerFrame = (int)((double)sampleRate / settings.Fps);

            await Task.Run(async () =>
            {
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    if (frame % 10 == 0)
                    {
                        double pct = 5 + (90.0 * frame / totalFrames);
                        progress.Report((pct, $"Rendering frame {frame + 1}/{totalFrames}..."));
                    }

                    int sampleStart = frame * samplesPerFrame;
                    int sampleEnd = Math.Min(sampleStart + samplesPerFrame, samples.Length);
                    int sampleCount = Math.Max(0, sampleEnd - sampleStart);

                    using var frameBitmap = new SKBitmap(width, height);
                    System.Runtime.InteropServices.Marshal.Copy(baseFramePixels, 0, frameBitmap.GetPixels(), baseFramePixels.Length);

                    using (var canvas = new SKCanvas(frameBitmap))
                    {
                        DrawWaveform(canvas, samples, sampleStart, sampleCount, 0, waveformTop, width, waveformHeight);
                    }

                    byte[] pixelData = frameBitmap.Bytes;
                    await stdin.WriteAsync(pixelData, 0, pixelData.Length);
                }
            });

            stdin.Close();

            progress.Report((96, "Finalizing video..."));
            await ffmpeg.WaitForExitAsync();

            if (ffmpeg.ExitCode != 0)
                throw new Exception($"FFmpeg exited with code {ffmpeg.ExitCode}.\n{errorOutput}");

            progress.Report((100, "Done!"));
        }
        finally
        {
            iconBitmap?.Dispose();
        }
    }

    private static (float[] samples, int sampleRate, TimeSpan duration) ReadMp3Samples(string mp3Path)
    {
        using var reader = new Mp3FileReader(mp3Path);
        int sampleRate = reader.WaveFormat.SampleRate;
        var duration = reader.TotalTime;

        var sampleProvider = reader.ToSampleProvider();
        ISampleProvider monoProvider;
        if (reader.WaveFormat.Channels == 2)
        {
            monoProvider = new StereoToMonoSampleProvider(sampleProvider)
            {
                LeftVolume = 0.5f,
                RightVolume = 0.5f
            };
        }
        else
        {
            monoProvider = sampleProvider;
        }

        var allSamples = new List<float>();
        var buffer = new float[sampleRate];
        int read;
        while ((read = monoProvider.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
                allSamples.Add(buffer[i]);
        }

        return (allSamples.ToArray(), sampleRate, duration);
    }

    private static void DrawTextOverlay(SKCanvas canvas, string line1, string line2, int width, float textCenterY)
    {
        using var paint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = true,
            TextAlign = SKTextAlign.Center,
            Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold)
        };

        using var shadowPaint = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 160),
            IsAntialias = true,
            TextAlign = SKTextAlign.Center,
            Typeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold)
        };

        float maxWidth = width * 0.8f;
        float lineGap = 12; // gap between the two lines

        // Line 1 - larger, positioned just ABOVE center
        paint.TextSize = 60;
        while (paint.MeasureText(line1) > maxWidth && paint.TextSize > 20)
            paint.TextSize -= 2;
        float line1Size = paint.TextSize;

        // Line 1 baseline: just above the center line
        float line1Y = textCenterY - lineGap / 2f;

        shadowPaint.TextSize = paint.TextSize;
        canvas.DrawText(line1, width / 2f + 2, line1Y + 2, shadowPaint);
        canvas.DrawText(line1, width / 2f, line1Y, paint);

        // Line 2 - smaller, positioned just BELOW center
        paint.TextSize = Math.Min(line1Size * 0.7f, 42);
        while (paint.MeasureText(line2) > maxWidth && paint.TextSize > 14)
            paint.TextSize -= 2;

        // Line 2 baseline: below center + the text ascent (so it starts at the center line)
        float line2Y = textCenterY + lineGap / 2f + paint.TextSize;

        shadowPaint.TextSize = paint.TextSize;
        canvas.DrawText(line2, width / 2f + 2, line2Y + 2, shadowPaint);
        canvas.DrawText(line2, width / 2f, line2Y, paint);
    }

    private static void DrawWaveform(SKCanvas canvas, float[] samples, int sampleStart, int sampleCount,
        int x, int y, int width, int height)
    {
        if (sampleCount == 0) return;

        int barCount = width / 4;
        int samplesPerBar = Math.Max(1, sampleCount / barCount);
        float centerY = y + height / 2f;
        float maxBarHeight = height * 0.8f / 2f;

        using var paint = new SKPaint
        {
            Color = new SKColor(0, 200, 255, 200),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        using var glowPaint = new SKPaint
        {
            Color = new SKColor(0, 200, 255, 60),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        for (int i = 0; i < barCount; i++)
        {
            int offset = sampleStart + i * samplesPerBar;
            if (offset >= samples.Length) break;

            float sum = 0;
            int count = Math.Min(samplesPerBar, samples.Length - offset);
            for (int s = 0; s < count; s++)
            {
                float sample = samples[offset + s];
                sum += sample * sample;
            }
            float rms = MathF.Sqrt(sum / count);

            float barHeight = Math.Min(rms * 3f, 1f) * maxBarHeight;
            if (barHeight < 1) barHeight = 1;

            float barX = x + i * 4;
            float barWidth = 3;

            var glowRect = new SKRect(barX - 1, centerY - barHeight - 2, barX + barWidth + 1, centerY + barHeight + 2);
            canvas.DrawRoundRect(glowRect, 2, 2, glowPaint);

            var rect = new SKRect(barX, centerY - barHeight, barX + barWidth, centerY + barHeight);
            canvas.DrawRoundRect(rect, 1.5f, 1.5f, paint);
        }
    }

    private static string FindFfmpeg()
    {
        var candidates = new[]
        {
            "ffmpeg",
            "ffmpeg.exe",
            @"C:\ffmpeg\bin\ffmpeg.exe",
            @"C:\Program Files\ffmpeg\bin\ffmpeg.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ffmpeg", "bin", "ffmpeg.exe")
        };

        foreach (var candidate in candidates)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = candidate,
                    Arguments = "-version",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var proc = Process.Start(psi);
                proc?.WaitForExit(3000);
                if (proc?.ExitCode == 0)
                    return candidate;
            }
            catch
            {
                // Not found, try next
            }
        }

        throw new Exception(
            "FFmpeg not found. Please install FFmpeg and ensure it is on your PATH.\n" +
            "Download from: https://ffmpeg.org/download.html");
    }
}
