using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using TutiEditor.Services;

namespace TutiEditor.Views;

public partial class ExportPdfWindow : Window
{
    private static readonly int[] Scales = [0, .. PdfExporter.StandardScales];

    public ExportPdfWindow() : this(new PdfExportOptions(PaperSize.A3, true, 0, true, true, true))
    {
    }

    public ExportPdfWindow(PdfExportOptions current)
    {
        InitializeComponent();
        PaperBox.ItemsSource = Enum.GetValues<PaperSize>();
        PaperBox.SelectedItem = current.Paper;
        OrientationBox.ItemsSource = new[] { "Paisagem", "Retrato" };
        OrientationBox.SelectedIndex = current.Landscape ? 0 : 1;
        ScaleBox.ItemsSource = Scales.Select(s => s == 0 ? "Automática" : $"1:{s}").ToArray();
        ScaleBox.SelectedIndex = Math.Max(0, Array.IndexOf(Scales, current.ScaleDenominator));
        DimensionsBox.IsChecked = current.IncludeDimensions;
        ScheduleBox.IsChecked = current.IncludeSchedule;
        FurnitureBox.IsChecked = current.IncludeFurniture;
    }

    private void OnExport(object? sender, RoutedEventArgs e) => Close(new PdfExportOptions(
        (PaperSize)(PaperBox.SelectedItem ?? PaperSize.A3),
        OrientationBox.SelectedIndex == 0,
        Scales[Math.Max(0, ScaleBox.SelectedIndex)],
        ScheduleBox.IsChecked == true,
        FurnitureBox.IsChecked == true,
        DimensionsBox.IsChecked == true));

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
