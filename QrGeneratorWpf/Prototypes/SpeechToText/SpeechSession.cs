namespace QrGeneratorWpf.Prototypes.SpeechToText;

public sealed class SpeechSession
{
    public DateTimeOffset CreatedAtUtc { get; init; }
    public string LanguageCode { get; init; } = "n/a";
    public double DurationSeconds { get; init; }
    public string Transcript { get; init; } = string.Empty;

    public string DisplayTime => CreatedAtUtc.ToLocalTime().ToString("HH:mm");
    public string DisplayLanguage => LanguageCode;
    public string DisplayDuration => $"{DurationSeconds:F1}s";
    public string Preview => Transcript.Length <= 80 ? Transcript : $"{Transcript[..80]}...";
}
