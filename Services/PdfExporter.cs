using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;
using Avalonia.Skia.Helpers;
using TutiEditor.Controls;
using TutiEditor.Models;
using SkiaSharp;

namespace TutiEditor.Services;

public enum PaperSize { A4, A3, A2, A1 }

public record PdfExportOptions(
    PaperSize Paper,
    bool Landscape,
    int ScaleDenominator, // 0 = automática
    bool IncludeSchedule,
    bool IncludeFurniture,
    bool IncludeDimensions);

public class PdfExportException(string message) : Exception(message);

/// <summary>
/// Gera a folha em PDF (vetorial): planta em escala, cotas, quadro de esquadrias, indicação do Norte,
/// escala gráfica e carimbo. Unidades de desenho em pontos (1/72").
/// </summary>
public static class PdfExporter
{
    private const double Mm = 72 / 25.4;

    public static readonly int[] StandardScales = [20, 25, 50, 75, 100, 125, 200, 250, 500, 1000];

    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#263238"));
    private static readonly IBrush LabelInk = new SolidColorBrush(Color.Parse("#78909C"));
    private static readonly Typeface Regular = new(FontFamily.Default);
    private static readonly Typeface Bold = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    // Espaço em volta do terreno para cotas, rótulos e escala gráfica
    private const double PadLeft = 32 * Mm, PadTop = 32 * Mm, PadRight = 8 * Mm, PadBottom = 22 * Mm;

    private const double StampWidth = 175 * Mm;
    private const double StampHeight = 50 * Mm;
    private const double RowHeight = 5.5 * Mm;

    private static (double W, double H) PaperPoints(PaperSize p, bool landscape)
    {
        var (w, h) = p switch
        {
            PaperSize.A4 => (210, 297),
            PaperSize.A3 => (297, 420),
            PaperSize.A2 => (420, 594),
            _ => (594, 841)
        };
        return landscape ? (h * Mm, w * Mm) : (w * Mm, h * Mm);
    }

    /// <summary>Exporta e retorna a escala usada (denominador).</summary>
    public static async Task<int> ExportAsync(FloorPlan plan, PdfExportOptions options, string path)
    {
        var (pw, ph) = PaperPoints(options.Paper, options.Landscape);

        // Margens (NBR 10068): 25 mm à esquerda; 10 mm (A1/A2) ou 7 mm (A3/A4) nas demais
        var m = options.Paper is PaperSize.A4 or PaperSize.A3 ? 7 * Mm : 10 * Mm;
        var inner = new Rect(25 * Mm, m, pw - 25 * Mm - m, ph - 2 * m);

        var schedule = OpeningSchedule.Build(plan);
        var tableHeight = options.IncludeSchedule && schedule.Rows.Count > 0 ? (schedule.Rows.Count + 2) * RowHeight : 0;
        var stampWidth = Math.Min(StampWidth, inner.Width);

        // Duas disposições possíveis; fica a que permite a maior escala.
        // A) coluna à direita (Norte, quadro, carimbo)   B) faixa inferior (quadro e carimbo)
        var colRegion = new Rect(inner.Left, inner.Top, inner.Width - stampWidth - 5 * Mm, inner.Height);
        var colFits = tableHeight + StampHeight + 30 * Mm <= inner.Height && colRegion.Width > 40 * Mm;

        var tableBeside = inner.Width >= stampWidth * 2 + 5 * Mm;
        var stripHeight = tableBeside ? Math.Max(StampHeight, tableHeight) : StampHeight + (tableHeight > 0 ? tableHeight + 3 * Mm : 0);
        var stripRegion = new Rect(inner.Left, inner.Top, inner.Width, inner.Height - stripHeight - 5 * Mm);

        double MaxUnitsPerMeter(Rect r) => Math.Min(
            (r.Width - PadLeft - PadRight) / plan.LandWidth,
            (r.Height - PadTop - PadBottom) / plan.LandDepth);

        var colK = colFits ? MaxUnitsPerMeter(colRegion) : 0;
        var stripK = stripRegion.Height > 40 * Mm ? MaxUnitsPerMeter(stripRegion) : 0;
        var useColumn = colK >= stripK;
        var maxK = Math.Max(colK, stripK);
        var region = useColumn ? colRegion : stripRegion;

        static double K(int denominator) => 1000.0 / denominator * Mm; // pontos por metro

        int scale;
        if (options.ScaleDenominator > 0)
        {
            scale = options.ScaleDenominator;
            if (K(scale) > maxK)
                throw new PdfExportException(
                    $"A planta não cabe numa folha {options.Paper} {(options.Landscape ? "paisagem" : "retrato")} na escala 1:{scale}. " +
                    $"Use uma folha maior, outra orientação ou uma escala menor (a maior possível é 1:{StandardScales.FirstOrDefault(s => K(s) <= maxK, 0)}).");
        }
        else
        {
            scale = StandardScales.FirstOrDefault(s => K(s) <= maxK);
            if (scale == 0)
                throw new PdfExportException("A planta não cabe nesta folha mesmo na escala 1:1000. Use uma folha maior.");
        }
        var k = K(scale);

        // Centraliza o desenho na região
        var contentW = plan.LandWidth * k + PadLeft + PadRight;
        var contentH = plan.LandDepth * k + PadTop + PadBottom;
        var origin = new Point(
            region.Left + (region.Width - contentW) / 2 + PadLeft,
            region.Top + (region.Height - contentH) / 2 + PadTop);

        using var stream = File.Create(path);
        using var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata
        {
            Title = plan.Name,
            Subject = "Planta baixa",
            Creator = "Editor de Planta Baixa",
            // Mantém 72: o RenderAsync escala o desenho por 72/RasterDpi
            RasterDpi = 72
        });
        var skCanvas = document.BeginPage((float)pw, (float)ph);
        var sheet = new SheetControl(c =>
        {
            c.FillRectangle(Brushes.White, new Rect(0, 0, pw, ph));
            c.DrawRectangle(null, new Pen(Ink, 1.2), inner);

            // Planta
            var canvas = new FloorPlanCanvas { Plan = plan, ShowGrid = false };
            using (c.PushClip(region))
                canvas.RenderForExport(c, k, origin, options.IncludeFurniture, options.IncludeDimensions);

            // Título e escala gráfica sob o desenho
            var below = new Point(origin.X, origin.Y + plan.LandDepth * k + 12 * Mm);
            var title = Text($"PLANTA BAIXA  —  ESCALA 1:{scale}", 9, Bold);
            c.DrawText(title, new Point(below.X, below.Y - title.Height - 6));
            FloorPlanCanvas.DrawScaleBar(c, new Point(below.X, below.Y + 2), k,
                FloorPlanCanvas.NiceSegment(12 * Mm / k), 5, 6.5, null);

            // Norte, quadro e carimbo
            var stamp = new Rect(inner.Right - stampWidth, inner.Bottom - StampHeight, stampWidth, StampHeight);
            if (useColumn)
            {
                var north = new Point(stamp.Center.X, inner.Top + 15 * Mm);
                FloorPlanCanvas.DrawNorthArrow(c, north, 7 * Mm, plan.NorthAngle);
                if (tableHeight > 0)
                    DrawSchedule(c, schedule, new Rect(stamp.Left, stamp.Top - tableHeight - 5 * Mm, stampWidth, tableHeight));
            }
            else
            {
                FloorPlanCanvas.DrawNorthArrow(c, new Point(region.Right - 12 * Mm, region.Top + 14 * Mm), 7 * Mm, plan.NorthAngle);
                if (tableHeight > 0)
                {
                    var tableRect = tableBeside
                        ? new Rect(inner.Left + 3 * Mm, inner.Bottom - tableHeight - 3 * Mm, Math.Min(StampWidth, inner.Width - stampWidth - 8 * Mm), tableHeight)
                        : new Rect(stamp.Left, stamp.Top - tableHeight - 3 * Mm, stampWidth, tableHeight);
                    DrawSchedule(c, schedule, tableRect);
                }
            }
            DrawStamp(c, plan, stamp, scale);
        }) { Width = pw, Height = ph };
        sheet.Measure(new Size(pw, ph));
        sheet.Arrange(new Rect(0, 0, pw, ph));
        await DrawingContextHelper.RenderAsync(skCanvas, sheet);
        document.EndPage();
        document.Close();
        return scale;
    }

    /// <summary>Controle fora da tela cujo desenho é a folha inteira; renderizado direto no canvas do PDF.</summary>
    private sealed class SheetControl(Action<DrawingContext> draw) : Control
    {
        public override void Render(DrawingContext context) => draw(context);
    }

    private static FormattedText Text(string text, double size, Typeface? face = null, IBrush? brush = null, double maxWidth = 0)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face ?? Regular, size, brush ?? Ink);
        if (maxWidth > 0)
        {
            ft.MaxTextWidth = maxWidth;
            ft.MaxLineCount = 1;
            ft.Trimming = TextTrimming.CharacterEllipsis;
        }
        return ft;
    }

    /// <summary>Campo do carimbo: rótulo pequeno em cima e valor embaixo.</summary>
    private static void Field(DrawingContext c, Rect cell, string label, string value, double valueSize = 8, bool bold = false)
    {
        var pen = new Pen(Ink, 0.6);
        c.DrawRectangle(null, pen, cell);
        c.DrawText(Text(label, 5.5, null, LabelInk), new Point(cell.Left + 1.5 * Mm, cell.Top + 0.8 * Mm));
        var v = Text(value, valueSize, bold ? Bold : Regular, null, cell.Width - 3 * Mm);
        c.DrawText(v, new Point(cell.Left + 1.5 * Mm, cell.Bottom - v.Height - 0.8 * Mm));
    }

    private static void DrawStamp(DrawingContext c, FloorPlan plan, Rect r, int scale)
    {
        c.FillRectangle(Brushes.White, r);
        c.DrawRectangle(null, new Pen(Ink, 1.2), r);
        var rowH = r.Height / 6;
        var y = r.Top;
        Field(c, new Rect(r.Left, y, r.Width, rowH * 1.2), "PROJETO", plan.Name, 11, bold: true); y += rowH * 1.2;
        Field(c, new Rect(r.Left, y, r.Width, rowH * 0.95), "ENDEREÇO", plan.Address); y += rowH * 0.95;
        Field(c, new Rect(r.Left, y, r.Width, rowH * 0.95), "PROPRIETÁRIO", plan.Owner); y += rowH * 0.95;
        var author = string.IsNullOrWhiteSpace(plan.AuthorRegistration) ? plan.Author : $"{plan.Author}  —  {plan.AuthorRegistration}";
        Field(c, new Rect(r.Left, y, r.Width, rowH * 0.95), "RESPONSÁVEL TÉCNICO", author); y += rowH * 0.95;
        Field(c, new Rect(r.Left, y, r.Width, rowH * 0.95), "CONTEÚDO", "Planta baixa, quadro de esquadrias"); y += rowH * 0.95;

        var h = r.Bottom - y;
        var w = r.Width / 4;
        Field(c, new Rect(r.Left, y, w, h), "ESCALA", $"1:{scale}", 9, true);
        Field(c, new Rect(r.Left + w, y, w, h), "DATA", DateTime.Now.ToString("dd/MM/yyyy"), 9);
        Field(c, new Rect(r.Left + 2 * w, y, w, h), "ÁREA ÚTIL", $"{plan.UsefulArea.ToString("0.00", CultureInfo.CurrentCulture)} m²", 9);
        Field(c, new Rect(r.Left + 3 * w, y, w, h), "FOLHA", "01/01", 9, true);
    }

    private static void DrawSchedule(DrawingContext c, OpeningSchedule schedule, Rect r)
    {
        // Larguras relativas das colunas
        (string Header, double Weight)[] cols =
            [("CÓD.", 12), ("TIPO", 34), ("LARG.", 15), ("ALT.", 15), ("PEITORIL", 18), ("QTD.", 11), ("AMBIENTES", 70)];
        var total = cols.Sum(x => x.Weight);
        var widths = cols.Select(x => x.Weight / total * r.Width).ToArray();

        var pen = new Pen(Ink, 0.6);
        c.FillRectangle(Brushes.White, r);
        c.DrawRectangle(null, new Pen(Ink, 1), r);

        var title = Text("QUADRO DE ESQUADRIAS", 7.5, Bold);
        c.DrawText(title, new Point(r.Left + (r.Width - title.Width) / 2, r.Top + (RowHeight - title.Height) / 2));
        var y = r.Top + RowHeight;
        c.DrawLine(pen, new Point(r.Left, y), new Point(r.Right, y));

        void Row(string[] cells, bool header)
        {
            var x = r.Left;
            for (var i = 0; i < cells.Length; i++)
            {
                var ft = Text(cells[i], header ? 5.8 : 6.8, header ? Bold : Regular, header ? LabelInk : Ink, widths[i] - 2 * Mm);
                var tx = i == cells.Length - 1 ? x + 1 * Mm : x + (widths[i] - ft.Width) / 2;
                c.DrawText(ft, new Point(tx, y + (RowHeight - ft.Height) / 2));
                x += widths[i];
                if (i < cells.Length - 1) c.DrawLine(pen, new Point(x, y), new Point(x, y + RowHeight));
            }
            y += RowHeight;
            c.DrawLine(pen, new Point(r.Left, y), new Point(r.Right, y));
        }

        Row(cols.Select(x => x.Header).ToArray(), true);
        foreach (var row in schedule.Rows)
            Row([row.Code, row.Type, row.WidthText, row.HeightText, row.SillText, row.Quantity.ToString(), row.Locations], false);
    }
}
