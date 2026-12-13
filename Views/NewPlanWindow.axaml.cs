using Avalonia.Controls;
using Avalonia.Interactivity;
using TutiEditor.Services;

namespace TutiEditor.Views;

public partial class NewPlanWindow : Window
{
    public NewPlanWindow()
    {
        InitializeComponent();
        WidthBox.ValueChanged += (_, _) => UpdateArea();
        DepthBox.ValueChanged += (_, _) => UpdateArea();
        UpdateArea();
        Opened += (_, _) => NameBox.Focus();
    }

    private void UpdateArea() =>
        AreaText.Text = $"Área do terreno: {(WidthBox.Value ?? 0) * (DepthBox.Value ?? 0):0.00} m²";

    private void OnCreate(object? sender, RoutedEventArgs e)
    {
        var w = (double)(WidthBox.Value ?? 0);
        var d = (double)(DepthBox.Value ?? 0);
        if (w <= 0 || d <= 0) return;
        Close(new NewPlanResult(NameBox.Text ?? "", w, d));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
