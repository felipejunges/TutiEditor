using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using TutiEditor.Services;

namespace TutiEditor.Views;

public partial class ScheduleWindow : Window
{
    public ScheduleWindow() : this([])
    {
    }

    public ScheduleWindow(IReadOnlyList<ScheduleRow> rows)
    {
        InitializeComponent();
        RowsList.ItemsSource = rows;
        EmptyText.IsVisible = rows.Count == 0;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
