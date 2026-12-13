using System;
using Avalonia;
using Avalonia.Media;
using TutiEditor.Models;

namespace TutiEditor.Controls;

/// <summary>
/// Desenha os objetos em coordenadas locais (metros), com origem no canto superior esquerdo do objeto.
/// A "frente" dos veículos fica para cima (y = 0).
/// </summary>
public static class FurnitureRenderer
{
    private static readonly IBrush White = Brushes.White;
    private static readonly IBrush Stroke = new SolidColorBrush(Color.Parse("#37474F"));
    private static readonly IBrush Wood = new SolidColorBrush(Color.Parse("#FFE0B2"));
    private static readonly IBrush Fabric = new SolidColorBrush(Color.Parse("#D1C4E9"));
    private static readonly IBrush Blanket = new SolidColorBrush(Color.Parse("#BBDEFB"));
    private static readonly IBrush Water = new SolidColorBrush(Color.Parse("#B3E5FC"));
    private static readonly IBrush Pool = new SolidColorBrush(Color.Parse("#4FC3F7"));
    private static readonly IBrush Metal = new SolidColorBrush(Color.Parse("#ECEFF1"));
    private static readonly IBrush Dark = new SolidColorBrush(Color.Parse("#263238"));
    private static readonly IBrush Glass = new SolidColorBrush(Color.Parse("#90CAF9"));
    private static readonly IBrush Tire = new SolidColorBrush(Color.Parse("#212121"));
    private static readonly IBrush Light = new SolidColorBrush(Color.Parse("#FFF59D"));
    private static readonly IBrush Leaf = new SolidColorBrush(Color.Parse("#A066BB6A"));
    private static readonly IBrush LeafDark = new SolidColorBrush(Color.Parse("#388E3C"));
    private static readonly IBrush Counter = new SolidColorBrush(Color.Parse("#D7CCC8"));

    private record CarShape(IBrush Body, double Windshield, double RoofStart, double RoofEnd, double RearEnd,
        double Radius, bool Bed = false);

    private static readonly CarShape Hatch = new(Brush("#42A5F5"), .25, .38, .80, .92, .35);
    private static readonly CarShape Sedan = new(Brush("#90A4AE"), .27, .40, .66, .76, .30);
    private static readonly CarShape Suv = new(Brush("#8D6E63"), .22, .34, .86, .94, .18);
    private static readonly CarShape Pickup = new(Brush("#EF6C00"), .18, .30, .50, .54, .18, Bed: true);
    private static readonly CarShape VanShape = new(Brush("#F5F5F5"), .06, .16, .95, .97, .12);
    private static readonly CarShape Sport = new(Brush("#E53935"), .36, .48, .68, .78, .45);

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static void Draw(DrawingContext c, FurnitureType type, double w, double h, double px)
    {
        var pen = new Pen(Stroke, 1.3 * px);
        var thin = new Pen(Stroke, 0.8 * px);
        var all = new Rect(0, 0, w, h);
        var m = Math.Min(w, h);

        switch (type)
        {
            case FurnitureType.CamaCasal:
            case FurnitureType.CamaSolteiro:
            {
                c.DrawRectangle(White, pen, all, 0.04, 0.04);
                var n = type == FurnitureType.CamaCasal ? 2 : 1;
                var gap = 0.08;
                var pw = (w - gap * (n + 1)) / n;
                for (var i = 0; i < n; i++)
                    c.DrawRectangle(White, thin, new Rect(gap + i * (pw + gap), 0.07, pw, Math.Min(0.32, h * 0.18)), 0.06, 0.06);
                var top = h * 0.30;
                c.DrawRectangle(Blanket, thin, new Rect(0, top, w, h - top));
                c.DrawLine(thin, new Point(0, top + 0.22), new Point(w, top + 0.22));
                break;
            }
            case FurnitureType.Berco:
                c.DrawRectangle(White, pen, all);
                c.DrawRectangle(Blanket, thin, all.Deflate(0.06));
                for (var x = 0.1; x < w - 0.05; x += 0.1)
                {
                    c.DrawLine(thin, new Point(x, 0), new Point(x, 0.06));
                    c.DrawLine(thin, new Point(x, h - 0.06), new Point(x, h));
                }
                break;

            case FurnitureType.GuardaRoupa:
            {
                c.DrawRectangle(Wood, pen, all);
                var doors = Math.Max(1, (int)Math.Round(w / 0.5));
                for (var i = 1; i < doors; i++)
                    c.DrawLine(thin, new Point(w * i / doors, 0), new Point(w * i / doors, h));
                c.DrawLine(new Pen(Stroke, 0.8 * px, new DashStyle([4, 3], 0)), new Point(0.05, h / 2), new Point(w - 0.05, h / 2));
                break;
            }
            case FurnitureType.CriadoMudo:
                c.DrawRectangle(Wood, pen, all);
                c.DrawEllipse(Light, thin, all.Center, m * 0.25, m * 0.25);
                break;

            case FurnitureType.Escrivaninha:
                c.DrawRectangle(Wood, pen, all);
                c.DrawRectangle(Dark, null, new Rect(w * 0.3, h * 0.1, w * 0.4, Math.Min(0.06, h * 0.15)));
                c.DrawRectangle(Metal, thin, new Rect(w * 0.3, h * 0.45, w * 0.4, h * 0.25), 0.02, 0.02);
                break;

            case FurnitureType.Privada:
                c.DrawRectangle(White, pen, new Rect(0, 0, w, h * 0.28), 0.04, 0.04);
                c.DrawEllipse(White, pen, new Point(w / 2, h * 0.62), w * 0.45, h * 0.36);
                c.DrawEllipse(Water, thin, new Point(w / 2, h * 0.64), w * 0.28, h * 0.24);
                break;

            case FurnitureType.PiaBanheiro:
                c.DrawRectangle(Counter, pen, all, 0.03, 0.03);
                c.DrawEllipse(White, thin, new Point(w / 2, h * 0.56), w * 0.32, h * 0.32);
                c.DrawEllipse(Dark, null, new Point(w / 2, h * 0.12), 0.025, 0.025);
                break;

            case FurnitureType.Chuveiro:
                c.DrawRectangle(Water, pen, all);
                c.DrawLine(thin, new Point(0, 0), new Point(w, h));
                c.DrawLine(thin, new Point(w, 0), new Point(0, h));
                c.DrawEllipse(White, thin, all.Center, m * 0.12, m * 0.12);
                break;

            case FurnitureType.Banheira:
                c.DrawRectangle(White, pen, all, 0.12, 0.12);
                c.DrawRectangle(Water, thin, all.Deflate(0.07), 0.15, 0.15);
                c.DrawEllipse(Dark, null, new Point(w / 2, 0.18), 0.03, 0.03);
                break;

            case FurnitureType.PiaCozinha:
                c.DrawRectangle(Counter, pen, all);
                var bw = (w - 0.15) / 2;
                c.DrawRectangle(Metal, thin, new Rect(0.05, h * 0.2, bw, h * 0.65), 0.03, 0.03);
                c.DrawRectangle(Metal, thin, new Rect(0.1 + bw, h * 0.2, bw, h * 0.65), 0.03, 0.03);
                c.DrawEllipse(Dark, null, new Point(w / 2, h * 0.1), 0.025, 0.025);
                break;

            case FurnitureType.Fogao:
                c.DrawRectangle(Metal, pen, all);
                var r = m * 0.14;
                foreach (var (fx, fy) in new[] { (0.28, 0.3), (0.72, 0.3), (0.28, 0.7), (0.72, 0.7) })
                {
                    c.DrawEllipse(null, pen, new Point(w * fx, h * fy), r, r);
                    c.DrawEllipse(Dark, null, new Point(w * fx, h * fy), r * 0.35, r * 0.35);
                }
                break;

            case FurnitureType.Geladeira:
                c.DrawRectangle(Metal, pen, all);
                c.DrawLine(thin, new Point(0, h * 0.82), new Point(w, h * 0.82));
                c.DrawLine(pen, new Point(w * 0.75, h * 0.88), new Point(w * 0.9, h * 0.88));
                c.DrawLine(thin, new Point(w * 0.1, h * 0.1), new Point(w * 0.9, h * 0.72));
                break;

            case FurnitureType.Balcao:
                c.DrawRectangle(Counter, pen, all);
                c.DrawLine(new Pen(Stroke, 0.8 * px, new DashStyle([5, 4], 0)), new Point(0.04, 0.05), new Point(w - 0.04, 0.05));
                for (var x = 0.6; x < w - 0.1; x += 0.6)
                    c.DrawLine(thin, new Point(x, h * 0.15), new Point(x, h));
                break;

            case FurnitureType.MaquinaLavar:
                c.DrawRectangle(White, pen, all, 0.03, 0.03);
                c.DrawEllipse(Metal, pen, new Point(w / 2, h * 0.55), m * 0.33, m * 0.33);
                c.DrawEllipse(Water, thin, new Point(w / 2, h * 0.55), m * 0.22, m * 0.22);
                c.DrawLine(thin, new Point(0, h * 0.15), new Point(w, h * 0.15));
                break;

            case FurnitureType.Tanque:
                c.DrawRectangle(White, pen, all);
                c.DrawRectangle(Water, thin, new Rect(w * 0.1, h * 0.3, w * 0.8, h * 0.6), 0.03, 0.03);
                for (var y = 0.06; y < h * 0.27; y += 0.04)
                    c.DrawLine(thin, new Point(w * 0.12, y), new Point(w * 0.88, y));
                break;

            case FurnitureType.Mesa:
                c.DrawRectangle(Wood, pen, all, 0.03, 0.03);
                c.DrawRectangle(null, thin, all.Deflate(0.05), 0.02, 0.02);
                break;

            case FurnitureType.MesaRedonda:
                c.DrawEllipse(Wood, pen, all.Center, w / 2, h / 2);
                c.DrawEllipse(null, thin, all.Center, w / 2 - 0.05, h / 2 - 0.05);
                break;

            case FurnitureType.Cadeira:
                c.DrawRectangle(Wood, pen, new Rect(0, h * 0.18, w, h * 0.82), 0.03, 0.03);
                c.DrawRectangle(Dark, null, new Rect(0, 0, w, h * 0.14), 0.02, 0.02);
                break;

            case FurnitureType.Sofa:
            case FurnitureType.Poltrona:
            {
                var arm = Math.Min(0.18, w * 0.2);
                var back = h * 0.28;
                c.DrawRectangle(Fabric, pen, all, 0.08, 0.08);
                c.DrawRectangle(Fabric, thin, new Rect(arm, 0, w - 2 * arm, back), 0.04, 0.04);
                var seats = type == FurnitureType.Sofa ? Math.Max(2, (int)Math.Round((w - 2 * arm) / 0.65)) : 1;
                var sw = (w - 2 * arm) / seats;
                for (var i = 0; i < seats; i++)
                    c.DrawRectangle(White, thin, new Rect(arm + i * sw + 0.02, back + 0.02, sw - 0.04, h - back - 0.06), 0.05, 0.05);
                break;
            }
            case FurnitureType.Tv:
                c.DrawRectangle(Wood, pen, all);
                c.DrawRectangle(Dark, null, new Rect(w * 0.15, h * 0.15, w * 0.7, Math.Min(0.08, h * 0.3)));
                break;

            case FurnitureType.Estante:
            {
                c.DrawRectangle(Wood, pen, all);
                var cols = Math.Max(1, (int)Math.Round(w / 0.4));
                for (var i = 1; i < cols; i++)
                    c.DrawLine(thin, new Point(w * i / cols, 0), new Point(w * i / cols, h));
                break;
            }

            case FurnitureType.Computador:
            {
                // Monitor com base, teclado, mouse e gabinete (fundo transparente: fica sobre a mesa)
                var monW = w * 0.55;
                var monX = w * 0.08;
                c.DrawRectangle(Dark, pen, new Rect(monX, h * 0.06, monW, Math.Max(0.03, h * 0.1)), 0.01, 0.01);
                c.DrawRectangle(Metal, thin, new Rect(monX + monW * 0.4, h * 0.16, monW * 0.2, h * 0.12));
                var kb = new Rect(monX + monW * 0.05, h * 0.5, monW * 0.9, h * 0.24);
                c.DrawRectangle(White, pen, kb, 0.01, 0.01);
                for (var i = 1; i < 4; i++)
                    c.DrawLine(thin, new Point(kb.Left + 0.01, kb.Top + kb.Height * i / 4), new Point(kb.Right - 0.01, kb.Top + kb.Height * i / 4));
                c.DrawEllipse(White, pen, new Point(monX + monW + w * 0.06, h * 0.62), w * 0.03, h * 0.07);
                var tower = new Rect(w * 0.78, h * 0.08, w * 0.18, h * 0.84);
                c.DrawRectangle(Dark, pen, tower, 0.01, 0.01);
                c.DrawEllipse(Brush("#4CAF50"), null, new Point(tower.Center.X, tower.Top + tower.Height * 0.12), m * 0.025, m * 0.025);
                break;
            }
            case FurnitureType.Notebook:
            {
                // Notebook aberto visto de cima: borda da tela no topo, teclado e touchpad
                c.DrawRectangle(Brush("#CFD8DC"), pen, all, 0.015, 0.015);
                c.DrawRectangle(Dark, null, new Rect(0, 0, w, h * 0.12), 0.015, 0.015);
                var keys = new Rect(w * 0.08, h * 0.2, w * 0.84, h * 0.42);
                c.DrawRectangle(Brush("#455A64"), null, keys, 0.005, 0.005);
                var keyPen = new Pen(Brush("#90A4AE"), 0.6 * px);
                for (var i = 1; i < 5; i++)
                    c.DrawLine(keyPen, new Point(keys.Left, keys.Top + keys.Height * i / 5), new Point(keys.Right, keys.Top + keys.Height * i / 5));
                for (var i = 1; i < 12; i++)
                    c.DrawLine(keyPen, new Point(keys.Left + keys.Width * i / 12, keys.Top), new Point(keys.Left + keys.Width * i / 12, keys.Bottom));
                c.DrawRectangle(Brush("#B0BEC5"), thin, new Rect(w * 0.33, h * 0.68, w * 0.34, h * 0.24), 0.01, 0.01);
                break;
            }
            case FurnitureType.Monitor:
                c.DrawRectangle(Metal, thin, new Rect(w * 0.3, h * 0.45, w * 0.4, h * 0.5), 0.02, 0.02);
                c.DrawRectangle(Dark, pen, new Rect(0, h * 0.05, w, Math.Max(0.03, h * 0.3)), 0.01, 0.01);
                break;

            case FurnitureType.Impressora:
                c.DrawRectangle(Brush("#78909C"), pen, all, 0.03, 0.03);
                c.DrawRectangle(White, thin, new Rect(w * 0.15, 0, w * 0.7, h * 0.3));
                c.DrawRectangle(Dark, null, new Rect(w * 0.15, h * 0.62, w * 0.7, h * 0.06));
                c.DrawEllipse(Brush("#4CAF50"), null, new Point(w * 0.85, h * 0.85), m * 0.04, m * 0.04);
                break;

            case FurnitureType.CadeiraEscritorio:
            {
                // Base em estrela com rodinhas, assento e encosto
                var center = all.Center;
                var basePen = new Pen(Dark, Math.Max(0.025, m * 0.05));
                for (var i = 0; i < 5; i++)
                {
                    var ang = -Math.PI / 2 + i * 2 * Math.PI / 5;
                    var tip = new Point(center.X + Math.Cos(ang) * w * 0.46, center.Y + Math.Sin(ang) * h * 0.46);
                    c.DrawLine(basePen, center, tip);
                    c.DrawEllipse(Tire, null, tip, m * 0.04, m * 0.04);
                }
                // Encosto em cima (y = 0), como na cadeira comum
                c.DrawRectangle(Brush("#455A64"), pen, new Rect(w * 0.18, h * 0.18, w * 0.64, h * 0.6), 0.08, 0.08);
                c.DrawRectangle(Dark, pen, new Rect(w * 0.15, h * 0.16, w * 0.7, h * 0.16), 0.05, 0.05);
                break;
            }

            case FurnitureType.CarroHatch: DrawCar(c, w, h, px, Hatch); break;
            case FurnitureType.CarroSedan: DrawCar(c, w, h, px, Sedan); break;
            case FurnitureType.CarroSuv: DrawCar(c, w, h, px, Suv); break;
            case FurnitureType.Caminhonete: DrawCar(c, w, h, px, Pickup); break;
            case FurnitureType.Van: DrawCar(c, w, h, px, VanShape); break;
            case FurnitureType.CarroEsportivo: DrawCar(c, w, h, px, Sport); break;
            case FurnitureType.Moto: DrawMoto(c, w, h, px); break;

            case FurnitureType.Bicicleta:
            {
                var tp = new Pen(Tire, Math.Max(0.04, w * 0.08));
                c.DrawLine(tp, new Point(w / 2, 0.02), new Point(w / 2, h * 0.38));
                c.DrawLine(tp, new Point(w / 2, h * 0.62), new Point(w / 2, h - 0.02));
                c.DrawLine(new Pen(Brush("#1E88E5"), 0.04), new Point(w / 2, h * 0.2), new Point(w / 2, h * 0.8));
                c.DrawLine(new Pen(Dark, 0.03), new Point(0, h * 0.22), new Point(w, h * 0.22));
                c.DrawRectangle(Dark, null, new Rect(w / 2 - 0.05, h * 0.62, 0.1, 0.18), 0.03, 0.03);
                break;
            }

            case FurnitureType.Arvore:
            {
                var center = all.Center;
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Math.PI / 4;
                    var p = new Point(center.X + Math.Cos(a) * w * 0.25, center.Y + Math.Sin(a) * h * 0.25);
                    c.DrawEllipse(Leaf, null, p, w * 0.25, h * 0.25);
                }
                c.DrawEllipse(null, new Pen(LeafDark, 1 * px), center, w / 2, h / 2);
                c.DrawEllipse(Brush("#795548"), null, center, m * 0.06, m * 0.06);
                break;
            }
            case FurnitureType.Planta:
            {
                c.DrawEllipse(Brush("#BCAAA4"), pen, all.Center, w / 2, h / 2);
                for (var i = 0; i < 6; i++)
                {
                    var a = i * Math.PI / 3;
                    var p = new Point(w / 2 + Math.Cos(a) * w * 0.2, h / 2 + Math.Sin(a) * h * 0.2);
                    c.DrawEllipse(LeafDark, null, p, w * 0.14, h * 0.14);
                }
                break;
            }
            case FurnitureType.Piscina:
            {
                c.DrawRectangle(Counter, pen, all, 0.1, 0.1);
                var inner = all.Deflate(Math.Min(0.25, m * 0.1));
                c.DrawRectangle(Pool, thin, inner, 0.08, 0.08);
                var wave = new Pen(White, 1.2 * px);
                for (var y = inner.Top + 0.4; y < inner.Bottom - 0.2; y += 0.6)
                    c.DrawLine(wave, new Point(inner.Left + 0.2, y), new Point(inner.Right - 0.2, y + 0.15));
                break;
            }
            case FurnitureType.Escada:
            {
                c.DrawRectangle(White, pen, all);
                for (var y = 0.28; y < h; y += 0.28)
                    c.DrawLine(thin, new Point(0, y), new Point(w, y));
                var arrow = new Pen(Stroke, 1.3 * px);
                c.DrawLine(arrow, new Point(w / 2, h - 0.1), new Point(w / 2, 0.15));
                c.DrawLine(arrow, new Point(w / 2, 0.15), new Point(w / 2 - 0.12, 0.35));
                c.DrawLine(arrow, new Point(w / 2, 0.15), new Point(w / 2 + 0.12, 0.35));
                break;
            }

            default:
                c.DrawRectangle(White, pen, all);
                break;
        }
    }

    private static void Poly(DrawingContext c, IBrush? fill, IPen? pen, params Point[] pts)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(pts[0], fill != null);
            for (var i = 1; i < pts.Length; i++) ctx.LineTo(pts[i]);
            ctx.EndFigure(true);
        }
        c.DrawGeometry(fill, pen, g);
    }

    private static void DrawCar(DrawingContext c, double w, double h, double px, CarShape s)
    {
        var pen = new Pen(Stroke, 1.3 * px);
        var thin = new Pen(Stroke, 0.8 * px);

        // Rodas
        var ww = w * 0.13;
        var wl = Math.Min(0.65, h * 0.15);
        foreach (var cy in new[] { h * 0.18, h * 0.80 })
        {
            c.DrawRectangle(Tire, null, new Rect(-ww * 0.25, cy - wl / 2, ww, wl), 0.04, 0.04);
            c.DrawRectangle(Tire, null, new Rect(w - ww * 0.75, cy - wl / 2, ww, wl), 0.04, 0.04);
        }

        // Retrovisores
        c.DrawRectangle(s.Body, thin, new Rect(-0.08, h * s.Windshield, 0.12, 0.1), 0.02, 0.02);
        c.DrawRectangle(s.Body, thin, new Rect(w - 0.04, h * s.Windshield, 0.12, 0.1), 0.02, 0.02);

        // Carroceria
        var radius = w * s.Radius * 0.5;
        c.DrawRectangle(s.Body, pen, new Rect(0, 0, w, h), radius, radius);

        // Para-brisa
        Poly(c, Glass, thin,
            new Point(w * 0.12, h * s.Windshield), new Point(w * 0.88, h * s.Windshield),
            new Point(w * 0.80, h * s.RoofStart), new Point(w * 0.20, h * s.RoofStart));

        // Teto
        c.DrawRectangle(new SolidColorBrush(Colors.Black, 0.12), thin,
            new Rect(w * 0.18, h * s.RoofStart, w * 0.64, h * (s.RoofEnd - s.RoofStart)), 0.05, 0.05);

        // Vidro traseiro
        Poly(c, Glass, thin,
            new Point(w * 0.20, h * s.RoofEnd), new Point(w * 0.80, h * s.RoofEnd),
            new Point(w * 0.86, h * s.RearEnd), new Point(w * 0.14, h * s.RearEnd));

        if (s.Bed)
        {
            var bed = new Rect(w * 0.08, h * 0.58, w * 0.84, h * 0.38);
            c.DrawRectangle(new SolidColorBrush(Colors.Black, 0.2), pen, bed);
            for (var x = bed.Left + 0.2; x < bed.Right - 0.1; x += 0.2)
                c.DrawLine(thin, new Point(x, bed.Top + 0.05), new Point(x, bed.Bottom - 0.05));
        }

        // Faróis e lanternas
        c.DrawEllipse(Light, thin, new Point(w * 0.2, h * 0.025), w * 0.1, h * 0.012);
        c.DrawEllipse(Light, thin, new Point(w * 0.8, h * 0.025), w * 0.1, h * 0.012);
        var tail = Brush("#C62828");
        c.DrawRectangle(tail, null, new Rect(w * 0.08, h - 0.05, w * 0.15, 0.03));
        c.DrawRectangle(tail, null, new Rect(w * 0.77, h - 0.05, w * 0.15, 0.03));
    }

    private static void DrawMoto(DrawingContext c, double w, double h, double px)
    {
        var pen = new Pen(Stroke, 1.3 * px);
        c.DrawRectangle(Tire, null, new Rect(w * 0.38, 0, w * 0.24, h * 0.28), 0.06, 0.06);
        c.DrawRectangle(Tire, null, new Rect(w * 0.36, h * 0.70, w * 0.28, h * 0.30), 0.06, 0.06);
        c.DrawEllipse(Brush("#424242"), pen, new Point(w / 2, h * 0.5), w * 0.24, h * 0.3);
        c.DrawRectangle(Brush("#E53935"), null, new Rect(w * 0.36, h * 0.3, w * 0.28, h * 0.18), 0.05, 0.05);
        c.DrawRectangle(Dark, null, new Rect(w * 0.38, h * 0.5, w * 0.24, h * 0.22), 0.05, 0.05);
        c.DrawLine(new Pen(Dark, 0.04), new Point(w * 0.05, h * 0.24), new Point(w * 0.95, h * 0.24));
        c.DrawEllipse(Light, null, new Point(w / 2, h * 0.02), w * 0.1, h * 0.02);
    }
}
