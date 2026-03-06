using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using QRCoder;

namespace QrGeneratorWpf;

public partial class QrWindow : Window
{
    private byte[]? _currentPngBytes;
    private Bitmap? _currentBitmap;
    private bool _isUiReady;
    private readonly TextBox _inputTextBox;
    private readonly Image _qrImage;
    private readonly TextBlock _statusTextBlock;
    private readonly ComboBox _sizeComboBox;
    private readonly ComboBox _eccComboBox;

    public QrWindow()
    {
        InitializeComponent();

        _inputTextBox = this.FindControl<TextBox>("InputTextBox") ?? throw new InvalidOperationException("No se encontro InputTextBox.");
        _qrImage = this.FindControl<Image>("QrImage") ?? throw new InvalidOperationException("No se encontro QrImage.");
        _statusTextBlock = this.FindControl<TextBlock>("StatusTextBlock") ?? throw new InvalidOperationException("No se encontro StatusTextBlock.");
        _sizeComboBox = this.FindControl<ComboBox>("SizeComboBox") ?? throw new InvalidOperationException("No se encontro SizeComboBox.");
        _eccComboBox = this.FindControl<ComboBox>("EccComboBox") ?? throw new InvalidOperationException("No se encontro EccComboBox.");

        DragDrop.SetAllowDrop(_inputTextBox, true);
        _inputTextBox.AddHandler(DragDrop.DragOverEvent, InputTextBox_OnDragOver, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        _inputTextBox.AddHandler(DragDrop.DropEvent, InputTextBox_OnDrop, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        _isUiReady = true;
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void InputTextBox_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        GenerateQrFromInput();
    }

    private void GenerateButton_OnClick(object? sender, RoutedEventArgs e)
    {
        GenerateQrFromInput();
    }

    private void OptionChanged_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        GenerateQrFromInput();
    }

    private void InputTextBox_OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.Data.Contains(DataFormats.Text) || e.Data.Contains(DataFormats.Files))
        {
            e.DragEffects = DragDropEffects.Copy;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private async void InputTextBox_OnDrop(object? sender, DragEventArgs e)
    {
        if (e.Data.Contains(DataFormats.Files))
        {
            var files = e.Data.GetFiles();
            var firstFile = files?.OfType<IStorageFile>().FirstOrDefault();
            if (firstFile is not null)
            {
                await using var fileStream = await firstFile.OpenReadAsync();
                using var reader = new StreamReader(fileStream);
                var text = await reader.ReadToEndAsync();
                _inputTextBox.Text = text;
                _statusTextBlock.Text = $"Texto cargado desde archivo: {firstFile.Name}";
                return;
            }
        }

        if (e.Data.Contains(DataFormats.Text))
        {
            var droppedText = e.Data.GetText();
            _inputTextBox.Text = droppedText ?? string.Empty;
            _statusTextBlock.Text = "Texto soltado correctamente.";
        }
    }

    private async void SaveButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_currentPngBytes is null || _currentPngBytes.Length == 0)
        {
            _statusTextBlock.Text = "Genera primero un QR para poder guardarlo.";
            return;
        }

        if (StorageProvider is null || !StorageProvider.CanSave)
        {
            _statusTextBlock.Text = "El sistema no permite guardar archivos en este entorno.";
            return;
        }

        var result = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar QR como PNG",
            SuggestedFileName = "mi-qr",
            DefaultExtension = "png",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("PNG")
                {
                    Patterns = new[] { "*.png" }
                }
            }
        });

        if (result is null)
        {
            _statusTextBlock.Text = "Guardado cancelado.";
            return;
        }

        await using var outputStream = await result.OpenWriteAsync();
        await outputStream.WriteAsync(_currentPngBytes);
        _statusTextBlock.Text = $"QR guardado: {result.Name}";
    }

    private void GenerateQrFromInput()
    {
        if (!_isUiReady)
        {
            return;
        }

        var input = _inputTextBox.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            _currentPngBytes = null;
            _currentBitmap?.Dispose();
            _currentBitmap = null;
            _qrImage.Source = null;
            _statusTextBlock.Text = "Escribe o arrastra texto para generar el QR.";
            return;
        }

        try
        {
            var pixelsPerModule = GetSelectedSize();
            var ecc = GetSelectedEccLevel();

            using var generator = new QRCodeGenerator();
            using var qrData = generator.CreateQrCode(input, ecc);
            var pngQr = new PngByteQRCode(qrData);
            var pngBytes = pngQr.GetGraphic(pixelsPerModule);

            using var stream = new MemoryStream(pngBytes);
            var bitmap = new Bitmap(stream);

            _currentBitmap?.Dispose();
            _currentBitmap = bitmap;
            _currentPngBytes = pngBytes;

            _qrImage.Source = _currentBitmap;
            _statusTextBlock.Text = $"QR generado (tamano {pixelsPerModule}, ECC {ecc}).";
        }
        catch
        {
            _currentPngBytes = null;
            _currentBitmap?.Dispose();
            _currentBitmap = null;
            _qrImage.Source = null;
            _statusTextBlock.Text = "No se pudo generar el QR con el texto indicado.";
        }
    }

    private int GetSelectedSize()
    {
        if (_sizeComboBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var size))
        {
            return size;
        }

        return 20;
    }

    private QRCodeGenerator.ECCLevel GetSelectedEccLevel()
    {
        if (_eccComboBox.SelectedItem is not ComboBoxItem item)
        {
            return QRCodeGenerator.ECCLevel.Q;
        }

        return item.Tag?.ToString() switch
        {
            "L" => QRCodeGenerator.ECCLevel.L,
            "M" => QRCodeGenerator.ECCLevel.M,
            "H" => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.Q
        };
    }
}
