using System.Text.Json;
using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;

namespace QrGeneratorWpf.Prototypes.SpeechToText;

public sealed class SpeechTranscriptionService : IDisposable
{
    private const string SilenceTimeoutProperty = "Speech_SegmentationSilenceTimeoutMs";
    private const string PostProcessingProperty = "SpeechServiceResponse_PostProcessingOption";
    private static readonly string[] SupportedLanguages = new[] { "es-ES", "de-DE", "en-US" };

    private SpeechRecognizer? _recognizer;
    private readonly List<(DateTimeOffset Timestamp, string Text)> _finalItems = new();
    private DateTimeOffset _startedAtUtc;
    private SpeechSettings? _activeSettings;
    private string? _detectedLanguage;

    public event Action<string>? PartialRecognized;
    public event Action<string, DateTimeOffset>? FinalRecognized;
    public event Action<string>? ErrorRaised;

    public bool IsRunning { get; private set; }

    public async Task StartContinuousRecognitionAsync(SpeechSettings settings)
    {
        if (IsRunning)
        {
            await StopContinuousRecognitionAsync();
        }

        var speechConfig = BuildSpeechConfig(settings);
        _recognizer = CreateRecognizer(settings, speechConfig);
        _activeSettings = settings;
        _finalItems.Clear();
        _detectedLanguage = null;
        _startedAtUtc = DateTimeOffset.UtcNow;

        _recognizer.Recognizing += OnRecognizing;
        _recognizer.Recognized += OnRecognized;
        _recognizer.Canceled += OnCanceled;

        try
        {
            await _recognizer.StartContinuousRecognitionAsync();
            IsRunning = true;
        }
        catch (Exception ex)
        {
            CleanupRecognizer();
            throw new InvalidOperationException($"No se pudo iniciar el reconocimiento continuo: {ex.Message}", ex);
        }
    }

    public async Task<SpeechSession?> StopContinuousRecognitionAsync()
    {
        if (!IsRunning || _recognizer is null || _activeSettings is null)
        {
            return null;
        }

        try
        {
            await _recognizer.StopContinuousRecognitionAsync();
        }
        finally
        {
            IsRunning = false;
            CleanupRecognizer();
        }

        if (_finalItems.Count == 0)
        {
            return null;
        }

        var transcript = string.Join(Environment.NewLine, _finalItems.Select(i => i.Text));
        var duration = (DateTimeOffset.UtcNow - _startedAtUtc).TotalSeconds;
        var language = _activeSettings.AutoDetectLanguage && !string.IsNullOrWhiteSpace(_detectedLanguage)
            ? _detectedLanguage!
            : _activeSettings.LanguageCode;

        return new SpeechSession
        {
            CreatedAtUtc = DateTimeOffset.UtcNow,
            LanguageCode = language,
            DurationSeconds = Math.Max(0.1, duration),
            Transcript = transcript
        };
    }

    public async Task<string?> RecognizeOnceAsync(SpeechSettings settings)
    {
        var speechConfig = BuildSpeechConfig(settings);
        using var recognizer = CreateRecognizer(settings, speechConfig);

        try
        {
            var result = await recognizer.RecognizeOnceAsync();
            if (result.Reason == ResultReason.RecognizedSpeech)
            {
                return result.Text;
            }

            if (result.Reason == ResultReason.NoMatch)
            {
                return null;
            }

            if (result.Reason == ResultReason.Canceled)
            {
                var details = CancellationDetails.FromResult(result);
                throw new InvalidOperationException($"Reconocimiento cancelado: {details.Reason} {details.ErrorDetails}".Trim());
            }

            return null;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"No se pudo ejecutar RecognizeOnceAsync: {ex.Message}", ex);
        }
    }

    public IReadOnlyList<SpeechSession> LoadSessions()
    {
        try
        {
            var filePath = GetSessionStorePath();
            if (!File.Exists(filePath))
            {
                return new List<SpeechSession>();
            }

            var json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<List<SpeechSession>>(json) ?? new List<SpeechSession>();
        }
        catch
        {
            return new List<SpeechSession>();
        }
    }

    public void SaveSession(SpeechSession session)
    {
        var sessions = LoadSessions().ToList();
        sessions.Insert(0, session);

        if (sessions.Count > 20)
        {
            sessions = sessions.Take(20).ToList();
        }

        var filePath = GetSessionStorePath();
        var parent = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(parent))
        {
            Directory.CreateDirectory(parent);
        }

        var json = JsonSerializer.Serialize(sessions, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json);
    }

    private static string GetSessionStorePath()
    {
        var baseFolder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(baseFolder, "PrototypeLauncher", "SpeechToText", "speech_sessions.json");
    }

    private static SpeechConfig BuildSpeechConfig(SpeechSettings settings)
    {
        var key = Environment.GetEnvironmentVariable("AZURE_SPEECH_KEY");
        var region = Environment.GetEnvironmentVariable("AZURE_SPEECH_REGION");

        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(region))
        {
            throw new InvalidOperationException("Faltan variables de entorno AZURE_SPEECH_KEY o AZURE_SPEECH_REGION.");
        }

        var config = SpeechConfig.FromSubscription(key, region);
        config.SpeechRecognitionLanguage = settings.LanguageCode;
        config.SetProfanity(settings.ProfanityFilter ? ProfanityOption.Masked : ProfanityOption.Raw);
        config.SetProperty(PostProcessingProperty, settings.AutoPunctuation ? "TrueText" : "Lexical");
        config.SetProperty(SilenceTimeoutProperty, (Math.Max(1, settings.SilenceTimeoutSeconds) * 1000).ToString());

        return config;
    }

    private static SpeechRecognizer CreateRecognizer(SpeechSettings settings, SpeechConfig speechConfig)
    {
        var audioConfig = AudioConfig.FromDefaultMicrophoneInput();

        if (settings.AutoDetectLanguage)
        {
            var languageConfig = AutoDetectSourceLanguageConfig.FromLanguages(SupportedLanguages);
            return new SpeechRecognizer(speechConfig, languageConfig, audioConfig);
        }

        return new SpeechRecognizer(speechConfig, audioConfig);
    }

    private void OnRecognizing(object? sender, SpeechRecognitionEventArgs e)
    {
        if (e.Result.Reason == ResultReason.RecognizingSpeech && !string.IsNullOrWhiteSpace(e.Result.Text))
        {
            PartialRecognized?.Invoke(e.Result.Text);
        }
    }

    private void OnRecognized(object? sender, SpeechRecognitionEventArgs e)
    {
        if (e.Result.Reason != ResultReason.RecognizedSpeech || string.IsNullOrWhiteSpace(e.Result.Text))
        {
            return;
        }

        if (_activeSettings?.AutoDetectLanguage == true)
        {
            try
            {
                var detected = AutoDetectSourceLanguageResult.FromResult(e.Result).Language;
                if (!string.IsNullOrWhiteSpace(detected))
                {
                    _detectedLanguage = detected;
                }
            }
            catch
            {
            }
        }

        var timestamp = DateTimeOffset.Now;
        _finalItems.Add((timestamp, e.Result.Text));
        FinalRecognized?.Invoke(e.Result.Text, timestamp);
    }

    private void OnCanceled(object? sender, SpeechRecognitionCanceledEventArgs e)
    {
        if (e.Reason == CancellationReason.Error)
        {
            ErrorRaised?.Invoke($"Azure Speech error: {e.ErrorCode} - {e.ErrorDetails}");
            return;
        }

        ErrorRaised?.Invoke("Reconocimiento cancelado por el servicio.");
    }

    private void CleanupRecognizer()
    {
        if (_recognizer is null)
        {
            return;
        }

        _recognizer.Recognizing -= OnRecognizing;
        _recognizer.Recognized -= OnRecognized;
        _recognizer.Canceled -= OnCanceled;
        _recognizer.Dispose();
        _recognizer = null;
    }

    public void Dispose()
    {
        CleanupRecognizer();
    }
}
