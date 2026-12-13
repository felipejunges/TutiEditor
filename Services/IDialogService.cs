using System.Collections.Generic;
using System.Threading.Tasks;

namespace TutiEditor.Services;

public record NewPlanResult(string Name, double LandWidth, double LandDepth);

public interface IDialogService
{
    Task<NewPlanResult?> AskNewPlanAsync();
    Task<string?> PickOpenFileAsync(string title, string? startFolder = null);
    Task<string?> PickSaveFileAsync(string suggestedFileName);
    Task<string?> PickSavePdfAsync(string suggestedFileName);
    Task<PdfExportOptions?> AskPdfOptionsAsync(PdfExportOptions current);
    Task ShowScheduleAsync(IReadOnlyList<ScheduleRow> rows);
    Task OpenExternallyAsync(string path);

    /// <summary>Mostra uma mensagem com botões; retorna o texto do botão escolhido (ou null se fechada).</summary>
    Task<string?> ShowChoiceAsync(string title, string message, params string[] options);

    Task ShowMessageAsync(string title, string message);
}
