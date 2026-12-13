using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace TutiEditor.Models;

/// <summary>Rotinas de geometria plana para polígonos simples (convexos ou côncavos). Medidas em metros.</summary>
public static class Polygon
{
    public static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;
    public static double Dot(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;

    /// <summary>
    /// Área com sinal (fórmula de Gauss). Com o eixo Y para baixo, como na tela, positiva quando os vértices
    /// estão no sentido horário.
    /// </summary>
    public static double SignedArea(IReadOnlyList<Point> pts)
    {
        var sum = 0.0;
        for (var i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            var q = pts[(i + 1) % pts.Count];
            sum += p.X * q.Y - q.X * p.Y;
        }
        return sum / 2;
    }

    public static double Perimeter(IReadOnlyList<Point> pts)
    {
        var sum = 0.0;
        for (var i = 0; i < pts.Count; i++) sum += Distance(pts[i], pts[(i + 1) % pts.Count]);
        return sum;
    }

    public static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Ponto dentro do polígono (regra par-ímpar).</summary>
    public static bool Contains(IReadOnlyList<Point> pts, Point p)
    {
        var inside = false;
        for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
        {
            var a = pts[i];
            var b = pts[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    public static double DistanceToSegment(Point p, Point a, Point b)
    {
        var ab = b - a;
        var len2 = Dot(ab, ab);
        var t = len2 <= 0 ? 0 : Math.Clamp(Dot(p - a, ab) / len2, 0, 1);
        return Distance(p, a + ab * t);
    }

    public static double DistanceToBoundary(IReadOnlyList<Point> pts, Point p)
    {
        var best = double.PositiveInfinity;
        for (var i = 0; i < pts.Count; i++)
            best = Math.Min(best, DistanceToSegment(p, pts[i], pts[(i + 1) % pts.Count]));
        return best;
    }

    /// <summary>
    /// Interseção das retas a + u·t e b + v·s; devolve o parâmetro t ao longo da primeira,
    /// ou null se forem paralelas.
    /// </summary>
    public static double? IntersectParam(Point a, Vector u, Point b, Vector v)
    {
        var den = Cross(u, v);
        if (Math.Abs(den) < 1e-9) return null;
        return Cross(b - a, v) / den;
    }

    /// <summary>
    /// Maior círculo inscrito (aproximado por buscas em grades cada vez mais finas). O centro é também o
    /// melhor ponto para o rótulo, inclusive em polígonos côncavos, onde o centroide pode cair fora.
    /// </summary>
    public static (Point Center, double Radius) InscribedCircle(IReadOnlyList<Point> pts)
    {
        if (pts.Count < 3) return (pts.Count > 0 ? pts[0] : default, 0);
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X);
        double minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);

        var best = new Point((minX + maxX) / 2, (minY + maxY) / 2);
        var bestD = Contains(pts, best) ? DistanceToBoundary(pts, best) : -1;

        const int n = 16;
        double cx = best.X, cy = best.Y, hw = (maxX - minX) / 2, hh = (maxY - minY) / 2;
        for (var iter = 0; iter < 5; iter++)
        {
            for (var i = 0; i <= n; i++)
            for (var j = 0; j <= n; j++)
            {
                var p = new Point(cx - hw + 2 * hw * i / n, cy - hh + 2 * hh * j / n);
                if (!Contains(pts, p)) continue;
                var d = DistanceToBoundary(pts, p);
                if (d > bestD) (best, bestD) = (p, d);
            }
            (cx, cy) = (best.X, best.Y);
            hw = Math.Max(hw * 4 / n, 1e-4);
            hh = Math.Max(hh * 4 / n, 1e-4);
        }
        return (best, Math.Max(0, bestD));
    }
}
