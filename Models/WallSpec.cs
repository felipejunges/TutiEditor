using System;
using System.Linq;
using Avalonia;

namespace TutiEditor.Models;

/// <summary>
/// Parede efetiva de um lado de uma área.
/// Normalmente a parede fica centrada na borda da área; na divisa do terreno fica inteira para dentro do lote.
/// </summary>
public readonly record struct WallInfo(WallType Type, double Thickness, bool External, bool OnBoundary, bool Custom)
{
    /// <summary>Distância da borda da área até a face interna da parede.</summary>
    public double Inner => OnBoundary ? Thickness : Thickness / 2;

    /// <summary>Distância da borda da área até a face externa da parede.</summary>
    public double Outer => OnBoundary ? 0 : Thickness / 2;

    /// <summary>Deslocamento do eixo da parede, a partir da borda, para dentro da área.</summary>
    public double CenterShift => (Inner - Outer) / 2;

    public string Describe()
    {
        if (Type == WallType.Aberto) return "sem parede";
        var kind = Type == WallType.Muro ? "muro" : External ? "externa" : "interna";
        return $"{kind} {Thickness:0.00} m{(Custom ? " (própria)" : "")}{(OnBoundary ? " · na divisa" : "")}";
    }
}

public static class WallSpec
{
    public const double DefaultExternal = 0.20;
    public const double DefaultInternal = 0.15;
    public const double DefaultFence = 0.15;
    public const double DefaultWallHeight = 2.80;
    public const double DefaultFenceHeight = 2.00;

    /// <summary>Distância máxima entre bordas para considerar que duas áreas dividem a parede.</summary>
    public const double SharedTolerance = 0.08;

    /// <summary>Distância máxima da borda da área até a divisa do terreno para considerá-la "na divisa".</summary>
    public const double BoundaryTolerance = 0.02;

    /// <summary>Desvio angular máximo (seno) para considerar dois lados paralelos.</summary>
    public const double ParallelTolerance = 0.02;

    /// <summary>Área que faz parte da edificação: tem pelo menos uma parede.</summary>
    public static bool IsBuilding(Area a) => a.Sides.Any(s => s.Type == WallType.Parede);

    public static WallInfo Resolve(FloorPlan? plan, Area a, int side)
    {
        if (!a.IsValidSide(side)) return new WallInfo(WallType.Aberto, 0, false, false, false);
        var s = a.Sides[side];
        var type = s.Type;
        var boundary = plan != null && OnLandBoundary(plan, a, side);
        if (type == WallType.Aberto) return new WallInfo(type, 0, false, boundary, false);

        var external = type == WallType.Parede && !IsShared(plan, a, side);
        var custom = s.Thickness;
        var thickness = custom ?? type switch
        {
            WallType.Muro => plan?.FenceThickness ?? DefaultFence,
            _ => external ? plan?.ExternalWallThickness ?? DefaultExternal : plan?.InternalWallThickness ?? DefaultInternal
        };
        return new WallInfo(type, Math.Max(0, thickness), external, boundary, custom != null);
    }

    /// <summary>O lado inteiro está sobre uma das divisas do terreno.</summary>
    private static bool OnLandBoundary(FloorPlan plan, Area a, int side)
    {
        var (p, q) = a.Edge(side);
        bool Near(double v1, double v2, double target) =>
            Math.Abs(v1 - target) <= BoundaryTolerance && Math.Abs(v2 - target) <= BoundaryTolerance;
        return Near(p.X, q.X, 0) || Near(p.Y, q.Y, 0) || Near(p.X, q.X, plan.LandWidth) || Near(p.Y, q.Y, plan.LandDepth);
    }

    /// <summary>
    /// Trecho (em metros a partir do início do lado <paramref name="side"/> de <paramref name="a"/>) em que o lado
    /// <paramref name="otherSide"/> de <paramref name="b"/> coincide com ele: paralelo e sobre a mesma reta.
    /// </summary>
    public static (double From, double To)? Overlap(Area a, int side, Area b, int otherSide)
    {
        var (p0, _) = a.Edge(side);
        var u = a.Direction(side);
        var (q0, q1) = b.Edge(otherSide);
        var v = b.Direction(otherSide);
        if (Math.Abs(Polygon.Cross(u, v)) > ParallelTolerance) return null;
        if (Math.Abs(Polygon.Cross(u, q0 - p0)) > SharedTolerance || Math.Abs(Polygon.Cross(u, q1 - p0)) > SharedTolerance)
            return null;
        var t0 = Polygon.Dot(q0 - p0, u);
        var t1 = Polygon.Dot(q1 - p0, u);
        var from = Math.Max(0, Math.Min(t0, t1));
        var to = Math.Min(a.SideLength(side), Math.Max(t0, t1));
        return to > from ? (from, to) : null;
    }

    /// <summary>
    /// Parede interna: pelo menos metade dela encosta num lado de outra área da edificação.
    /// </summary>
    private static bool IsShared(FloorPlan? plan, Area a, int side)
    {
        if (plan == null) return false;
        var covered = 0.0;
        foreach (var b in plan.Areas)
        {
            if (b == a || b.Count < 3 || !IsBuilding(b)) continue;
            for (var j = 0; j < b.Count; j++)
                if (Overlap(a, side, b, j) is { } o) covered += o.To - o.From;
        }
        return covered >= 0.5 * a.SideLength(side);
    }

    /// <summary>Ponto do lado a <paramref name="t"/> metros do início.</summary>
    public static Point PointOn(Area a, int side, double t) => a.Vertex(side) + a.Direction(side) * t;
}
