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
    private View3DWindow? _view3D;

    /// <summary>Abre a visão 3D (uma só). Ela fica aberta ao lado da planta e acompanha as alterações.</summary>
    private void OnShow3D(object? sender, RoutedEventArgs e)
    {
        if (_view3D == null)
        {
            _view3D = new View3DWindow { DataContext = DataContext };
            _view3D.Closed += (_, _) => _view3D = null;
            _view3D.Show(this);
        }
        else
        {
            if (_view3D.WindowState == WindowState.Minimized) _view3D.WindowState = WindowState.Normal;
            _view3D.Activate();
        }
    }

    private void OnFit(object? sender, RoutedEventArgs e) => Canvas.FitToView();
    private void OnZoomIn(object? sender, RoutedEventArgs e) => Canvas.ZoomBy(1.25);
    private void OnZoomOut(object? sender, RoutedEventArgs e) => Canvas.ZoomBy(1 / 1.25);
}
