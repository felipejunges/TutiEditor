using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TutiEditor.Views;

public partial class View3DWindow : Window
{
    public View3DWindow()
    {
        InitializeComponent();
        View.Failed += ShowError;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // Sem OpenGL o controle simplesmente não desenha nada: avisa em vez de deixar a janela vazia
        DispatcherTimer.RunOnce(() =>
        {
            if (!View.IsReady && !ErrorText.IsVisible) ShowError("o OpenGL não está disponível.");
        }, TimeSpan.FromSeconds(3));
    }

    private void ShowError(string reason)
    {
        ErrorText.Text = $"Não foi possível mostrar a visão 3D: {reason}\nVerifique se o driver da placa de vídeo está instalado e atualizado.";
        ErrorText.IsVisible = true;
        View.IsVisible = false;
    }

    private void OnPerspective(object? sender, RoutedEventArgs e) => View.ShowPerspective();
    private void OnTop(object? sender, RoutedEventArgs e) => View.ShowTop();
}
