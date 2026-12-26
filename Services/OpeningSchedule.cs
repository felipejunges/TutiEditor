using System;
using System.Collections.Generic;
using System.Linq;
using TutiEditor.Models;

namespace TutiEditor.Services;

/// <summary>Linha do quadro de esquadrias.</summary>
public record ScheduleRow(string Code, string Kind, string Type, double Width, double Height, double? Sill, int Quantity, string Locations)
{
    public string WidthText => Width.ToString("0.00");
    public string HeightText => Height.ToString("0.00");
    public string SillText => Sill?.ToString("0.00") ?? "—";
}

/// <summary>
/// Quadro de esquadrias: agrupa portas, portões e janelas com as mesmas características sob um mesmo código
/// (P1, P2… para portas; PT1, PT2… para portões; J1, J2… para janelas), numerados na ordem em que aparecem no projeto.
/// </summary>
public class OpeningSchedule
{
    public IReadOnlyList<ScheduleRow> Rows { get; }
    private readonly Dictionary<IWallOpening, string> _codes;

    private OpeningSchedule(IReadOnlyList<ScheduleRow> rows, Dictionary<IWallOpening, string> codes)
    {
        Rows = rows;
        _codes = codes;
    }

    public string? CodeOf(IWallOpening opening) => _codes.GetValueOrDefault(opening);

    public static OpeningSchedule Build(FloorPlan plan)
    {
        var codes = new Dictionary<IWallOpening, string>();
        var rows = new List<ScheduleRow>();

        // Portas: mesmo tipo e vão (largura × altura)
        var doorGroups = plan.Areas
            .SelectMany(a => a.Doors.Select(d => (Area: a, Door: d)))
            .GroupBy(x => (x.Door.Type, W: Math.Round(x.Door.Width, 2), H: Math.Round(x.Door.Height, 2)));
        var n = 1;
        foreach (var g in doorGroups)
        {
            var code = $"P{n++}";
            foreach (var x in g) codes[x.Door] = code;
            rows.Add(new ScheduleRow(code, "Porta", Door.ScheduleLabel(g.Key.Type), g.Key.W, g.Key.H, null, g.Count(),
                string.Join(", ", g.Select(x => x.Area.Name).Distinct())));
        }

        // Portões: mesmo tipo e vão
        var gateGroups = plan.Areas
            .SelectMany(a => a.Gates.Select(p => (Area: a, Gate: p)))
            .GroupBy(x => (x.Gate.Type, W: Math.Round(x.Gate.Width, 2), H: Math.Round(x.Gate.Height, 2)));
        n = 1;
        foreach (var g in gateGroups)
        {
            var code = $"PT{n++}";
            foreach (var x in g) codes[x.Gate] = code;
            rows.Add(new ScheduleRow(code, "Portão", $"Portão {Gate.TypeLabel(g.Key.Type)}", g.Key.W, g.Key.H, null, g.Count(),
                string.Join(", ", g.Select(x => x.Area.Name).Distinct())));
        }

        // Janelas: mesmo tipo, vão e peitoril
        var windowGroups = plan.Areas
            .SelectMany(a => a.Windows.Select(w => (Area: a, Window: w)))
            .GroupBy(x => (x.Window.Type, W: Math.Round(x.Window.Width, 2), H: Math.Round(x.Window.Height, 2),
                S: Math.Round(x.Window.SillHeight, 2)));
        n = 1;
        foreach (var g in windowGroups)
        {
            var code = $"J{n++}";
            foreach (var x in g) codes[x.Window] = code;
            var type = WallWindow.TypeLabel(g.Key.Type);
            rows.Add(new ScheduleRow(code, "Janela", char.ToUpper(type[0]) + type[1..], g.Key.W, g.Key.H, g.Key.S, g.Count(),
                string.Join(", ", g.Select(x => x.Area.Name).Distinct())));
        }

        return new OpeningSchedule(rows, codes);
    }
}
