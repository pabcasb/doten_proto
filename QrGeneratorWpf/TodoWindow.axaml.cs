using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace QrGeneratorWpf;

public partial class TodoWindow : Window
{
    private readonly ObservableCollection<TodoItem> _todos = new();
    private readonly ListBox _todoListBox;
    private readonly TextBox _newTaskTextBox;
    private readonly ComboBox _newPriorityComboBox;
    private readonly ComboBox _editStatusComboBox;
    private readonly ComboBox _editPriorityComboBox;
    private readonly TextBox _editTitleTextBox;
    private readonly TextBlock _todoStatusTextBlock;

    public TodoWindow()
    {
        InitializeComponent();

        _todoListBox = this.FindControl<ListBox>("TodoListBox") ?? throw new InvalidOperationException("No se encontro TodoListBox.");
        _newTaskTextBox = this.FindControl<TextBox>("NewTaskTextBox") ?? throw new InvalidOperationException("No se encontro NewTaskTextBox.");
        _newPriorityComboBox = this.FindControl<ComboBox>("NewPriorityComboBox") ?? throw new InvalidOperationException("No se encontro NewPriorityComboBox.");
        _editStatusComboBox = this.FindControl<ComboBox>("EditStatusComboBox") ?? throw new InvalidOperationException("No se encontro EditStatusComboBox.");
        _editPriorityComboBox = this.FindControl<ComboBox>("EditPriorityComboBox") ?? throw new InvalidOperationException("No se encontro EditPriorityComboBox.");
        _editTitleTextBox = this.FindControl<TextBox>("EditTitleTextBox") ?? throw new InvalidOperationException("No se encontro EditTitleTextBox.");
        _todoStatusTextBlock = this.FindControl<TextBlock>("TodoStatusTextBlock") ?? throw new InvalidOperationException("No se encontro TodoStatusTextBlock.");

        _todoListBox.ItemsSource = _todos;
        LoadTodos();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void AddTask_OnClick(object? sender, RoutedEventArgs e)
    {
        var title = (_newTaskTextBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            _todoStatusTextBlock.Text = "Escribe un titulo para la tarea.";
            return;
        }

        var item = new TodoItem
        {
            Title = title,
            Priority = ParsePriority(_newPriorityComboBox.SelectedItem, TodoPriority.Media),
            Status = TodoStatus.Pendiente
        };

        _todos.Add(item);
        _todoListBox.SelectedItem = item;
        _newTaskTextBox.Text = string.Empty;
        SaveTodos();
        _todoStatusTextBlock.Text = "Tarea agregada.";
    }

    private void TodoListBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_todoListBox.SelectedItem is not TodoItem selected)
        {
            return;
        }

        SelectComboByTag(_editPriorityComboBox, selected.Priority.ToString());
        SelectComboByTag(_editStatusComboBox, selected.Status.ToString());
        _editTitleTextBox.Text = selected.Title;
    }

    private void MoveUp_OnClick(object? sender, RoutedEventArgs e)
    {
        var index = _todoListBox.SelectedIndex;
        if (index <= 0)
        {
            return;
        }

        _todos.Move(index, index - 1);
        _todoListBox.SelectedIndex = index - 1;
        SaveTodos();
        _todoStatusTextBlock.Text = "Tarea movida arriba.";
    }

    private void MoveDown_OnClick(object? sender, RoutedEventArgs e)
    {
        var index = _todoListBox.SelectedIndex;
        if (index < 0 || index >= _todos.Count - 1)
        {
            return;
        }

        _todos.Move(index, index + 1);
        _todoListBox.SelectedIndex = index + 1;
        SaveTodos();
        _todoStatusTextBlock.Text = "Tarea movida abajo.";
    }

    private void ApplyChanges_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_todoListBox.SelectedItem is not TodoItem selected)
        {
            _todoStatusTextBlock.Text = "Selecciona una tarea para editarla.";
            return;
        }

        var editedTitle = (_editTitleTextBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(editedTitle))
        {
            _todoStatusTextBlock.Text = "El titulo editado no puede estar vacio.";
            return;
        }

        selected.Title = editedTitle;
        selected.Priority = ParsePriority(_editPriorityComboBox.SelectedItem, selected.Priority);
        selected.Status = ParseStatus(_editStatusComboBox.SelectedItem, selected.Status);
        SaveTodos();
        _todoStatusTextBlock.Text = "Cambios aplicados.";

        var index = _todoListBox.SelectedIndex;
        _todoListBox.SelectedIndex = -1;
        _todoListBox.SelectedIndex = index;
    }

    private void DeleteTask_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_todoListBox.SelectedItem is not TodoItem selected)
        {
            _todoStatusTextBlock.Text = "Selecciona una tarea para borrarla.";
            return;
        }

        _todos.Remove(selected);
        SaveTodos();
        _todoStatusTextBlock.Text = "Tarea borrada.";
    }

    private void LoadTodos()
    {
        _todos.Clear();
        foreach (var item in TodoStorage.Load())
        {
            if (string.IsNullOrWhiteSpace(item.Title))
            {
                continue;
            }

            _todos.Add(item);
        }

        if (_todos.Any())
        {
            _todoListBox.SelectedIndex = 0;
            _todoStatusTextBlock.Text = "Tareas cargadas desde disco.";
            return;
        }

        _todoStatusTextBlock.Text = "No hay tareas guardadas todavia.";
    }

    private void SaveTodos()
    {
        TodoStorage.Save(_todos);
    }

    private static TodoPriority ParsePriority(object? selectedItem, TodoPriority fallback)
    {
        if (selectedItem is ComboBoxItem item && Enum.TryParse<TodoPriority>(item.Tag?.ToString(), out var value))
        {
            return value;
        }

        return fallback;
    }

    private static TodoStatus ParseStatus(object? selectedItem, TodoStatus fallback)
    {
        if (selectedItem is ComboBoxItem item && Enum.TryParse<TodoStatus>(item.Tag?.ToString(), out var value))
        {
            return value;
        }

        return fallback;
    }

    private static void SelectComboByTag(ComboBox comboBox, string tagValue)
    {
        foreach (var comboItem in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(comboItem.Tag?.ToString(), tagValue, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = comboItem;
                return;
            }
        }
    }
}
