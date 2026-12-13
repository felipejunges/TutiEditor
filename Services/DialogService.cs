using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using TutiEditor.Views;

namespace TutiEditor.Services;

public class DialogService(Window owner) : IDialogService
{
    private static readonly FilePickerFileType JsonType = new("Planta baixa (JSON)")
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"]
    };

    public Task<NewPlanResult?> AskNewPlanAsync() =>
        new NewPlanWindow().ShowDialog<NewPlanResult?>(owner);

    public async Task<string?> PickOpenFileAsync(string title, string? startFolder = null)
    {
        IStorageFolder? start = null;
        if (startFolder != null && Directory.Exists(startFolder))
            start = await owner.StorageProvider.TryGetFolderFromPathAsync(startFolder);

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [JsonType, FilePickerFileTypes.All],
            SuggestedStartLocation = start
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }

    public async Task<string?> PickSaveFileAsync(string suggestedFileName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Salvar planta",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "json",
            FileTypeChoices = [JsonType],
            ShowOverwritePrompt = true
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickSavePdfAsync(string suggestedFileName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar PDF",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "pdf",
            FileTypeChoices = [FilePickerFileTypes.Pdf],
            ShowOverwritePrompt = true
        });
        return file?.TryGetLocalPath();
    }

    public Task<PdfExportOptions?> AskPdfOptionsAsync(PdfExportOptions current) =>
        new ExportPdfWindow(current).ShowDialog<PdfExportOptions?>(owner);

    public Task ShowScheduleAsync(IReadOnlyList<ScheduleRow> rows) =>
        new ScheduleWindow(rows).ShowDialog(owner);

    public async Task OpenExternallyAsync(string path) =>
        await owner.Launcher.LaunchFileInfoAsync(new FileInfo(path));

    public async Task<string?> ShowChoiceAsync(string title, string message, params string[] options)
    {
        string? result = null;
        var dialog = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };
        for (var i = 0; i < options.Length; i++)
        {
            var text = options[i];
            var button = new Button { Content = text, IsDefault = i == 0, MinWidth = 80 };
            if (i == 0) button.Classes.Add("accent");
            button.Click += (_, _) =>
            {
                result = text;
                dialog.Close();
            };
            buttons.Children.Add(button);
        }

        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(20),
            Spacing = 20,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                buttons
            }
        };

        await dialog.ShowDialog(owner);
        return result;
    }

    public Task ShowMessageAsync(string title, string message) => ShowChoiceAsync(title, message, "OK");
}
