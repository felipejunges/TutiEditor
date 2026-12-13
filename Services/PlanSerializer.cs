using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using TutiEditor.Models;

namespace TutiEditor.Services;

public static class PlanSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task SaveAsync(FloorPlan plan, string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        // Grava em arquivo temporário e depois substitui, para não corromper o arquivo em caso de falha.
        var tmp = path + ".tmp";
        await using (var stream = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(stream, plan, Options);
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static async Task<FloorPlan> LoadAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        var plan = await JsonSerializer.DeserializeAsync<FloorPlan>(stream, Options)
                   ?? throw new InvalidDataException("O arquivo não contém uma planta válida.");
        if (plan.Version < FloorPlan.CurrentVersion)
            throw new InvalidDataException(
                "Este arquivo é de uma versão anterior do editor (áreas só retangulares) e não pode mais ser aberto.");
        if (plan.Version > FloorPlan.CurrentVersion)
            throw new InvalidDataException("Este arquivo foi salvo por uma versão mais nova do editor.");
        if (plan.Areas.Any(a => a.Sides is not { Count: >= 3 }))
            throw new InvalidDataException("O arquivo tem uma área com menos de três vértices.");
        if (plan.LandWidth <= 0 || plan.LandDepth <= 0)
            throw new InvalidDataException("O tamanho do terreno no arquivo é inválido.");
        return plan;
    }
}
