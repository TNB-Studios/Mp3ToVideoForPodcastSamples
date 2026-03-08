using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PodcastVideoGenerator;

public partial class MainWindow : Window
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PodcastVideoGenerator", "settings.json");

    public MainWindow()
    {
        InitializeComponent();
        Icon = new System.Windows.Media.Imaging.BitmapImage(
            new Uri("pack://application:,,,/app_icon.png"));
        Loaded += (_, _) =>
        {
            LoadSettings();
            CheckFfmpeg();
        };
    }

    private static string? GetDirectoryOf(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return Path.GetDirectoryName(path); }
        catch { return null; }
    }

    private void BrowseMp3_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "MP3 Files|*.mp3",
            InitialDirectory = GetDirectoryOf(txtMp3Path.Text) ?? ""
        };
        if (dlg.ShowDialog() == true)
            txtMp3Path.Text = dlg.FileName;
    }

    private void BrowseTemplate_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp",
            InitialDirectory = GetDirectoryOf(txtTemplatePath.Text) ?? ""
        };
        if (dlg.ShowDialog() == true)
        {
            txtTemplatePath.Text = dlg.FileName;
            UpdateTemplateDimensions(dlg.FileName);
        }
    }

    private void BrowseWaveformBg_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp",
            InitialDirectory = GetDirectoryOf(txtWaveformBgPath.Text) ?? ""
        };
        if (dlg.ShowDialog() == true)
            txtWaveformBgPath.Text = dlg.FileName;
    }

    private void BrowseIcon_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp",
            InitialDirectory = GetDirectoryOf(txtIconPath.Text) ?? ""
        };
        if (dlg.ShowDialog() == true)
            txtIconPath.Text = dlg.FileName;
    }

    private void BrowseOutput_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "MP4 Video|*.mp4",
            DefaultExt = ".mp4",
            InitialDirectory = GetDirectoryOf(txtOutputPath.Text) ?? ""
        };
        if (dlg.ShowDialog() == true)
            txtOutputPath.Text = dlg.FileName;
    }

    private void UpdateTemplateDimensions(string imagePath)
    {
        try
        {
            using var stream = File.OpenRead(imagePath);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            lblTemplateDimensions.Text = $"{frame.PixelWidth} x {frame.PixelHeight} pixels";
            lblTemplateDimensions.Foreground = System.Windows.Media.Brushes.Black;
        }
        catch
        {
            lblTemplateDimensions.Text = "(could not read image)";
            lblTemplateDimensions.Foreground = System.Windows.Media.Brushes.Red;
        }
    }

    private void CheckFfmpeg()
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = "-version",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = System.Diagnostics.Process.Start(psi);
            proc?.WaitForExit(3000);
            if (proc?.ExitCode == 0) return;
        }
        catch { }

        MessageBox.Show(
            "FFmpeg was not found on this system.\n\n" +
            "This application requires FFmpeg to generate videos. " +
            "Please install FFmpeg and make sure it is available on your system PATH, then restart the app.\n\n" +
            "You can download it from:\nhttps://ffmpeg.org/download.html\n\n" +
            "Or install via winget:\nwinget install Gyan.FFmpeg",
            "FFmpeg Not Found",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        Application.Current.Shutdown();
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;

        lblIconX.Text = ((int)sliderIconX.Value).ToString();
        lblIconY.Text = ((int)sliderIconY.Value).ToString();
        lblIconSize.Text = ((int)sliderIconSize.Value).ToString();
        lblTextY.Text = ((int)sliderTextY.Value).ToString();
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtMp3Path.Text) ||
            string.IsNullOrWhiteSpace(txtTemplatePath.Text) ||
            string.IsNullOrWhiteSpace(txtWaveformBgPath.Text) ||
            string.IsNullOrWhiteSpace(txtOutputPath.Text))
        {
            MessageBox.Show("Please fill in all file paths (MP3, Template, Waveform BG, and Output).",
                "Missing Input", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var fpsText = ((ComboBoxItem)cmbFps.SelectedItem).Content.ToString()!;
        int fps = int.Parse(fpsText);

        btnGenerate.IsEnabled = false;
        progressBar.Value = 0;
        txtStatus.Text = "Generating video...";

        var progress = new Progress<(double percent, string message)>(p =>
        {
            progressBar.Value = p.percent;
            txtStatus.Text = p.message;
        });

        try
        {
            var settings = new VideoSettings
            {
                Mp3Path = txtMp3Path.Text,
                TemplateImagePath = txtTemplatePath.Text,
                WaveformBgPath = txtWaveformBgPath.Text,
                IconPath = string.IsNullOrWhiteSpace(txtIconPath.Text) ? null : txtIconPath.Text,
                TextLine1 = txtLine1.Text,
                TextLine2 = txtLine2.Text,
                OutputPath = txtOutputPath.Text,
                Fps = fps,
                IconXPercent = (int)sliderIconX.Value,
                IconYPercent = (int)sliderIconY.Value,
                IconSizePercent = (int)sliderIconSize.Value,
                TextYPercent = (int)sliderTextY.Value
            };

            var generator = new VideoGenerator();
            await generator.GenerateAsync(settings, progress);

            txtStatus.Text = "Done!";
            MessageBox.Show("Video generated successfully!", "Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            txtStatus.Text = "Error";
            MessageBox.Show($"Error generating video:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btnGenerate.IsEnabled = true;
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveSettings();
    }

    private void SaveSettings()
    {
        try
        {
            var data = new AppSettings
            {
                Mp3Path = txtMp3Path.Text,
                TemplatePath = txtTemplatePath.Text,
                WaveformBgPath = txtWaveformBgPath.Text,
                IconPath = txtIconPath.Text,
                TextLine1 = txtLine1.Text,
                TextLine2 = txtLine2.Text,
                OutputPath = txtOutputPath.Text,
                FpsIndex = cmbFps.SelectedIndex,
                IconX = (int)sliderIconX.Value,
                IconY = (int)sliderIconY.Value,
                IconSize = (int)sliderIconSize.Value,
                TextY = (int)sliderTextY.Value,
                WindowLeft = Left,
                WindowTop = Top,
                WindowWidth = Width,
                WindowHeight = Height
            };

            var dir = Path.GetDirectoryName(SettingsPath)!;
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Silently ignore save errors
        }
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;

            var json = File.ReadAllText(SettingsPath);
            var data = JsonSerializer.Deserialize<AppSettings>(json);
            if (data == null) return;

            txtMp3Path.Text = data.Mp3Path ?? "";
            txtTemplatePath.Text = data.TemplatePath ?? "";
            txtWaveformBgPath.Text = data.WaveformBgPath ?? "";
            txtIconPath.Text = data.IconPath ?? "";
            txtLine1.Text = data.TextLine1 ?? "Podcast Title";
            txtLine2.Text = data.TextLine2 ?? "Episode Name";
            txtOutputPath.Text = data.OutputPath ?? "";
            cmbFps.SelectedIndex = data.FpsIndex;

            sliderIconX.Value = data.IconX;
            sliderIconY.Value = data.IconY;
            sliderIconSize.Value = data.IconSize;
            sliderTextY.Value = data.TextY;

            // Update slider labels
            lblIconX.Text = data.IconX.ToString();
            lblIconY.Text = data.IconY.ToString();
            lblIconSize.Text = data.IconSize.ToString();
            lblTextY.Text = data.TextY.ToString();

            // Restore window position
            if (data.WindowLeft >= 0 && data.WindowTop >= 0)
            {
                Left = data.WindowLeft;
                Top = data.WindowTop;
            }
            if (data.WindowWidth > 0)
                Width = data.WindowWidth;
            if (data.WindowHeight > 0)
                Height = data.WindowHeight;

            // Show template dimensions if template is set
            if (!string.IsNullOrEmpty(data.TemplatePath) && File.Exists(data.TemplatePath))
                UpdateTemplateDimensions(data.TemplatePath);
        }
        catch
        {
            // Silently ignore load errors - just use defaults
        }
    }
}

public class AppSettings
{
    public string? Mp3Path { get; set; }
    public string? TemplatePath { get; set; }
    public string? WaveformBgPath { get; set; }
    public string? IconPath { get; set; }
    public string? TextLine1 { get; set; }
    public string? TextLine2 { get; set; }
    public string? OutputPath { get; set; }
    public int FpsIndex { get; set; } = 2;
    public int IconX { get; set; } = 5;
    public int IconY { get; set; } = 15;
    public int IconSize { get; set; } = 25;
    public int TextY { get; set; } = 50;
    public double WindowLeft { get; set; } = -1;
    public double WindowTop { get; set; } = -1;
    public double WindowWidth { get; set; } = 700;
    public double WindowHeight { get; set; } = 720;
}
