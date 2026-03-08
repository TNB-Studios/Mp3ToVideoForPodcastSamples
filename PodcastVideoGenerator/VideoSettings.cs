namespace PodcastVideoGenerator;

public class VideoSettings
{
    public required string Mp3Path { get; set; }
    public required string TemplateImagePath { get; set; }
    public required string WaveformBgPath { get; set; }
    public string? IconPath { get; set; }
    public required string TextLine1 { get; set; }
    public required string TextLine2 { get; set; }
    public required string OutputPath { get; set; }
    public int Fps { get; set; } = 24;

    // Icon position: percentage of image dimensions
    public int IconXPercent { get; set; } = 5;
    public int IconYPercent { get; set; } = 15;
    // Icon size as percentage of image width (rendered as square)
    public int IconSizePercent { get; set; } = 25;

    // Text vertical center as percentage from top of image
    public int TextYPercent { get; set; } = 50;
}
