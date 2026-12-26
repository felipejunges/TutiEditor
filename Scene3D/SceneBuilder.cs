using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Avalonia.Media;
using TutiEditor.Models;

namespace TutiEditor.Scene3D;

/// <summary>Monta a cena 3D a partir da planta: terreno, pisos, paredes com vãos, esquadrias e objetos. Sem telhado.</summary>
public static class SceneBuilder
{
    private const double FloorTop = 0.03;
    private const double LeafThickness = 0.04;

    private static readonly Color Land = Color.Parse("#C5DDB0");
    private static readonly Color Wall = Color.Parse("#F7F3EC");
    private static readonly Color WallCut = Color.Parse("#4A555B");
    private static readonly Color Fence = Color.Parse("#D3C2B6");
    private static readonly Color FenceCut = Color.Parse("#8D6E63");
    private static readonly Color Wood = Color.Parse("#A9774F");
    private static readonly Color Metal = Color.Parse("#8D9BA3");
    private static readonly Color WindowFrame = Color.Parse("#78909C");
    private static readonly Color Glass = Color.Parse("#6681C9F2");

    public static SceneMesh Build(FloorPlan plan, bool furniture = true)
    {
        var mesh = new SceneMesh();
        mesh.Slab([new(0, 0), new(plan.LandWidth, 0), new(plan.LandWidth, plan.LandDepth), new(0, plan.LandDepth)], -0.15, 0, Land);

        var areas = plan.Areas.Where(a => a.Count >= 3).ToList();
        for (var i = 0; i < areas.Count; i++)
        {
            // Cada piso um pouco acima do anterior: onde duas áreas se sobrepõem, vale a de cima, como na planta
            var color = Color.TryParse(areas[i].Color, out var c) ? c : Colors.White;
            mesh.Slab(areas[i].Points, 0, FloorTop + i * 0.002, color);
        }

        foreach (var a in areas)
        {
            for (var side = 0; side < a.Count; side++) AddWall(mesh, plan, a, side);
            foreach (var o in a.Openings.Where(o => a.IsValidSide(o.SideIndex))) AddOpening(mesh, plan, a, o);
        }

        if (furniture)
            foreach (var f in plan.Furniture)
                FurnitureMesh.Add(mesh, f, FloorTop + SurfaceUnder(plan, f));
        return mesh;
    }

    /// <summary>Altura do móvel que serve de apoio a um objeto de mesa (notebook, monitor…), ou 0 se estiver no chão.</summary>
    private static double SurfaceUnder(FloorPlan plan, FurnitureItem item)
    {
        if (item.Type is not (FurnitureType.Notebook or FurnitureType.Monitor or FurnitureType.Computador or FurnitureType.Impressora))
            return 0;
        var center = new Avalonia.Point(item.X + item.Width / 2, item.Y + item.Height / 2);
        return plan.Furniture
            .Where(f => f.Type is FurnitureType.Mesa or FurnitureType.MesaRedonda or FurnitureType.Escrivaninha or FurnitureType.Balcao
                or FurnitureType.CriadoMudo or FurnitureType.Tv or FurnitureType.PiaCozinha)
            .Where(f => FurnitureMesh.Covers(f, center))
            .Select(f => FurnitureCatalog.Get(f.Type).Height)
            .DefaultIfEmpty(0).Max();
    }

    #region Paredes

    private static double HeightOf(FloorPlan plan, WallType type) => type == WallType.Muro ? plan.FenceHeight : plan.WallHeight;

    private static (double Bottom, double Top) VerticalSpan(IWallOpening o) => o switch
    {
        WallWindow w => (w.SillHeight, w.SillHeight + w.Height),
        Door d => (0, d.Height),
        Gate g => (0, g.Height),
        Passage p => (0, p.Height),
        _ => (0, 0)
    };

    /// <summary>
    /// Parede dividida em trechos nos limites dos vãos. Em cada trecho sobram as partes cheias (peitoril, verga ou a
    /// parede inteira); só as faces que ficam à vista são geradas.
    /// </summary>
    private static void AddWall(SceneMesh mesh, FloorPlan plan, Area a, int side)
    {
        var info = WallSpec.Resolve(plan, a, side);
        var len = a.SideLength(side);
        if (info.Thickness <= 0 || len < 1e-6) return;

        var height = HeightOf(plan, info.Type);
        var (color, cut) = info.Type == WallType.Muro ? (Fence, FenceCut) : (Wall, WallCut);
        var faces = WallGeometry.Faces(plan, a, side);
        var gaps = WallGeometry.Openings(plan, a, side);

        var cuts = gaps.SelectMany(g => new[] { g.Start, g.End }).Append(0).Append(len).Order().ToList();
        for (var i = cuts.Count - 1; i > 0; i--)
            if (cuts[i] - cuts[i - 1] < 1e-6) cuts.RemoveAt(i);
        var count = cuts.Count - 1;
        if (count < 1) return;

        var solids = new List<(double Y0, double Y1)>[count];
        for (var i = 0; i < count; i++)
        {
            var mid = (cuts[i] + cuts[i + 1]) / 2;
            List<(double, double)> column = [(0, height)];
            foreach (var g in gaps.Where(g => g.Start < mid && g.End > mid)) column = Subtract(column, VerticalSpan(g.Opening));
            solids[i] = column;
        }

        Vector3 Outer(int i, double y) => SceneMesh.At(faces.Outer + faces.Axis *
            (i == 0 ? faces.OuterStart : i == count ? faces.OuterEnd : cuts[i]), y);
        Vector3 Inner(int i, double y) => SceneMesh.At(faces.Inner + faces.Axis *
            (i == 0 ? faces.InnerStart : i == count ? faces.InnerEnd : cuts[i]), y);

        var axis = SceneMesh.At(new Avalonia.Point(faces.Axis.X, faces.Axis.Y), 0);
        var normal = a.Inward(side);
        var inward = SceneMesh.At(new Avalonia.Point(normal.X, normal.Y), 0);

        for (var i = 0; i < count; i++)
        foreach (var (y0, y1) in solids[i])
        {
            var j = i + 1;
            mesh.Quad(Outer(i, y0), Outer(j, y0), Outer(j, y1), Outer(i, y1), -inward, color);
            mesh.Quad(Inner(i, y0), Inner(j, y0), Inner(j, y1), Inner(i, y1), inward, color);

            // O topo da parede fica escuro, como o corte na planta
            var full = y1 >= height - 1e-6;
            mesh.Quad(Outer(i, y1), Outer(j, y1), Inner(j, y1), Inner(i, y1), Vector3.UnitY, full ? cut : color);
            if (!full) Contour(y1);
            if (y0 > 1e-6)
            {
                mesh.Quad(Outer(i, y0), Outer(j, y0), Inner(j, y0), Inner(i, y0), -Vector3.UnitY, color);
                Contour(y0);
            }

            End(i, i > 0 ? solids[i - 1] : [], -axis);
            End(j, j < count ? solids[j] : [], axis);

            void Contour(double y)
            {
                mesh.Line(Outer(i, y), Outer(j, y));
                mesh.Line(Inner(i, y), Inner(j, y));
            }

            // Lateral do trecho, onde o vizinho não a encobre
            void End(int at, List<(double Y0, double Y1)> neighbor, Vector3 direction)
            {
                List<(double, double)> visible = [(y0, y1)];
                foreach (var n in neighbor) visible = Subtract(visible, n);
                foreach (var (e0, e1) in visible)
                {
                    mesh.Quad(Outer(at, e0), Inner(at, e0), Inner(at, e1), Outer(at, e1), direction, color);
                    mesh.Line(Outer(at, e0), Outer(at, e1));
                    mesh.Line(Inner(at, e0), Inner(at, e1));
                }
            }
        }
    }

    private static List<(double, double)> Subtract(List<(double Y0, double Y1)> ranges, (double Y0, double Y1) hole)
    {
        var result = new List<(double, double)>();
        foreach (var (y0, y1) in ranges)
        {
            if (hole.Y1 <= y0 || hole.Y0 >= y1) { result.Add((y0, y1)); continue; }
            if (hole.Y0 - y0 > 1e-6) result.Add((y0, hole.Y0));
            if (y1 - hole.Y1 > 1e-6) result.Add((hole.Y1, y1));
        }
        return result;
    }

    #endregion

    #region Esquadrias

    private static void AddOpening(SceneMesh mesh, FloorPlan plan, Area a, IWallOpening opening)
    {
        var (start, axis, inward) = WallGeometry.Line(plan, a, opening.SideIndex);
        var (s, e) = WallGeometry.OpeningSpan(a, opening);
        if (e - s <= 0.01) return;
        var frame = new Frame(start, axis, inward);
        var half = WallGeometry.OpeningDepth(plan, a, opening.SideIndex) / 2;

        // A esquadria não passa do topo da parede (num lado aberto, vale a própria altura dela)
        var info = WallSpec.Resolve(plan, a, opening.SideIndex);
        var limit = info.Type == WallType.Parede ? plan.WallHeight : double.PositiveInfinity;
        var (bottom, top) = VerticalSpan(opening);
        top = Math.Min(top, limit);
        if (top - bottom <= 0.01) return;

        switch (opening)
        {
            case Door d: AddDoor(mesh, frame, d, s, e, half, top); break;
            case Gate g: AddGate(mesh, frame, g, s, e, half, top); break;
            case WallWindow w: AddWindow(mesh, frame, w, s, e, bottom, top); break;
        }
    }

    /// <summary>Portas de giro aparecem abertas, como na planta; as de correr, fechadas.</summary>
    private static void AddDoor(SceneMesh mesh, Frame f, Door d, double s, double e, double half, double top)
    {
        const double y0 = FloorTop + 0.01;
        var dir = d.OpensInward ? 1 : -1;
        var mid = (s + e) / 2;
        var face = dir * (half + 0.03);
        switch (d.Type)
        {
            case DoorType.CorrerSimples:
                mesh.Box(f, s, e, face, face + dir * LeafThickness, y0, top, Wood);
                break;
            case DoorType.CorrerCentral:
                mesh.Box(f, s, mid - 0.005, face, face + dir * LeafThickness, y0, top, Wood);
                mesh.Box(f, mid + 0.005, e, face, face + dir * LeafThickness, y0, top, Wood);
                break;
            case DoorType.CorrerAlternada:
                var leaf = (e - s) * 0.525;
                mesh.Box(f, s, s + leaf, 0.005, 0.005 + LeafThickness, y0, top, Wood);
                mesh.Box(f, e - leaf, e, -0.005 - LeafThickness, -0.005, y0, top, Wood);
                break;
            default:
                var hinge = d.HingeAtStart ? s : e - LeafThickness;
                mesh.Box(f, hinge, hinge + LeafThickness, 0, dir * (e - s), y0, top, Wood);
                break;
        }
    }

    /// <summary>Portão de abrir aparece aberto, como na planta; os outros, fechados.</summary>
    private static void AddGate(SceneMesh mesh, Frame f, Gate g, double s, double e, double half, double top)
    {
        const double y0 = FloorTop + 0.01;
        const double thickness = 0.06;
        var dir = g.OpensInward ? 1 : -1;
        switch (g.Type)
        {
            case GateType.Deslizante:
                var face = dir * (half + 0.03);
                mesh.Box(f, s, e, face, face + dir * thickness, y0, top, Metal);
                break;
            case GateType.Abrir:
                mesh.Box(f, s, s + thickness, 0, dir * (e - s) / 2, y0, top, Metal);
                mesh.Box(f, e - thickness, e, 0, dir * (e - s) / 2, y0, top, Metal);
                break;
            default:
                mesh.Box(f, s, e, -thickness / 2, thickness / 2, y0, top, Metal);
                // Caixa do rolo, junto à face, na altura da verga
                if (g.Type == GateType.Enrolar)
                    mesh.Box(f, s, e, dir * half, dir * (half + 0.30), Math.Max(y0, top - 0.30), top, Metal);
                break;
        }
    }

    private static void AddWindow(SceneMesh mesh, Frame f, WallWindow w, double s, double e, double y0, double y1)
    {
        const double depth = 0.03;
        var bar = Math.Min(0.05, Math.Min(e - s, y1 - y0) / 4);
        var (mid, midY) = ((s + e) / 2, (y0 + y1) / 2);

        mesh.Box(f, s, e, -depth, depth, y0, y0 + bar, WindowFrame);
        mesh.Box(f, s, e, -depth, depth, y1 - bar, y1, WindowFrame);
        mesh.Box(f, s, s + bar, -depth, depth, y0 + bar, y1 - bar, WindowFrame);
        mesh.Box(f, e - bar, e, -depth, depth, y0 + bar, y1 - bar, WindowFrame);
        if (w.Type is WindowType.Correr or WindowType.Abrir)
            mesh.Box(f, mid - bar / 2, mid + bar / 2, -depth, depth, y0 + bar, y1 - bar, WindowFrame);
        else if (w.Type == WindowType.Basculante)
            mesh.Box(f, s + bar, e - bar, -depth, depth, midY - bar / 4, midY + bar / 4, WindowFrame);

        mesh.Quad(f.At(s, 0, y0), f.At(e, 0, y0), f.At(e, 0, y1), f.At(s, 0, y1), Vector3.Zero, Glass);
    }

    #endregion
}
