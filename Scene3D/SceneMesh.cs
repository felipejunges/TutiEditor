using System;
using System.Collections.Generic;
using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Vector = Avalonia.Vector;

namespace TutiEditor.Scene3D;

/// <summary>Sistema local no plano da planta: origem e dois eixos perpendiculares (metros).</summary>
public readonly record struct Frame(Point Origin, Vector U, Vector V)
{
    /// <summary>Ponto no espaço: X e Z são o X e o Y da planta; Y é a altura.</summary>
    public Vector3 At(double u, double v, double height) => SceneMesh.At(Origin + U * u + V * v, height);
}

/// <summary>
/// Triângulos e linhas da cena. Cada vértice tem posição, normal e cor (10 floats); normal zero = sem iluminação.
/// </summary>
public class SceneMesh
{
    public const int FloatsPerVertex = 10;

    public List<float> Solid { get; } = new();
    public List<float> Lines { get; } = new();
    public List<float> Transparent { get; } = new();

    private static readonly Color EdgeColor = Color.Parse("#546067");

    public static Vector3 At(Point p, double height) => new((float)p.X, (float)height, (float)p.Y);

    private static void Add(List<float> target, Vector3 p, Vector3 n, Color c)
    {
        target.Add(p.X); target.Add(p.Y); target.Add(p.Z);
        target.Add(n.X); target.Add(n.Y); target.Add(n.Z);
        target.Add(c.R / 255f); target.Add(c.G / 255f); target.Add(c.B / 255f); target.Add(c.A / 255f);
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
    {
        var target = color.A < 255 ? Transparent : Solid;
        Add(target, a, normal, color);
        Add(target, b, normal, color);
        Add(target, c, normal, color);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color)
    {
        Triangle(a, b, c, normal, color);
        Triangle(a, c, d, normal, color);
    }

    public void Line(Vector3 a, Vector3 b)
    {
        Add(Lines, a, Vector3.Zero, EdgeColor);
        Add(Lines, b, Vector3.Zero, EdgeColor);
    }

    /// <summary>Caixa alinhada ao sistema local; os limites podem vir em qualquer ordem.</summary>
    public void Box(Frame f, double u0, double u1, double v0, double v1, double y0, double y1, Color color, bool edges = true) =>
        Frustum(f, (u0, u1, v0, v1), (u0, u1, v0, v1), y0, y1, color, color, edges);

    /// <summary>Tronco: base e topo retangulares, que podem ter tamanhos diferentes.</summary>
    public void Frustum(Frame f, (double U0, double U1, double V0, double V1) bottom, (double U0, double U1, double V0, double V1) top,
        double y0, double y1, Color sides, Color cap, bool edges = true)
    {
        Vector3[] b = [f.At(bottom.U0, bottom.V0, y0), f.At(bottom.U1, bottom.V0, y0), f.At(bottom.U1, bottom.V1, y0), f.At(bottom.U0, bottom.V1, y0)];
        Vector3[] t = [f.At(top.U0, top.V0, y1), f.At(top.U1, top.V0, y1), f.At(top.U1, top.V1, y1), f.At(top.U0, top.V1, y1)];
        var center = (b[0] + b[2] + t[0] + t[2]) / 4;

        Face(b[0], b[1], b[2], b[3], center, sides);
        Face(t[0], t[1], t[2], t[3], center, cap);
        for (var i = 0; i < 4; i++)
        {
            var j = (i + 1) % 4;
            Face(b[i], b[j], t[j], t[i], center, sides);
            if (!edges) continue;
            Line(b[i], b[j]);
            Line(t[i], t[j]);
            Line(b[i], t[i]);
        }
    }

    /// <summary>Quadrilátero com a normal apontando para longe de <paramref name="center"/>.</summary>
    private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center, Color color)
    {
        var n = Vector3.Cross(c - a, d - b);
        if (n.LengthSquared() < 1e-12f) return;
        n = Vector3.Normalize(n);
        if (Vector3.Dot(n, (a + b + c + d) / 4 - center) < 0) n = -n;
        Quad(a, b, c, d, n, color);
    }

    /// <summary>Cilindro (ou cone, com <paramref name="topScale"/> menor que 1) de base elíptica.</summary>
    public void Cylinder(Frame f, double cu, double cv, double ru, double rv, double y0, double y1, Color color, double topScale = 1,
        bool edges = true)
    {
        const int n = 24;
        var bottomCenter = f.At(cu, cv, y0);
        var topCenter = f.At(cu, cv, y1);
        for (var i = 0; i < n; i++)
        {
            var (a0, a1) = (2 * Math.PI * i / n, 2 * Math.PI * (i + 1) / n);
            Vector3 P(double a, double k, double y) => f.At(cu + Math.Cos(a) * ru * k, cv + Math.Sin(a) * rv * k, y);
            var (b0, b1, t0, t1) = (P(a0, 1, y0), P(a1, 1, y0), P(a0, topScale, y1), P(a1, topScale, y1));
            Face(b0, b1, t1, t0, (bottomCenter + topCenter) / 2, color);
            Triangle(topCenter, t0, t1, Vector3.UnitY, color);
            Triangle(bottomCenter, b0, b1, -Vector3.UnitY, color);
            if (edges) Line(t0, t1);
        }
    }

    public void Ellipsoid(Frame f, double cu, double cv, double cy, double ru, double rv, double ry, Color color)
    {
        const int rings = 10, sectors = 18;
        var center = f.At(cu, cv, cy);
        Vector3 P(int ring, int sector)
        {
            var (phi, theta) = (Math.PI * ring / rings, 2 * Math.PI * sector / sectors);
            return f.At(cu + Math.Sin(phi) * Math.Cos(theta) * ru, cv + Math.Sin(phi) * Math.Sin(theta) * rv, cy + Math.Cos(phi) * ry);
        }
        for (var i = 0; i < rings; i++)
        for (var j = 0; j < sectors; j++)
            Face(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), center, color);
    }

    /// <summary>Placa horizontal com a forma do polígono (pode ser côncavo): topo em <paramref name="y1"/> e bordas até <paramref name="y0"/>.</summary>
    public void Slab(IReadOnlyList<Point> points, double y0, double y1, Color color)
    {
        foreach (var (a, b, c) in Triangulate(points))
            Triangle(At(a, y1), At(b, y1), At(c, y1), Vector3.UnitY, color);

        var clockwise = Models.Polygon.SignedArea(points) >= 0;
        for (var i = 0; i < points.Count; i++)
        {
            var (p, q) = (points[i], points[(i + 1) % points.Count]);
            Vector d = q - p;
            if (d.Length < 1e-9) continue;
            var outward = (clockwise ? new Vector(d.Y, -d.X) : new Vector(-d.Y, d.X)) / d.Length;
            Quad(At(p, y0), At(q, y0), At(q, y1), At(p, y1), new Vector3((float)outward.X, 0, (float)outward.Y), color);
        }
    }

    /// <summary>Divide um polígono simples em triângulos, cortando "orelhas".</summary>
    public static List<(Point A, Point B, Point C)> Triangulate(IReadOnlyList<Point> points)
    {
        var result = new List<(Point, Point, Point)>();
        var rest = new List<Point>(points);
        var sign = Models.Polygon.SignedArea(points) >= 0 ? 1 : -1;
        while (rest.Count > 3)
        {
            var cut = false;
            for (var i = 0; i < rest.Count && !cut; i++)
            {
                var (a, b, c) = (rest[(i + rest.Count - 1) % rest.Count], rest[i], rest[(i + 1) % rest.Count]);
                var turn = Models.Polygon.Cross(b - a, c - b) * sign;
                if (turn < -1e-12) continue;
                var clear = true;
                // Vértice alinhado (turn = 0) sai sem gerar triângulo
                if (turn > 1e-12)
                {
                    foreach (var p in rest)
                        if (p != a && p != b && p != c && InTriangle(p, a, b, c, sign)) { clear = false; break; }
                    if (clear) result.Add((a, b, c));
                }
                if (!clear) continue;
                rest.RemoveAt(i);
                cut = true;
            }
            // Polígono que se cruza: não há orelha válida, fica com o que já foi coberto
            if (!cut) return result;
        }
        if (rest.Count == 3) result.Add((rest[0], rest[1], rest[2]));
        return result;
    }

    private static bool InTriangle(Point p, Point a, Point b, Point c, int sign) =>
        Models.Polygon.Cross(b - a, p - a) * sign >= -1e-12 &&
        Models.Polygon.Cross(c - b, p - b) * sign >= -1e-12 &&
        Models.Polygon.Cross(a - c, p - c) * sign >= -1e-12;
}
