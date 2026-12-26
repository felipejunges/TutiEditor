using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace TutiEditor.Models;

/// <summary>
/// Faces externa e interna da parede de um lado. Cada face é a reta <c>Origem + Eixo·t</c>; os parâmetros de
/// início e fim (em metros, 0 = vértice inicial) já vêm cortados em esquadria contra as paredes vizinhas,
/// para que os cantos fechem em qualquer ângulo.
/// </summary>
public readonly record struct WallFaces(
    Point Outer, Point Inner, Vector Axis, double OuterStart, double OuterEnd, double InnerStart, double InnerEnd);

/// <summary>Geometria das paredes e dos vãos, comum à planta e à visão 3D.</summary>
public static class WallGeometry
{
    /// <summary>
    /// Vãos de um lado da área, em coordenadas ao longo da parede: as aberturas da própria área nesse lado
    /// e também as de áreas vizinhas cujo lado coincide com este (áreas encostadas).
    /// </summary>
    public static List<(double Start, double End, IWallOpening Opening)> Openings(FloorPlan? plan, Area a, int side)
    {
        var gaps = new List<(double Start, double End, IWallOpening Opening)>();
        var origin = a.Vertex(side);
        var axis = a.Direction(side);
        var len = a.SideLength(side);

        foreach (var b in plan?.Areas ?? Enumerable.Empty<Area>())
        foreach (var d in b.Openings)
        {
            if (!b.IsValidSide(d.SideIndex)) continue;
            var (ds, de) = OpeningSpan(b, d);
            if (b == a)
            {
                if (d.SideIndex == side) gaps.Add((ds, de, d));
                continue;
            }
            if (WallSpec.Overlap(a, side, b, d.SideIndex) == null) continue;

            var t0 = Polygon.Dot(WallSpec.PointOn(b, d.SideIndex, ds) - origin, axis);
            var t1 = Polygon.Dot(WallSpec.PointOn(b, d.SideIndex, de) - origin, axis);
            var gs = Math.Clamp(Math.Min(t0, t1), 0, len);
            var ge = Math.Clamp(Math.Max(t0, t1), 0, len);
            if (ge - gs > 1e-6) gaps.Add((gs, ge, d));
        }

        gaps.Sort((x, y) => x.Start.CompareTo(y.Start));
        return gaps;
    }

    public static (double Start, double End) OpeningSpan(Area a, IWallOpening d)
    {
        var len = a.SideLength(d.SideIndex);
        var width = Math.Min(d.Width, len);
        var start = Math.Clamp(d.Position, 0, Math.Max(0, len - width));
        return (start, start + width);
    }

    /// <summary>Espessura para desenhar uma abertura: a da parede, com um mínimo para os lados abertos.</summary>
    public static double OpeningDepth(FloorPlan? plan, Area a, int side) =>
        Math.Max(WallSpec.Resolve(plan, a, side).Thickness, 0.12);

    /// <summary>Início, direção e normal interna do eixo real da parede de um lado (deslocado na divisa).</summary>
    public static (Point Start, Vector Axis, Vector Inward) Line(FloorPlan? plan, Area a, int side)
    {
        var inward = a.Inward(side);
        return (a.Vertex(side) + inward * WallSpec.Resolve(plan, a, side).CenterShift, a.Direction(side), inward);
    }

    public static WallFaces Faces(FloorPlan? plan, Area a, int i)
    {
        var info = WallSpec.Resolve(plan, a, i);
        var p = a.Vertex(i);
        var u = a.Direction(i);
        var nrm = a.Inward(i);
        var len = a.SideLength(i);
        var outer = p - nrm * info.Outer;
        var inner = p + nrm * info.Inner;
        if (info.Thickness <= 0) return new WallFaces(outer, inner, u, 0, len, 0, len);

        var n = a.Count;
        var (os, @is) = Corner(plan, a, (i + n - 1) % n, outer, inner, u, info, 0);
        var (oe, ie) = Corner(plan, a, (i + 1) % n, outer, inner, u, info, len);
        return new WallFaces(outer, inner, u, os, oe, @is, ie);
    }

    /// <summary>Onde as faces de uma parede encontram as faces da parede vizinha <paramref name="j"/>.</summary>
    private static (double Outer, double Inner) Corner(FloorPlan? plan, Area a, int j, Point outer, Point inner, Vector u,
        WallInfo info, double fallback)
    {
        var other = WallSpec.Resolve(plan, a, j);
        if (other.Thickness <= 0) return (fallback, fallback);
        var pj = a.Vertex(j);
        var uj = a.Direction(j);
        var nj = a.Inward(j);
        var to = Polygon.IntersectParam(outer, u, pj - nj * other.Outer, uj);
        var ti = Polygon.IntersectParam(inner, u, pj + nj * other.Inner, uj);
        // Ângulos muito agudos gerariam pontas enormes: corta reto no vértice
        var limit = 4 * Math.Max(info.Thickness, other.Thickness) + 0.05;
        if (to is not { } o || ti is not { } t || Math.Abs(o - fallback) > limit || Math.Abs(t - fallback) > limit)
            return (fallback, fallback);
        return (o, t);
    }
}
