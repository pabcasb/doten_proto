using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace QrGeneratorWpf;

public enum TodoPriority
{
    Baja,
    Media,
    Alta
}

public enum TodoStatus
{
    Pendiente,
    EnProgreso,
    Completada
}

public sealed class TodoItem : INotifyPropertyChanged
{
    private static readonly IBrush PriorityHighBrush = new SolidColorBrush(Color.Parse("#D0342C"));
    private static readonly IBrush PriorityMediumBrush = new SolidColorBrush(Color.Parse("#1F6FEB"));
    private static readonly IBrush PriorityLowBrush = new SolidColorBrush(Color.Parse("#1E8E3E"));
    private static readonly IBrush StatusDoneBrush = new SolidColorBrush(Color.Parse("#2E7D32"));
    private static readonly IBrush StatusPendingBrush = new SolidColorBrush(Color.Parse("#70757A"));
    private static readonly IBrush StatusInProgressBrush = new SolidColorBrush(Color.Parse("#D9A300"));
    private static readonly IBrush LightTextBrush = Brushes.White;
    private static readonly IBrush DarkTextBrush = Brushes.Black;

    private string _title = string.Empty;
    private TodoPriority _priority = TodoPriority.Media;
    private TodoStatus _status = TodoStatus.Pendiente;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title
    {
        get => _title;
        set
        {
            if (_title == value)
            {
                return;
            }

            _title = value;
            OnPropertyChanged();
        }
    }

    public TodoPriority Priority
    {
        get => _priority;
        set
        {
            if (_priority == value)
            {
                return;
            }

            _priority = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PriorityBrush));
        }
    }

    public TodoStatus Status
    {
        get => _status;
        set
        {
            if (_status == value)
            {
                return;
            }

            _status = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusBrush));
            OnPropertyChanged(nameof(StatusTextBrush));
        }
    }

    public IBrush PriorityBrush => Priority switch
    {
        TodoPriority.Alta => PriorityHighBrush,
        TodoPriority.Baja => PriorityLowBrush,
        _ => PriorityMediumBrush
    };

    public IBrush StatusBrush => Status switch
    {
        TodoStatus.Completada => StatusDoneBrush,
        TodoStatus.EnProgreso => StatusInProgressBrush,
        _ => StatusPendingBrush
    };

    public IBrush StatusTextBrush => Status == TodoStatus.EnProgreso ? DarkTextBrush : LightTextBrush;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
