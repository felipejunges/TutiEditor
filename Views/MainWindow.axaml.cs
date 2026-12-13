using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using TutiEditor.ViewModels;

namespace TutiEditor.Views;

public partial class MainWindow : Window
{
    private bool _allowClose;

    /// <summary>Arquivo passado na linha de comando, aberto ao iniciar.</summary>
    public string? StartupFile { get; init; }

    public MainWindow()
    {
        InitializeComponent();
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (ViewModel is not { } vm) return;

        if (StartupFile != null && File.Exists(StartupFile))
            await vm.LoadFromFileAsync(StartupFile);
        else
            // Ao iniciar, já pede o tamanho do terreno para um novo projeto.
            vm.NewPlanCommand.Execute(null);
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_allowClose || ViewModel is not { IsDirty: true } vm) return;

        e.Cancel = true;
        if (await vm.ConfirmDiscardAsync())
        {
            _allowClose = true;
            Close();
        }
    }

    private void OnExit(object? sender, RoutedEventArgs e) => Close();
    private void OnFit(object? sender, RoutedEventArgs e) => Canvas.FitToView();
    private void OnZoomIn(object? sender, RoutedEventArgs e) => Canvas.ZoomBy(1.25);
    private void OnZoomOut(object? sender, RoutedEventArgs e) => Canvas.ZoomBy(1 / 1.25);
}
