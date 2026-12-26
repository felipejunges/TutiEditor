using System;
using Avalonia;
using Avalonia.Media;
using TutiEditor.Models;

namespace TutiEditor.Controls;

/// <summary>Textura dos pisos, em metros. As peças têm tamanho real e são alinhadas ao canto da área.</summary>
public static class FloorPattern
{
    private const double PlankWidth = 0.15, PlankLength = 1.2;
    private const double PaverLength = 0.2, PaverWidth = 0.1;
    private const double GrassCell = 0.35, CementCell = 0.3;

    /// <summary>Menor medida da textura (m): abaixo de alguns pixels ela viraria um borrão e não é desenhada.</summary>
    public static double CellSize(FloorType type) => type switch
    {
        FloorType.Madeira => PlankWidth,
        FloorType.Ceramica => 0.45,
        FloorType.Porcelanato => 0.8,
        FloorType.Intertravado => PaverWidth,
        FloorType.Grama => GrassCell,
        _ => CementCell
    };

    /// <summary>
    /// Linhas da textura que cobrem <paramref name="view"/> (parte visível de <paramref name="bounds"/>, a caixa da área),
    /// já convertidas por <paramref name="map"/>. Quem chama recorta na forma da área.
    /// </summary>
    public static Geometry? Build(FloorType type, Rect bounds, Rect view, Func<Point, Point> map)
    {
        if (type == FloorType.Liso || view.Width <= 0 || view.Height <= 0) return null;
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();

        // Coordenadas locais: a partir do canto superior esquerdo da área
        var (x0, y0) = (view.X - bounds.X, view.Y - bounds.Y);
        var (x1, y1) = (x0 + view.Width, y0 + view.Height);

        void Line(double ax, double ay, double bx, double by)
        {
            ctx.BeginFigure(map(new Point(bounds.X + ax, bounds.Y + ay)), false);
            ctx.LineTo(map(new Point(bounds.X + bx, bounds.Y + by)));
            ctx.EndFigure(false);
        }

        switch (type)
        {
            case FloorType.Madeira when bounds.Height > bounds.Width:
                // Tábuas ao longo da maior dimensão do cômodo
                Courses(y0, y1, x0, x1, PlankLength, PlankWidth, 3, (a, b, c, d) => Line(b, a, d, c));
                break;
            case FloorType.Madeira:
                Courses(x0, x1, y0, y1, PlankLength, PlankWidth, 3, Line);
                break;
            case FloorType.Intertravado:
                Courses(x0, x1, y0, y1, PaverLength, PaverWidth, 2, Line);
                break;
            case FloorType.Ceramica or FloorType.Porcelanato:
            {
                var size = CellSize(type);
                for (var i = First(x0, size); i * size <= x1; i++) Line(i * size, y0, i * size, y1);
                for (var i = First(y0, size); i * size <= y1; i++) Line(x0, i * size, x1, i * size);
                break;
            }
            case FloorType.Cimentado:
                Scatter(CementCell, (x, y, n) =>
                {
                    // Grãos: traços curtos em direções variadas
                    var angle = n * Math.PI;
                    Line(x, y, x + 0.025 * Math.Cos(angle), y + 0.025 * Math.Sin(angle));
                });
                break;
            case FloorType.Grama:
                Scatter(GrassCell, (x, y, _) =>
                {
                    Line(x, y, x - 0.04, y - 0.07);
                    Line(x, y, x, y - 0.1);
                    Line(x, y, x + 0.04, y - 0.07);
                });
                break;
        }
        return geometry;

        void Scatter(double cell, Action<double, double, double> mark)
        {
            for (var i = First(x0, cell); i * cell <= x1; i++)
            for (var j = First(y0, cell); j * cell <= y1; j++)
                mark((i + Noise(i, j)) * cell, (j + Noise(j + 57, i)) * cell, Noise(i + 13, j + 31));
        }
    }

    private static int First(double from, double cell) => (int)Math.Floor(from / cell);

    /// <summary>Fiadas de peças ao longo de u, com as juntas de topo deslocadas 1/<paramref name="stagger"/> a cada fiada.</summary>
    private static void Courses(double u0, double u1, double v0, double v1, double length, double width, int stagger,
        Action<double, double, double, double> line)
    {
        for (var row = First(v0, width); row * width <= v1; row++)
        {
            var v = row * width;
            line(u0, v, u1, v);
            var shift = (row % stagger + stagger) % stagger * length / stagger;
            for (var i = First(u0 - shift, length); i * length + shift <= u1; i++)
                line(i * length + shift, v, i * length + shift, v + width);
        }
    }

    /// <summary>Valor fixo entre 0 e 1 para cada célula: a textura não muda a cada redesenho.</summary>
    private static double Noise(int i, int j)
    {
        var v = Math.Sin(i * 12.9898 + j * 78.233) * 43758.5453;
        return v - Math.Floor(v);
    }
}
