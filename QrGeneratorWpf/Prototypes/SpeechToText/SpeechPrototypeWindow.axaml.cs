using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;

namespace QrGeneratorWpf.Prototypes.SpeechToText;

public partial class SpeechPrototypeWindow : Window
{
    private readonly SpeechTranscriptionService _speechService;
    private readonly ObservableCollection<SpeechSession> _history;
    private readonly ListBox _historyListBox;
    private readonly ComboBox _languageComboBox;
    private readonly CheckBox _autoDetectCheckBox;
    private readonly CheckBox _profanityFilterCheckBox;
    private readonly CheckBox _showTimestampsCheckBox;
    private readonly CheckBox _punctuationCheckBox;
    private readonly TextBox _silenceTimeoutTextBox;
    private readonly TextBlock _statusTextBlock;
    private readonly TextBlock _finalTranscriptTextBlock;
    private readonly TextBlock _partialTranscriptTextBlock;

    private readonly StringBuilder _finalTranscriptBuilder = new();
    private string _latestPartialText = string.Empty;
    private RecordingMode _mode = RecordingMode.None;
    private DateTimeOffset _activeStart;

    public SpeechPrototypeWindow()
    {
        InitializeComponent();

        _speechService = new SpeechTranscriptionService();
        _speechService.PartialRecognized += OnPartialRecognized;
        _speechService.FinalRecognized += OnFinalRecognized;
        _speechService.ErrorRaised += OnServiceError;

        _historyListBox = this.FindControl<ListBox>("HistoryListBox") ?? throw new InvalidOperationException("No se encontro HistoryListBox.");
        _languageComboBox = this.FindControl<ComboBox>("LanguageComboBox") ?? throw new InvalidOperationException("No se encontro LanguageComboBox.");
        _autoDetectCheckBox = this.FindControl<CheckBox>("AutoDetectCheckBox") ?? throw new InvalidOperationException("No se encontro AutoDetectCheckBox.");
        _profanityFilterCheckBox = this.FindControl<CheckBox>("ProfanityFilterCheckBox") ?? throw new InvalidOperationException("No se encontro ProfanityFilterCheckBox.");
        _showTimestampsCheckBox = this.FindControl<CheckBox>("ShowTimestampsCheckBox") ?? throw new InvalidOperationException("No se encontro ShowTimestampsCheckBox.");
        _punctuationCheckBox = this.FindControl<CheckBox>("PunctuationCheckBox") ?? throw new InvalidOperationException("No se encontro PunctuationCheckBox.");
        _silenceTimeoutTextBox = this.FindControl<TextBox>("SilenceTimeoutTextBox") ?? throw new InvalidOperationException("No se encontro SilenceTimeoutTextBox.");
        _statusTextBlock = this.FindControl<TextBlock>("StatusTextBlock") ?? throw new InvalidOperationException("No se encontro StatusTextBlock.");
        _finalTranscriptTextBlock = this.FindControl<TextBlock>("FinalTranscriptTextBlock") ?? throw new InvalidOperationException("No se encontro FinalTranscriptTextBlock.");
        _partialTranscriptTextBlock = this.FindControl<TextBlock>("PartialTranscriptTextBlock") ?? throw new InvalidOperationException("No se encontro PartialTranscriptTextBlock.");

        _history = new ObservableCollection<SpeechSession>(_speechService.LoadSessions());
        _historyListBox.ItemsSource = _history;
        _statusTextBlock.Text = "Ready. Configura idioma y empieza a grabar.";
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private async void StartRecording_OnClick(object? sender, RoutedEventArgs e)
    {
        await StartRecognitionAsync(RecordingMode.Manual);
    }

    private async void StopRecording_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_mode != RecordingMode.Manual)
        {
            SetStatus("No hay grabacion manual activa.");
            return;
        }

        await StopRecognitionAsync();
    }

    private async void StartRealtime_OnClick(object? sender, RoutedEventArgs e)
    {
        await StartRecognitionAsync(RecordingMode.RealTime);
    }

    private async void StopRealtime_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_mode != RecordingMode.RealTime)
        {
            SetStatus("No hay reconocimiento en tiempo real activo.");
            return;
        }

        await StopRecognitionAsync();
    }

    private async Task StartRecognitionAsync(RecordingMode mode)
    {
        if (_speechService.IsRunning)
        {
            SetStatus("Ya hay un reconocimiento activo. Detenlo antes de iniciar otro.");
            return;
        }

        try
        {
            var settings = ReadSettingsFromUi();
            if (_mode == RecordingMode.None)
            {
                ClearTranscript();
            }

            await _speechService.StartContinuousRecognitionAsync(settings);
            _activeStart = DateTimeOffset.UtcNow;
            _mode = mode;
            SetStatus(mode == RecordingMode.Manual
                ? "Grabacion manual iniciada. Pulsa Stop Recording para finalizar."
                : "Modo tiempo real iniciado. Se mostraran parciales y finales.");
        }
        catch (Exception ex)
        {
            SetStatus(ToFriendlyError(ex.Message));
        }
    }

    private async Task StopRecognitionAsync()
    {
        try
        {
            var session = await _speechService.StopContinuousRecognitionAsync();
            var runtime = DateTimeOffset.UtcNow - _activeStart;

            if (session is null)
            {
                if (_mode == RecordingMode.Manual)
                {
                    var oneShot = await TryRecognizeOnceFallbackAsync();
                    if (!string.IsNullOrWhiteSpace(oneShot))
                    {
                        AppendFinalLine(oneShot, DateTimeOffset.Now);
                        SaveSession(new SpeechSession
                        {
                            CreatedAtUtc = DateTimeOffset.UtcNow,
                            LanguageCode = GetLanguageCode(),
                            DurationSeconds = Math.Max(0.1, runtime.TotalSeconds),
                            Transcript = oneShot
                        });
                        SetStatus("Grabacion finalizada (RecognizeOnce fallback aplicado).");
                    }
                    else
                    {
                        SetStatus("No se detecto audio util. Verifica microfono/permisos.");
                    }
                }
                else
                {
                    SetStatus("Reconocimiento detenido sin resultados finales.");
                }
            }
            else
            {
                SaveSession(session);
                SetStatus($"Sesion guardada. Duracion {session.DurationSeconds:F1}s.");
            }
        }
        catch (Exception ex)
        {
            SetStatus(ToFriendlyError(ex.Message));
        }
        finally
        {
            _mode = RecordingMode.None;
            _latestPartialText = string.Empty;
            _partialTranscriptTextBlock.Text = string.Empty;
        }
    }

    private async Task<string?> TryRecognizeOnceFallbackAsync()
    {
        try
        {
            return await _speechService.RecognizeOnceAsync(ReadSettingsFromUi());
        }
        catch
        {
            return null;
        }
    }

    private async void Copy_OnClick(object? sender, RoutedEventArgs e)
    {
        var text = _finalTranscriptTextBlock.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            SetStatus("No hay texto final para copiar.");
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is null)
        {
            SetStatus("No se pudo acceder al portapapeles.");
            return;
        }

        await topLevel.Clipboard.SetTextAsync(text);
        SetStatus("Texto copiado al portapapeles.");
    }

    private async void Export_OnClick(object? sender, RoutedEventArgs e)
    {
        var text = _finalTranscriptTextBlock.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            SetStatus("No hay texto final para exportar.");
            return;
        }

        if (StorageProvider is null || !StorageProvider.CanSave)
        {
            SetStatus("El sistema no permite guardar archivos en este entorno.");
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export transcription to TXT",
            SuggestedFileName = "speech-transcription",
            DefaultExtension = "txt",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Text")
                {
                    Patterns = new[] { "*.txt" }
                }
            }
        });

        if (file is null)
        {
            SetStatus("Exportacion cancelada.");
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(text);
        SetStatus($"Transcripcion exportada: {file.Name}");
    }

    private void Clear_OnClick(object? sender, RoutedEventArgs e)
    {
        ClearTranscript();
        SetStatus("Transcripcion limpiada.");
    }

    private void HistoryListBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_historyListBox.SelectedItem is not SpeechSession selected)
        {
            return;
        }

        _finalTranscriptTextBlock.Text = selected.Transcript;
        _partialTranscriptTextBlock.Text = string.Empty;
        SetStatus($"Sesion {selected.DisplayTime} cargada en visor.");
    }

    private void OnPartialRecognized(string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _latestPartialText = text;
            _partialTranscriptTextBlock.Text = text;
        });
    }

    private void OnFinalRecognized(string text, DateTimeOffset at)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AppendFinalLine(text, at);
            _latestPartialText = string.Empty;
            _partialTranscriptTextBlock.Text = string.Empty;
        });
    }

    private void OnServiceError(string message)
    {
        Dispatcher.UIThread.Post(() => SetStatus(ToFriendlyError(message)));
    }

    private void AppendFinalLine(string text, DateTimeOffset at)
    {
        var line = _showTimestampsCheckBox.IsChecked == true
            ? $"[{at:HH:mm:ss}] {text}"
            : text;

        if (_finalTranscriptBuilder.Length > 0)
        {
            _finalTranscriptBuilder.AppendLine();
        }

        _finalTranscriptBuilder.Append(line);
        _finalTranscriptTextBlock.Text = _finalTranscriptBuilder.ToString();
    }

    private void SaveSession(SpeechSession session)
    {
        _speechService.SaveSession(session);

        _history.Insert(0, session);
        while (_history.Count > 20)
        {
            _history.RemoveAt(_history.Count - 1);
        }
    }

    private void SetStatus(string message)
    {
        _statusTextBlock.Text = message;
    }

    private void ClearTranscript()
    {
        _finalTranscriptBuilder.Clear();
        _latestPartialText = string.Empty;
        _finalTranscriptTextBlock.Text = string.Empty;
        _partialTranscriptTextBlock.Text = string.Empty;
    }

    private SpeechSettings ReadSettingsFromUi()
    {
        var silence = 3;
        _ = int.TryParse(_silenceTimeoutTextBox.Text, out silence);
        silence = Math.Clamp(silence, 1, 30);
        _silenceTimeoutTextBox.Text = silence.ToString();

        return new SpeechSettings
        {
            LanguageCode = GetLanguageCode(),
            AutoDetectLanguage = _autoDetectCheckBox.IsChecked == true,
            ProfanityFilter = _profanityFilterCheckBox.IsChecked == true,
            AutoPunctuation = _punctuationCheckBox.IsChecked == true,
            ShowTimestamps = _showTimestampsCheckBox.IsChecked == true,
            SilenceTimeoutSeconds = silence
        };
    }

    private string GetLanguageCode()
    {
        if (_languageComboBox.SelectedItem is ComboBoxItem selected)
        {
            return selected.Tag?.ToString() ?? "es-ES";
        }

        return "es-ES";
    }

    private static string ToFriendlyError(string raw)
    {
        if (raw.Contains("AZURE_SPEECH_KEY", StringComparison.OrdinalIgnoreCase) || raw.Contains("AZURE_SPEECH_REGION", StringComparison.OrdinalIgnoreCase))
        {
            return "Configura AZURE_SPEECH_KEY y AZURE_SPEECH_REGION en variables de entorno.";
        }

        if (raw.Contains("microphone", StringComparison.OrdinalIgnoreCase) || raw.Contains("audio", StringComparison.OrdinalIgnoreCase))
        {
            return "No se pudo acceder al microfono. Revisa permisos del sistema.";
        }

        if (raw.Contains("connection", StringComparison.OrdinalIgnoreCase) || raw.Contains("network", StringComparison.OrdinalIgnoreCase))
        {
            return "No se pudo conectar con Azure Speech. Revisa red y region.";
        }

        return raw;
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_speechService.IsRunning)
        {
            await _speechService.StopContinuousRecognitionAsync();
        }

        _speechService.Dispose();
        base.OnClosing(e);
    }

    private enum RecordingMode
    {
        None,
        Manual,
        RealTime
    }
}
