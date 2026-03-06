namespace QrGeneratorWpf.Prototypes.SpeechToText;

public sealed class SpeechSettings
{
    public string LanguageCode { get; init; } = "es-ES";
    public bool AutoDetectLanguage { get; init; }
    public bool ProfanityFilter { get; init; }
    public bool AutoPunctuation { get; init; } = true;
    public bool ShowTimestamps { get; init; }
    public int SilenceTimeoutSeconds { get; init; } = 3;
}
