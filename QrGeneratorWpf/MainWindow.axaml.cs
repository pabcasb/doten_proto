using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using QrGeneratorWpf.Models;
using QrGeneratorWpf.Prototypes.SpeechToText;
using QrGeneratorWpf.Prototypes.Visor3D;
using QrGeneratorWpf.Services;

namespace QrGeneratorWpf;

public partial class MainWindow : Window
{
    private readonly ListBox _prototypeListBox;
    private readonly IReadOnlyList<PrototypeInfo> _prototypes;

    public MainWindow()
    {
        InitializeComponent();
        _prototypeListBox = this.FindControl<ListBox>("PrototypeListBox") ?? throw new InvalidOperationException("No se encontro PrototypeListBox.");
        _prototypes = PrototypeRegistry.GetAll();
        _prototypeListBox.ItemsSource = _prototypes;
        _prototypeListBox.SelectedIndex = _prototypes.Count > 0 ? 0 : -1;
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OpenPrototype_OnClick(object? sender, RoutedEventArgs e)
    {
        OpenSelectedPrototype();
    }

    private void PrototypeListBox_OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        OpenSelectedPrototype();
    }

    private void OpenSelectedPrototype()
    {
        if (_prototypeListBox.SelectedItem is not PrototypeInfo selected)
        {
            return;
        }

        switch (selected.Id)
        {
            case "qr":
                new QrWindow().Show();
                break;
            case "todo":
                new TodoWindow().Show();
                break;
            case "speech":
                new SpeechPrototypeWindow().Show();
                break;
            case "visor3d":
                new Visor3DView().Show();
                break;
        }
    }
}
