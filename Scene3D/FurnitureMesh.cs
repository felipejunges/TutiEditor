using System;
using Avalonia;
using Avalonia.Media;
using TutiEditor.Models;

namespace TutiEditor.Scene3D;

/// <summary>
/// Volumes simples dos objetos, nas cores da planta. Coordenadas locais iguais às do desenho 2D: origem no canto
/// superior esquerdo, fundo dos móveis e frente dos veículos em v = 0.
/// </summary>
public static class FurnitureMesh
{
    private static readonly Color White = Color.Parse("#FAFAFA");
    private static readonly Color Wood = Color.Parse("#E8C48E");
    private static readonly Color Fabric = Color.Parse("#C3B3E3");
    private static readonly Color Cushion = Color.Parse("#DED5F0");
    private static readonly Color Blanket = Color.Parse("#9CCBF2");
    private static readonly Color Water = Color.Parse("#8FD3F5");
    private static readonly Color Pool = Color.Parse("#4FC3F7");
    private static readonly Color Metal = Color.Parse("#DDE3E6");
    private static readonly Color Dark = Color.Parse("#37444B");
    private static readonly Color CarGlass = Color.Parse("#7FA9C9");
    private static readonly Color ShowerGlass = Color.Parse("#5590CAF9");
    private static readonly Color Leaf = Color.Parse("#66A95B");
    private static readonly Color Counter = Color.Parse("#CBBDB7");
    private static readonly Color Trunk = Color.Parse("#795548");

    private static Frame FrameOf(FurnitureItem f)
    {
        var a = f.Rotation * Math.PI / 180;
        var u = new Vector(Math.Cos(a), Math.Sin(a));
        var v = new Vector(-Math.Sin(a), Math.Cos(a));
        var center = new Point(f.X + f.Width / 2, f.Y + f.Height / 2);
        return new Frame(center - u * (f.Width / 2) - v * (f.Height / 2), u, v);
    }

    /// <summary>O ponto da planta está sobre o objeto.</summary>
    public static bool Covers(FurnitureItem f, Point p)
    {
        var frame = FrameOf(f);
        var d = p - frame.Origin;
        var (u, v) = (Polygon.Dot(d, frame.U), Polygon.Dot(d, frame.V));
        return u >= 0 && v >= 0 && u <= f.Width && v <= f.Height;
    }

    /// <param name="y">Altura do piso (ou do móvel de apoio) em que o objeto está.</param>
    public static void Add(SceneMesh mesh, FurnitureItem item, double y)
    {
        var (w, d) = (item.Width, item.Height);
        if (w <= 0 || d <= 0) return;
        var f = FrameOf(item);
        var h = FurnitureCatalog.Get(item.Type).Height;
        var m = Math.Min(w, d);

        void Box(double u0, double u1, double v0, double v1, double y0, double y1, Color c) => mesh.Box(f, u0, u1, v0, v1, y + y0, y + y1, c);
        void Legs(double top, double size, Color c)
        {
            foreach (var u in new[] { 0.03, w - 0.03 - size })
            foreach (var v in new[] { 0.03, d - 0.03 - size })
                Box(u, u + size, v, v + size, 0, top, c);
        }

        switch (item.Type)
        {
            case FurnitureType.CamaCasal:
            case FurnitureType.CamaSolteiro:
            {
                Box(0, w, 0, 0.05, 0, h + 0.4, Wood);
                Box(0, w, 0.05, d, 0, h * 0.5, Wood);
                Box(0.02, w - 0.02, 0.05, d - 0.02, h * 0.5, h * 0.9, White);
                Box(0, w, d * 0.32, d, h * 0.48, h, Blanket);
                var n = item.Type == FurnitureType.CamaCasal ? 2 : 1;
                var pw = (w - 0.08 * (n + 1)) / n;
                for (var i = 0; i < n; i++)
                    Box(0.08 + i * (pw + 0.08), 0.08 + i * (pw + 0.08) + pw, 0.1, d * 0.27, h * 0.9, h * 1.1, White);
                break;
            }
            case FurnitureType.Berco:
                Box(0.03, w - 0.03, 0.03, d - 0.03, h * 0.35, h * 0.5, Blanket);
                Box(0, w, 0, 0.03, 0, h, White);
                Box(0, w, d - 0.03, d, 0, h, White);
                foreach (var u in new[] { 0, w - 0.03 })
                {
                    Box(u, u + 0.03, 0.03, d - 0.03, h - 0.05, h, White);
                    Box(u, u + 0.03, 0.03, d - 0.03, h * 0.3, h * 0.35, White);
                    for (var v = 0.12; v < d - 0.08; v += 0.12) Box(u, u + 0.03, v, v + 0.02, h * 0.35, h - 0.05, White);
                }
                break;
            case FurnitureType.GuardaRoupa:
            {
                Box(0, w, 0, d - 0.02, 0, h, Wood);
                var doors = Math.Max(1, (int)Math.Round(w / 0.5));
                for (var i = 0; i < doors; i++)
                    Box(w * i / doors + 0.005, w * (i + 1) / doors - 0.005, d - 0.02, d, 0.05, h - 0.02, Wood);
                break;
            }
            case FurnitureType.CriadoMudo:
                Box(0, w, 0, d, 0, h, Wood);
                mesh.Cylinder(f, w / 2, d / 2, m * 0.08, m * 0.08, y + h, y + h + 0.15, Metal, edges: false);
                mesh.Cylinder(f, w / 2, d / 2, m * 0.3, m * 0.3, y + h + 0.15, y + h + 0.33, Color.Parse("#FFF3B0"), 0.65);
                break;
            case FurnitureType.Mesa:
            case FurnitureType.Escrivaninha:
                Box(0, w, 0, d, h - 0.04, h, Wood);
                Legs(h - 0.04, 0.05, Wood);
                break;
            case FurnitureType.MesaRedonda:
                mesh.Cylinder(f, w / 2, d / 2, w / 2, d / 2, y + h - 0.04, y + h, Wood);
                mesh.Cylinder(f, w / 2, d / 2, 0.05, 0.05, y, y + h - 0.04, Wood, edges: false);
                mesh.Cylinder(f, w / 2, d / 2, w * 0.25, d * 0.25, y, y + 0.03, Wood);
                break;
            case FurnitureType.Cadeira:
                Legs(h * 0.5, 0.035, Wood);
                Box(0, w, 0, d, h * 0.47, h * 0.52, Wood);
                Box(0, w, 0, 0.04, h * 0.52, h, Wood);
                break;
            case FurnitureType.CadeiraEscritorio:
                mesh.Cylinder(f, w / 2, d / 2, w * 0.42, d * 0.42, y, y + 0.06, Dark);
                mesh.Cylinder(f, w / 2, d / 2, 0.03, 0.03, y + 0.06, y + h * 0.45, Dark, edges: false);
                Box(w * 0.14, w * 0.86, d * 0.16, d * 0.84, h * 0.45, h * 0.52, Color.Parse("#5B7079"));
                Box(w * 0.16, w * 0.84, d * 0.12, d * 0.2, h * 0.56, h, Color.Parse("#5B7079"));
                break;
            case FurnitureType.Sofa:
            case FurnitureType.Poltrona:
            {
                var arm = Math.Min(0.18, w * 0.2);
                var back = d * 0.28;
                Box(0, w, 0, back, 0, h, Fabric);
                Box(0, arm, back, d, 0, h * 0.7, Fabric);
                Box(w - arm, w, back, d, 0, h * 0.7, Fabric);
                Box(arm, w - arm, back, d, 0, h * 0.32, Fabric);
                var seats = item.Type == FurnitureType.Sofa ? Math.Max(2, (int)Math.Round((w - 2 * arm) / 0.65)) : 1;
                var sw = (w - 2 * arm) / seats;
                for (var i = 0; i < seats; i++)
                    Box(arm + i * sw + 0.01, arm + (i + 1) * sw - 0.01, back, d - 0.01, h * 0.32, h * 0.5, Cushion);
                break;
            }
            case FurnitureType.Tv:
                Box(0, w, 0, d, 0, h, Wood);
                Box(w * 0.4, w * 0.6, d * 0.2, d * 0.5, h, h + 0.04, Dark);
                Box(w * 0.12, w * 0.88, d * 0.3, d * 0.3 + 0.04, h + 0.04, h + 0.04 + w * 0.43, Dark);
                break;
            case FurnitureType.Estante:
            {
                Box(0, w, 0, 0.02, 0, h, Wood);
                Box(0, 0.03, 0.02, d, 0, h, Wood);
                Box(w - 0.03, w, 0.02, d, 0, h, Wood);
                var shelves = Math.Max(2, (int)Math.Round(h / 0.36));
                for (var i = 0; i <= shelves; i++)
                {
                    var sy = (h - 0.03) * i / shelves;
                    Box(0.03, w - 0.03, 0.02, d, sy, sy + 0.03, Wood);
                }
                break;
            }

            case FurnitureType.Privada:
                Box(0, w, 0, d * 0.28, 0.35, h, White);
                mesh.Cylinder(f, w / 2, d * 0.6, w * 0.3, d * 0.28, y, y + 0.36, White, 1.4, edges: false);
                mesh.Cylinder(f, w / 2, d * 0.62, w * 0.46, d * 0.38, y + 0.36, y + 0.41, White);
                break;
            case FurnitureType.PiaBanheiro:
                Box(w * 0.05, w * 0.95, 0, d * 0.92, 0, h - 0.05, White);
                Box(0, w, 0, d, h - 0.05, h, Counter);
                mesh.Cylinder(f, w / 2, d * 0.56, w * 0.32, d * 0.32, y + h, y + h + 0.03, White);
                Faucet(w / 2, d * 0.1);
                break;
            case FurnitureType.PiaCozinha:
            {
                Box(0, w, 0, d * 0.96, 0, h - 0.04, White);
                Box(0, w, 0, d, h - 0.04, h, Counter);
                var bw = (w - 0.15) / 2;
                Box(0.05, 0.05 + bw, d * 0.2, d * 0.85, h, h + 0.01, Metal);
                Box(0.1 + bw, 0.1 + 2 * bw, d * 0.2, d * 0.85, h, h + 0.01, Metal);
                Faucet(w / 2, d * 0.1);
                break;
            }
            case FurnitureType.Balcao:
            {
                Box(0, w, 0, d * 0.96, 0, h - 0.04, Wood);
                Box(0, w, 0, d, h - 0.04, h, Counter);
                break;
            }
            case FurnitureType.Tanque:
                Box(0, w, 0, d, h * 0.45, h, White);
                Box(w * 0.3, w * 0.7, d * 0.1, d * 0.6, 0, h * 0.45, White);
                Box(w * 0.1, w * 0.9, d * 0.3, d * 0.9, h, h + 0.005, Water);
                Faucet(w / 2, d * 0.1);
                break;
            case FurnitureType.Fogao:
                Box(0, w, 0, d, 0, h, Metal);
                Box(w * 0.1, w * 0.9, d, d + 0.01, h * 0.2, h * 0.7, Dark);
                foreach (var (fu, fv) in new[] { (0.28, 0.3), (0.72, 0.3), (0.28, 0.7), (0.72, 0.7) })
                    mesh.Cylinder(f, w * fu, d * fv, m * 0.14, m * 0.14, y + h, y + h + 0.02, Dark);
                break;
            case FurnitureType.Geladeira:
                Box(0, w, 0, d * 0.94, 0, h, Metal);
                Box(0, w, d * 0.94, d, 0.05, h * 0.65, Metal);
                Box(0, w, d * 0.94, d, h * 0.66, h, Metal);
                break;
            case FurnitureType.MaquinaLavar:
                Box(0, w, 0, d, 0, h, White);
                Box(w * 0.04, w * 0.96, 0, d * 0.15, h, h + 0.08, White);
                mesh.Cylinder(f, w / 2, d * 0.57, m * 0.33, m * 0.33, y + h, y + h + 0.015, Metal);
                break;
            case FurnitureType.Chuveiro:
                Box(0, w, 0, d, 0, 0.05, Water);
                foreach (var (u0, u1, v0, v1) in new[] { (0.0, w, d - 0.01, d), (w - 0.01, w, 0.0, d) })
                    Box(u0, u1, v0, v1, 0.05, h, ShowerGlass);
                Box(0.02, 0.05, 0.02, 0.05, 0.05, h, Metal);
                Box(0.02, m * 0.4, 0.02, 0.05, h - 0.03, h, Metal);
                break;
            case FurnitureType.Banheira:
                Box(0, w, 0, d, 0, h * 0.85, White);
                Rim(0.07, h * 0.85, h, White);
                Box(0.07, w - 0.07, 0.07, d - 0.07, h * 0.85, h * 0.88, Water);
                break;

            case FurnitureType.Computador:
            {
                var (u0, u1) = (w * 0.08, w * 0.63);
                Box(u0 + (u1 - u0) * 0.4, u0 + (u1 - u0) * 0.6, d * 0.06, d * 0.28, 0, 0.1, Metal);
                Box(u0, u1, d * 0.06, d * 0.06 + 0.04, 0.1, h, Dark);
                Box(u0, u1, d * 0.5, d * 0.74, 0, 0.025, White);
                Box(w * 0.78, w * 0.96, d * 0.08, d * 0.92, 0, h * 0.9, Dark);
                break;
            }
            case FurnitureType.Notebook:
                Box(0, w, 0, d, 0, 0.02, Metal);
                Box(0, w, 0, 0.01, 0.02, h, Dark);
                break;
            case FurnitureType.Monitor:
                Box(w * 0.3, w * 0.7, d * 0.2, d * 0.95, 0, 0.02, Metal);
                Box(w * 0.45, w * 0.55, d * 0.35, d * 0.5, 0.02, 0.15, Metal);
                Box(0, w, d * 0.2, d * 0.35, 0.1, h, Dark);
                break;
            case FurnitureType.Impressora:
                Box(0, w, 0, d, 0, h, Color.Parse("#90A4AE"));
                break;

            case FurnitureType.CarroHatch: Car(Color.Parse("#42A5F5"), .25, .38, .80, .96); break;
            case FurnitureType.CarroSedan: Car(Color.Parse("#90A4AE"), .27, .40, .66, .80); break;
            case FurnitureType.CarroSuv: Car(Color.Parse("#8D6E63"), .22, .34, .88, .98); break;
            case FurnitureType.Caminhonete: Car(Color.Parse("#EF6C00"), .18, .30, .50, .55, bed: true); break;
            case FurnitureType.Van: Car(Color.Parse("#F5F5F5"), .06, .16, .96, .99); break;
            case FurnitureType.CarroEsportivo: Car(Color.Parse("#E53935"), .36, .48, .68, .88); break;
            case FurnitureType.Moto:
                Wheel(w / 2, 0.31, 0.31, 0.12);
                Wheel(w / 2, d - 0.31, 0.31, 0.16);
                Box(w * 0.36, w * 0.64, d * 0.28, d * 0.72, 0.35, 0.7, Color.Parse("#E53935"));
                Box(w * 0.36, w * 0.64, d * 0.48, d * 0.88, 0.7, 0.8, Dark);
                Box(w * 0.05, w * 0.95, d * 0.23, d * 0.25, h - 0.05, h, Dark);
                Box(w * 0.46, w * 0.54, d * 0.2, d * 0.26, 0.4, h - 0.05, Dark);
                break;
            case FurnitureType.Bicicleta:
            {
                var blue = Color.Parse("#1E88E5");
                Wheel(w / 2, 0.33, 0.33, 0.04);
                Wheel(w / 2, d - 0.33, 0.33, 0.04);
                Box(w / 2 - 0.02, w / 2 + 0.02, 0.4, d - 0.55, 0.62, 0.66, blue);
                Box(w / 2 - 0.02, w / 2 + 0.02, 0.36, 0.4, 0.33, h, blue);
                Box(w / 2 - 0.02, w / 2 + 0.02, d - 0.62, d - 0.58, 0.33, h - 0.12, blue);
                Box(0, w, 0.36, 0.39, h - 0.03, h, Dark);
                Box(w / 2 - 0.06, w / 2 + 0.06, d - 0.72, d - 0.48, h - 0.12, h - 0.07, Dark);
                break;
            }

            case FurnitureType.Arvore:
                mesh.Cylinder(f, w / 2, d / 2, m * 0.06, m * 0.06, y, y + h * 0.5, Trunk, edges: false);
                mesh.Ellipsoid(f, w / 2, d / 2, y + h * 0.65, w / 2, d / 2, h * 0.35, Leaf);
                break;
            case FurnitureType.Planta:
                mesh.Cylinder(f, w / 2, d / 2, w * 0.3, d * 0.3, y, y + h * 0.4, Color.Parse("#B98A6E"), 1.3);
                mesh.Ellipsoid(f, w / 2, d / 2, y + h * 0.68, w / 2, d / 2, h * 0.32, Leaf);
                break;
            case FurnitureType.Piscina:
            {
                var border = Math.Min(0.25, m * 0.1);
                Rim(border, 0, h, Counter);
                Box(border, w - border, border, d - border, 0, h * 0.5, Pool);
                break;
            }
            case FurnitureType.Escada:
            {
                // Sobe em direção a v = 0, como a seta da planta
                var steps = Math.Max(1, (int)Math.Round(d / 0.28));
                for (var i = 0; i < steps; i++)
                    Box(0, w, d - d * i / steps, d - d * (i + 1) / steps, 0, 0.18 * (i + 1), White);
                break;
            }
            default:
                Box(0, w, 0, d, 0, h, White);
                break;
        }

        // Borda em volta do objeto, com o meio aberto
        void Rim(double size, double y0, double y1, Color c)
        {
            Box(0, w, 0, size, y0, y1, c);
            Box(0, w, d - size, d, y0, y1, c);
            Box(0, size, size, d - size, y0, y1, c);
            Box(w - size, w, size, d - size, y0, y1, c);
        }

        void Faucet(double u, double v)
        {
            Box(u - 0.015, u + 0.015, v - 0.015, v + 0.015, h, h + 0.22, Metal);
            Box(u - 0.015, u + 0.015, v, v + 0.14, h + 0.2, h + 0.22, Metal);
        }

        // Roda em pé, no sentido do comprimento
        void Wheel(double u, double v, double r, double width)
        {
            const int n = 20;
            for (var i = 0; i < n; i++)
            {
                var (a0, a1) = (2 * Math.PI * i / n, 2 * Math.PI * (i + 1) / n);
                foreach (var side in new[] { -1, 1 })
                {
                    var su = u + side * width / 2;
                    var normal = f.At(side, 0, 0) - f.At(0, 0, 0);
                    mesh.Triangle(f.At(su, v, y + r), P(su, a0), P(su, a1), normal, Dark);
                }
                var mid = (a0 + a1) / 2;
                mesh.Quad(P(u - width / 2, a0), P(u + width / 2, a0), P(u + width / 2, a1), P(u - width / 2, a1),
                    f.At(0, Math.Cos(mid), Math.Sin(mid)) - f.At(0, 0, 0), Dark);
            }
            System.Numerics.Vector3 P(double pu, double a) => f.At(pu, v + Math.Cos(a) * r, y + r + Math.Sin(a) * r);
        }

        // Posições ao longo do comprimento (0 = frente), iguais às do desenho 2D
        void Car(Color body, double windshield, double roofStart, double roofEnd, double rearEnd, bool bed = false)
        {
            var r = Math.Min(0.33, h * 0.24);
            foreach (var v in new[] { d * 0.18, d * 0.80 })
            foreach (var u in new[] { 0.09, w - 0.09 })
                Wheel(u, v, r, 0.2);

            var waist = h * 0.58;
            Box(0.04, w - 0.04, 0, d, r * 0.7, waist, body);
            mesh.Frustum(f, (w * 0.06, w * 0.94, d * windshield, d * rearEnd), (w * 0.16, w * 0.84, d * roofStart, d * roofEnd),
                y + waist, y + h, CarGlass, body);
            if (bed) Box(w * 0.1, w * 0.9, d * 0.58, d * 0.96, waist, waist + 0.005, Dark);
            foreach (var u in new[] { 0.1, 0.72 })
            {
                Box(w * u, w * (u + 0.18), -0.01, 0, waist * 0.7, waist * 0.85, Color.Parse("#FFF3A0"));
                Box(w * u, w * (u + 0.18), d, d + 0.01, waist * 0.7, waist * 0.85, Color.Parse("#C62828"));
            }
        }
    }
}
