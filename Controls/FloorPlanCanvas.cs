using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using TutiEditor.Models;
using TutiEditor.Services;

namespace TutiEditor.Controls;

/// <summary>
/// Desenha a planta (terreno, áreas, paredes, portas e objetos) e permite selecionar,
/// mover e redimensionar com o mouse. Coordenadas do mundo em metros.
/// </summary>
public class FloorPlanCanvas : Control
{
    private const double BaseScale = 50; // pixels por metro com zoom 100%
    private const double HandleSize = 9;

    public static readonly StyledProperty<FloorPlan?> PlanProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, FloorPlan?>(nameof(Plan));

    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, object?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> ShowGridProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, bool>(nameof(ShowGrid), true);

    public static readonly StyledProperty<bool> SnapToGridProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, bool>(nameof(SnapToGrid), true);

    public static readonly StyledProperty<double> SnapStepProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, double>(nameof(SnapStep), 0.05);

    public static readonly StyledProperty<bool> ShowDimensionsProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, bool>(nameof(ShowDimensions), true);

    public static readonly StyledProperty<bool> MagnetismProperty =
        AvaloniaProperty.Register<FloorPlanCanvas, bool>(nameof(Magnetism), true);

    public static readonly DirectProperty<FloorPlanCanvas, double> ZoomProperty =
        AvaloniaProperty.RegisterDirect<FloorPlanCanvas, double>(nameof(Zoom), o => o.Zoom);

    public static readonly DirectProperty<FloorPlanCanvas, bool> IsDraggingProperty =
        AvaloniaProperty.RegisterDirect<FloorPlanCanvas, bool>(nameof(IsDragging), o => o.IsDragging);

    public FloorPlan? Plan { get => GetValue(PlanProperty); set => SetValue(PlanProperty, value); }
    public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public bool ShowGrid { get => GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }
    public bool SnapToGrid { get => GetValue(SnapToGridProperty); set => SetValue(SnapToGridProperty, value); }
    public double SnapStep { get => GetValue(SnapStepProperty); set => SetValue(SnapStepProperty, value); }
    public bool ShowDimensions { get => GetValue(ShowDimensionsProperty); set => SetValue(ShowDimensionsProperty, value); }

    /// <summary>Alinha automaticamente com paredes, outras áreas, objetos e o terreno ao arrastar (Shift desliga temporariamente).</summary>
    public bool Magnetism { get => GetValue(MagnetismProperty); set => SetValue(MagnetismProperty, value); }

    private double _zoom = 1;
    public double Zoom { get => _zoom; private set => SetAndRaise(ZoomProperty, ref _zoom, value); }

    private bool _isDragging;
    /// <summary>Verdadeiro enquanto um arraste está alterando a planta (o arraste inteiro é um só passo do desfazer).</summary>
    public bool IsDragging { get => _isDragging; private set => SetAndRaise(IsDraggingProperty, ref _isDragging, value); }

    // Transformação mundo -> tela
    private double _scale = BaseScale;
    private Vector _offset = new(40, 40);
    private bool _needsFit = true;

    // Estado de arraste
    // Vertex: arrasta um vértice da área selecionada; Edge: desloca um lado inteiro;
    // Midpoint: puxa o meio de um lado, criando um vértice novo quando o arraste começa.
    private enum DragMode { None, Move, Resize, Vertex, Edge, Midpoint, Pan }
    private DragMode _mode;
    private Point _startScreen, _startWorld;
    private Vector _panOrigin;
    private double _origX, _origY, _origW, _origH, _origPos;
    private readonly List<(FurnitureItem Item, double X, double Y)> _carried = new();
    private List<Point> _origPoints = new();
    private int _dragIndex = -1;

    /// <summary>O arraste só altera algo depois de o mouse andar alguns pixels (um clique não move nada).</summary>
    private bool _dragStarted;
    private const double DragThreshold = 3;

    // Magnetismo
    private const double MagnetPixels = 10;
    private readonly record struct SnapLine(double Pos, double From, double To);
    private readonly record struct Guide(bool Vertical, double Pos);
    private readonly List<Guide> _guides = new();
    private readonly List<SnapLine> _targetsX = new();
    private readonly List<SnapLine> _targetsY = new();
    private bool _magnetSuspended;
    private bool MagnetActive => Magnetism && !_magnetSuspended;

    // Recursos de desenho
    private static readonly IBrush Background = new SolidColorBrush(Color.Parse("#E9ECEF"));
    private static readonly IBrush LandFill = new SolidColorBrush(Color.Parse("#F1F8E9"));
    private static readonly IPen PrintLandPen = new Pen(new SolidColorBrush(Color.Parse("#607D8B")), 0.6, new DashStyle([8, 3, 2, 3], 0));
    private static readonly IPen LandPen = new Pen(new SolidColorBrush(Color.Parse("#689F38")), 2, new DashStyle([6, 4], 0));
    private static readonly IPen GridMinor = new Pen(new SolidColorBrush(Color.Parse("#1A000000")), 1);
    private static readonly IPen GridMajor = new Pen(new SolidColorBrush(Color.Parse("#33000000")), 1);
    private static readonly IPen FloorPen = new Pen(new SolidColorBrush(Color.Parse("#38503A28")), 1);
    private static readonly IPen PrintFloorPen = new Pen(new SolidColorBrush(Color.Parse("#C4C8CA")), 0.35);
    private static readonly IBrush WallBrush = new SolidColorBrush(Color.Parse("#263238"));
    private static readonly IBrush FenceBrush = new SolidColorBrush(Color.Parse("#8D6E63"));
    private static readonly IBrush OpenBrush = new SolidColorBrush(Color.Parse("#90A4AE"));
    private static readonly IBrush WindowBrush = new SolidColorBrush(Color.Parse("#0277BD"));
    private static readonly IBrush DimBrush = new SolidColorBrush(Color.Parse("#37474F"));
    private static readonly IBrush DoorBrush = new SolidColorBrush(Color.Parse("#5D4037"));
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#263238"));
    private static readonly IBrush SubTextBrush = new SolidColorBrush(Color.Parse("#607D8B"));
    private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Color.Parse("#E91E63")), 1, new DashStyle([5, 3], 0));
    private static readonly IBrush LabelPlate = new SolidColorBrush(Color.Parse("#B3FFFFFF"));
    private static readonly IBrush SelectBrush = new SolidColorBrush(Color.Parse("#1E88E5"));
    private static readonly IBrush SelectFill = new SolidColorBrush(Color.Parse("#221E88E5"));
    private static readonly IPen SelectPen = new Pen(SelectBrush, 2, new DashStyle([3, 2], 0));
    private static readonly Typeface Regular = new(FontFamily.Default);
    private static readonly Typeface Bold = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private static readonly Cursor ResizeCursor = new(StandardCursorType.BottomRightCorner);
    private static readonly Cursor CrossCursor = new(StandardCursorType.Cross);
    private static readonly Cursor SizeNsCursor = new(StandardCursorType.SizeNorthSouth);
    private static readonly Cursor SizeWeCursor = new(StandardCursorType.SizeWestEast);
    private static readonly Cursor SizeAllCursor = new(StandardCursorType.SizeAll);
    private readonly Dictionary<string, IBrush> _brushCache = new();

    static FloorPlanCanvas()
    {
        AffectsRender<FloorPlanCanvas>(PlanProperty, SelectedItemProperty, ShowGridProperty, ShowDimensionsProperty);
        FocusableProperty.OverrideDefaultValue<FloorPlanCanvas>(true);
        ClipToBoundsProperty.OverrideDefaultValue<FloorPlanCanvas>(true);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PlanProperty)
        {
            if (change.OldValue is FloorPlan oldPlan) oldPlan.Changed -= OnPlanChanged;
            if (change.NewValue is FloorPlan newPlan) newPlan.Changed += OnPlanChanged;
            _needsFit = true;
            ScheduleFit();
            InvalidateVisual();
        }
    }

    private void ScheduleFit() =>
        Dispatcher.UIThread.Post(() => { if (_needsFit) FitToView(); }, DispatcherPriority.Background);

    private void OnPlanChanged(object? sender, EventArgs e) => InvalidateVisual();

    #region Transformações

    private Point ToScreen(double x, double y) => new(x * _scale + _offset.X, y * _scale + _offset.Y);
    private Point ToScreen(Point p) => ToScreen(p.X, p.Y);
    private Point ToWorld(Point s) => new((s.X - _offset.X) / _scale, (s.Y - _offset.Y) / _scale);

    private double Snap(double v)
    {
        if (SnapToGrid && SnapStep > 0) v = Math.Round(v / SnapStep) * SnapStep;
        return Math.Round(v, 3);
    }

    public void FitToView()
    {
        var plan = Plan;
        if (plan == null || Bounds.Width < 10 || Bounds.Height < 10) return;
        const double margin = 50;
        var sx = (Bounds.Width - 2 * margin) / plan.LandWidth;
        var sy = (Bounds.Height - 2 * margin) / plan.LandDepth;
        _scale = Math.Clamp(Math.Min(sx, sy), 2, 2000);
        _offset = new Vector(
            (Bounds.Width - plan.LandWidth * _scale) / 2,
            (Bounds.Height - plan.LandDepth * _scale) / 2);
        Zoom = _scale / BaseScale;
        _needsFit = false;
        InvalidateVisual();
    }

    public void ZoomBy(double factor) => ZoomAt(new Point(Bounds.Width / 2, Bounds.Height / 2), factor);

    private void ZoomAt(Point screen, double factor)
    {
        var newScale = Math.Clamp(_scale * factor, 2, 2000);
        var world = ToWorld(screen);
        _scale = newScale;
        _offset = new Vector(screen.X - world.X * _scale, screen.Y - world.Y * _scale);
        Zoom = _scale / BaseScale;
        InvalidateVisual();
    }

    /// <summary>Áreas desenháveis (com pelo menos três vértices).</summary>
    private static IEnumerable<Area> Shapes(FloorPlan plan) => plan.Areas.Where(a => a.Count >= 3);

    private List<(double Start, double End)> WallGaps(Area a, int side) =>
        WallGeometry.Openings(Plan, a, side).Select(g => (g.Start, g.End)).ToList();

    private static (double Start, double End) OpeningSpan(Area a, IWallOpening d) => WallGeometry.OpeningSpan(a, d);

    private static Point LocalToWorld(double x, double y, double w, double h, double rotation, double lx, double ly)
    {
        var a = rotation * Math.PI / 180;
        var cx = x + w / 2;
        var cy = y + h / 2;
        var dx = lx - w / 2;
        var dy = ly - h / 2;
        return new Point(cx + dx * Math.Cos(a) - dy * Math.Sin(a), cy + dx * Math.Sin(a) + dy * Math.Cos(a));
    }

    private static Point LocalToWorld(FurnitureItem f, double lx, double ly) =>
        LocalToWorld(f.X, f.Y, f.Width, f.Height, f.Rotation, lx, ly);

    private static Point WorldToLocal(FurnitureItem f, Point p)
    {
        var a = -f.Rotation * Math.PI / 180;
        var dx = p.X - (f.X + f.Width / 2);
        var dy = p.Y - (f.Y + f.Height / 2);
        return new Point(dx * Math.Cos(a) - dy * Math.Sin(a) + f.Width / 2, dx * Math.Sin(a) + dy * Math.Cos(a) + f.Height / 2);
    }

    #endregion

    #region Desenho

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Background, new Rect(Bounds.Size));
        var plan = Plan;
        if (plan == null) return;

        DrawPlan(context, plan, print: false, includeFurniture: true, dimensions: ShowDimensions);
        DrawSelection(context, plan);
        DrawGuides(context);

        // Norte e escala gráfica fixos na tela
        DrawNorthArrow(context, new Point(Bounds.Width - 38, 42), 18, plan.NorthAngle);
        DrawScreenScaleBar(context);
    }

    /// <summary>
    /// Desenha a planta numa folha (PDF) com a escala dada em unidades por metro, com a origem
    /// do terreno no ponto indicado. Usa o mesmo código de desenho da tela.
    /// </summary>
    public void RenderForExport(DrawingContext context, double unitsPerMeter, Point origin, bool includeFurniture, bool dimensions)
    {
        var plan = Plan;
        if (plan == null) return;
        var (oldScale, oldOffset) = (_scale, _offset);
        _scale = unitsPerMeter;
        _offset = new Vector(origin.X, origin.Y);
        _u = s_textScale = PrintFactor;
        try
        {
            DrawPlan(context, plan, print: true, includeFurniture, dimensions);
        }
        finally
        {
            (_scale, _offset) = (oldScale, oldOffset);
            _u = s_textScale = 1;
            _print = false;
        }
    }

    private bool _print;
    private OpeningSchedule? _schedule;

    /// <summary>Fator para tamanhos fixos (textos, espaçamentos, traços): 1 na tela, menor na folha impressa.</summary>
    private double _u = 1;
    private static double s_textScale = 1;
    private const double PrintFactor = 0.58;

    private void DrawPlan(DrawingContext context, FloorPlan plan, bool print, bool includeFurniture, bool dimensions)
    {
        _print = print;
        _schedule = OpeningSchedule.Build(plan);

        // Terreno
        var land = new Rect(ToScreen(0, 0), ToScreen(plan.LandWidth, plan.LandDepth));
        if (!print) context.FillRectangle(LandFill, land);
        if (ShowGrid && !print) DrawGrid(context, plan, land);
        context.DrawRectangle(null, print ? PrintLandPen : LandPen, land);
        DrawLandDimensions(context, plan, land);

        // Pisos das áreas
        foreach (var a in Shapes(plan)) DrawFloor(context, a);

        // Objetos
        if (includeFurniture)
            foreach (var f in plan.Furniture) DrawFurniture(context, f);

        // Paredes e portas
        foreach (var a in Shapes(plan))
        {
            for (var i = 0; i < a.Count; i++) DrawWall(context, a, i);
            foreach (var d in a.Doors.Where(d => a.IsValidSide(d.SideIndex))) DrawDoor(context, a, d, false);
            foreach (var win in a.Windows.Where(w => a.IsValidSide(w.SideIndex))) DrawWindow(context, a, win, false);
            foreach (var v in a.Passages.Where(v => a.IsValidSide(v.SideIndex))) DrawPassage(context, a, v, false);
            foreach (var g in a.Gates.Where(g => a.IsValidSide(g.SideIndex))) DrawGate(context, a, g, false);
        }

        // Cotas
        if (dimensions)
        {
            DrawExternalDimensions(context, plan);
            foreach (var a in Shapes(plan)) DrawInternalDimensions(context, a);
        }

        // Rótulos, códigos das esquadrias e anotações
        foreach (var a in Shapes(plan)) DrawAreaLabel(context, a);
        if (print || _scale >= 18)
            foreach (var a in Shapes(plan))
            {
                foreach (var d in a.Doors.Where(d => a.IsValidSide(d.SideIndex))) DrawOpeningCode(context, a, d, d.OpensInward);
                foreach (var g in a.Gates.Where(g => a.IsValidSide(g.SideIndex))) DrawOpeningCode(context, a, g, g.OpensInward);
                foreach (var win in a.Windows.Where(w => a.IsValidSide(w.SideIndex))) DrawWindowAnnotation(context, a, win);
            }
        if (includeFurniture)
            foreach (var f in plan.Furniture.Where(f => !string.IsNullOrWhiteSpace(f.Label)))
                DrawText(context, f.Label, ToScreen(LocalToWorld(f, f.Width / 2, f.Height / 2)), 11, TextBrush, true);
    }

    /// <summary>Cor e textura do piso. Na folha impressa vai só a textura, em cinza claro.</summary>
    private void DrawFloor(DrawingContext c, Area a)
    {
        var shape = PolygonGeometry(a.Points);
        c.DrawGeometry(_print ? Brushes.White : GetBrush(a.Color), null, shape);
        if (a.Floor == FloorType.Liso || FloorPattern.CellSize(a.Floor) * _scale < 2.5 * _u) return;

        var bounds = new Rect(a.X, a.Y, a.BoundsWidth, a.BoundsHeight);
        // Na tela, só a parte visível: com muito zoom o resto seria desenhado à toa
        var view = _print ? bounds : bounds.Intersect(new Rect(ToWorld(new Point(0, 0)), ToWorld(new Point(Bounds.Width, Bounds.Height))));
        if (FloorPattern.Build(a.Floor, bounds, view, ToScreen) is not { } pattern) return;
        using (c.PushGeometryClip(shape))
            c.DrawGeometry(null, _print ? PrintFloorPen : FloorPen, pattern);

        // Na folha, abre um claro na textura sob o rótulo; fica embaixo dos objetos, para não cobri-los
        if (_print && LabelPlateRect(a) is { } plate) c.FillRectangle(Brushes.White, plate);
    }

    private void DrawGuides(DrawingContext c)
    {
        if (_guides.Count == 0) return;
        foreach (var g in _guides)
        {
            if (g.Vertical)
            {
                var x = ToScreen(g.Pos, 0).X;
                c.DrawLine(GuidePen, new Point(x, 0), new Point(x, Bounds.Height));
            }
            else
            {
                var y = ToScreen(0, g.Pos).Y;
                c.DrawLine(GuidePen, new Point(0, y), new Point(Bounds.Width, y));
            }
        }
    }

    private IBrush GetBrush(string hex)
    {
        if (_brushCache.TryGetValue(hex, out var b)) return b;
        b = Color.TryParse(hex, out var c) ? new SolidColorBrush(c) : Brushes.White;
        _brushCache[hex] = b;
        return b;
    }

    private void DrawGrid(DrawingContext c, FloorPlan plan, Rect land)
    {
        double major = 1;
        while (major * _scale < 12) major *= 5;
        var minor = major / 2;
        var drawMinor = minor * _scale >= 10;

        using (c.PushClip(land))
        {
            var step = drawMinor ? minor : major;
            for (var x = step; x < plan.LandWidth; x += step)
            {
                var isMajor = Math.Abs(x / major - Math.Round(x / major)) < 1e-6;
                var sx = ToScreen(x, 0).X;
                c.DrawLine(isMajor ? GridMajor : GridMinor, new Point(sx, land.Top), new Point(sx, land.Bottom));
            }
            for (var y = step; y < plan.LandDepth; y += step)
            {
                var isMajor = Math.Abs(y / major - Math.Round(y / major)) < 1e-6;
                var sy = ToScreen(0, y).Y;
                c.DrawLine(isMajor ? GridMajor : GridMinor, new Point(land.Left, sy), new Point(land.Right, sy));
            }
        }
    }

    private void DrawLandDimensions(DrawingContext c, FloorPlan plan, Rect land)
    {
        DrawText(c, FormatMeters(plan.LandWidth), new Point(land.Center.X, land.Top - 14 * _u), 12, SubTextBrush, true);
        DrawText(c, FormatMeters(plan.LandWidth) + " (frente)", new Point(land.Center.X, land.Bottom + 14 * _u), 12, SubTextBrush, true);
        var ft = MakeText(FormatMeters(plan.LandDepth), 12, SubTextBrush, true);
        using (c.PushTransform(Matrix.CreateTranslation(-ft.Width / 2, -ft.Height / 2) *
                               Matrix.CreateRotation(-Math.PI / 2) *
                               Matrix.CreateTranslation(land.Left - 14 * _u, land.Center.Y)))
            c.DrawText(ft, new Point(0, 0));
    }

    private WallInfo Info(Area a, int side) => WallSpec.Resolve(Plan, a, side);

    private (Point Start, Vector Axis, Vector Inward) WallLine(Area a, int side) => WallGeometry.Line(Plan, a, side);

    private WallFaces Faces(Area a, int side) => WallGeometry.Faces(Plan, a, side);

    private void DrawWall(DrawingContext c, Area a, int side)
    {
        var info = Info(a, side);
        var len = a.SideLength(side);
        if (len <= 1e-6) return;

        if (info.Type == WallType.Aberto || info.Thickness <= 0)
        {
            var (p, q) = a.Edge(side);
            c.DrawLine(new Pen(OpenBrush, 1, new DashStyle([4, 4], 0)), ToScreen(p), ToScreen(q));
            return;
        }

        var brush = info.Type == WallType.Muro ? FenceBrush : WallBrush;
        // O contorno fino garante que paredes finas continuem visíveis com pouco zoom
        var outline = new Pen(brush, 0.8 * _u);
        var f = Faces(a, side);

        // Segmentos de parede, deixando livres os vãos de portas e janelas
        var pos = 0.0;
        foreach (var (s, e) in WallGaps(a, side).Append((len, len)))
        {
            if (s > pos + 1e-6)
            {
                var atStart = pos <= 1e-9;
                var atEnd = s >= len - 1e-9;
                Point[] quad =
                [
                    f.Outer + f.Axis * (atStart ? f.OuterStart : pos),
                    f.Outer + f.Axis * (atEnd ? f.OuterEnd : s),
                    f.Inner + f.Axis * (atEnd ? f.InnerEnd : s),
                    f.Inner + f.Axis * (atStart ? f.InnerStart : pos)
                ];
                c.DrawGeometry(brush, outline, PolygonGeometry(quad));
                if (info.Type == WallType.Muro)
                {
                    // Muro: traço claro no eixo para diferenciar da parede
                    var mid = (f.Outer + f.Inner) / 2;
                    c.DrawLine(new Pen(Brushes.White, 0.8 * _u, new DashStyle([3, 2], 0)),
                        ToScreen(mid + f.Axis * pos), ToScreen(mid + f.Axis * s));
                }
            }
            pos = Math.Max(pos, e);
        }
    }

    /// <summary>Polígono (em metros) convertido para a tela.</summary>
    private StreamGeometry PolygonGeometry(IReadOnlyList<Point> world)
    {
        var g = new StreamGeometry();
        using var ctx = g.Open();
        ctx.BeginFigure(ToScreen(world[0]), true);
        for (var i = 1; i < world.Count; i++) ctx.LineTo(ToScreen(world[i]));
        ctx.EndFigure(true);
        return g;
    }

    /// <summary>Retângulo orientado ao longo de uma parede: de <paramref name="p0"/> a <paramref name="p1"/>, com meia espessura <paramref name="half"/> para cada lado.</summary>
    private StreamGeometry BandGeometry(Point p0, Point p1, Vector half) =>
        PolygonGeometry([p0 - half, p1 - half, p1 + half, p0 + half]);

    private void DrawDoor(DrawingContext c, Area a, Door d, bool selected)
    {
        var (start, axis, inward) = WallLine(a, d.SideIndex);
        var (s, e) = OpeningSpan(a, d);
        var width = e - s;
        if (width <= 0) return;
        if (!d.IsSwing)
        {
            DrawSlidingDoor(c, a, d, selected);
            return;
        }

        var normal = d.OpensInward ? inward : -inward;
        var p0 = start + axis * s;
        var p1 = start + axis * e;
        var hinge = d.HingeAtStart ? p0 : p1;
        var other = d.HingeAtStart ? p1 : p0;
        var tip = hinge + normal * width;

        var brush = selected ? SelectBrush : DoorBrush;
        var leafPen = new Pen(brush, (selected ? 3 : 2.5) * _u);
        var arcPen = new Pen(brush, 1, new DashStyle([4, 3], 0));

        var sh = ToScreen(hinge);
        var st = ToScreen(tip);
        var so = ToScreen(other);

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            var va = st - sh;
            var vb = so - sh;
            var cross = va.X * vb.Y - va.Y * vb.X;
            ctx.BeginFigure(st, false);
            ctx.ArcTo(so, new Size(width * _scale, width * _scale), 0, false,
                cross > 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
            ctx.EndFigure(false);
        }
        if (selected)
        {
            c.DrawGeometry(SelectFill, null, PolygonGeometry([p0, p1, p1 + normal * width, p0 + normal * width]));
        }
        c.DrawGeometry(null, arcPen, g);
        c.DrawLine(leafPen, sh, st);
        c.DrawLine(new Pen(brush, 1), ToScreen(p0), ToScreen(p1));
    }

    /// <summary>Porta de correr. Traço cheio: folhas fechadas; tracejado: folhas abertas, rentes à parede.</summary>
    private void DrawSlidingDoor(DrawingContext c, Area a, Door d, bool selected)
    {
        const double thickness = 0.04;
        var (start, axis, inward) = WallLine(a, d.SideIndex);
        var (s, e) = OpeningSpan(a, d);
        var width = e - s;
        var depth = WindowDepth(a, d.SideIndex);
        var half = inward * (depth / 2);
        var p0 = start + axis * s;
        var p1 = start + axis * e;

        if (selected) c.DrawGeometry(SelectFill, null, BandGeometry(p0, p1, half));

        var brush = selected ? SelectBrush : DoorBrush;
        var thin = new Pen(brush, selected ? 1.8 : 1.2);

        // Laterais do vão
        c.DrawLine(thin, ToScreen(p0 - half), ToScreen(p0 + half));
        c.DrawLine(thin, ToScreen(p1 - half), ToScreen(p1 + half));

        if (d.Type == DoorType.CorrerAlternada)
        {
            // Duas folhas dentro do vão, em trilhos paralelos, com um pequeno transpasse no meio
            var off = inward * (thickness / 2 + 0.005);
            var leafHalf = inward * (thickness / 2);
            var leaf = axis * (width * 0.525);
            c.DrawGeometry(Brushes.White, thin, BandGeometry(p0 + off, p0 + leaf + off, leafHalf));
            c.DrawGeometry(Brushes.White, thin, BandGeometry(p1 - leaf - off, p1 - off, leafHalf));
            return;
        }

        var normal = d.OpensInward ? inward : -inward;
        var face = normal * (depth / 2);
        if (d.Type == DoorType.CorrerCentral)
        {
            var mid = p0 + axis * (width / 2);
            DrawSlidingLeaf(c, brush, thin, p0 + face, mid + face, normal, -axis, thickness);
            DrawSlidingLeaf(c, brush, thin, mid + face, p1 + face, normal, axis, thickness);
        }
        else
        {
            DrawSlidingLeaf(c, brush, thin, p0 + face, p1 + face, normal, d.SlidesToStart ? -axis : axis, thickness);
        }
    }

    /// <summary>
    /// Folha de correr rente à face da parede, de <paramref name="p0"/> a <paramref name="p1"/> (sobre a face): fechada em
    /// traço cheio, aberta em tracejado, ao lado do vão, e a seta do sentido de abertura <paramref name="dir"/>.
    /// </summary>
    private void DrawSlidingLeaf(DrawingContext c, IBrush brush, Pen thin, Point p0, Point p1, Vector normal, Vector dir, double thickness)
    {
        var width = Math.Abs(Polygon.Dot(p1 - p0, dir));
        var dashed = new Pen(brush, 1, new DashStyle([4, 3], 0));
        var track = normal * (thickness / 2 + 0.03);
        var leafHalf = normal * (thickness / 2);
        var slide = dir * width;
        c.DrawGeometry(Brushes.White, thin, BandGeometry(p0 + track, p1 + track, leafHalf));
        c.DrawGeometry(null, dashed, BandGeometry(p0 + track + slide, p1 + track + slide, leafHalf));

        // Seta do sentido de abertura
        var mid = p0 + (p1 - p0) / 2 + track + normal * 0.25;
        var tail = mid - dir * (width * 0.2);
        var tip = mid + dir * (width * 0.2);
        var head = Math.Min(0.18, width * 0.1);
        c.DrawLine(thin, ToScreen(tail), ToScreen(tip));
        c.DrawLine(thin, ToScreen(tip), ToScreen(tip - dir * head + normal * (head / 2)));
        c.DrawLine(thin, ToScreen(tip), ToScreen(tip - dir * head - normal * (head / 2)));
    }

    /// <summary>
    /// Vão livre: o corte na parede já vem de <see cref="WallGaps"/>; aqui ficam as laterais do vão (arremate das
    /// faces da parede) e a verga, que está acima do plano de corte, tracejada nas duas faces.
    /// </summary>
    private void DrawPassage(DrawingContext c, Area a, Passage v, bool selected)
    {
        var (start, axis, inward) = WallLine(a, v.SideIndex);
        var (s, e) = OpeningSpan(a, v);
        if (e - s <= 0) return;

        var half = inward * (WindowDepth(a, v.SideIndex) / 2);
        var p0 = start + axis * s;
        var p1 = start + axis * e;

        if (selected)
            c.DrawGeometry(SelectFill, null, BandGeometry(p0, p1, half));

        var brush = selected ? SelectBrush : WallBrush;
        var jamb = new Pen(brush, selected ? 1.8 : 1.2);
        var lintel = new Pen(brush, 1, new DashStyle([4, 3], 0));

        c.DrawLine(jamb, ToScreen(p0 - half), ToScreen(p0 + half));
        c.DrawLine(jamb, ToScreen(p1 - half), ToScreen(p1 + half));
        c.DrawLine(lintel, ToScreen(p0 - half), ToScreen(p1 - half));
        c.DrawLine(lintel, ToScreen(p0 + half), ToScreen(p1 + half));
    }

    /// <summary>
    /// Portão de veículos. Traço cheio: folha fechada (ou as folhas de giro abertas, como nas portas);
    /// tracejado: posição aberta, projeção da folha no alto ou caixa do rolo.
    /// </summary>
    private void DrawGate(DrawingContext c, Area a, Gate g, bool selected)
    {
        var (start, axis, inward) = WallLine(a, g.SideIndex);
        var (s, e) = OpeningSpan(a, g);
        var width = e - s;
        if (width <= 0) return;

        var half = inward * (WindowDepth(a, g.SideIndex) / 2);
        var normal = g.OpensInward ? inward : -inward;
        var face = g.OpensInward ? half : -half;
        var p0 = start + axis * s;
        var p1 = start + axis * e;

        if (selected) c.DrawGeometry(SelectFill, null, BandGeometry(p0, p1, half));

        var brush = selected ? SelectBrush : DoorBrush;
        var thin = new Pen(brush, selected ? 1.8 : 1.2);
        var leaf = new Pen(brush, (selected ? 3 : 2.5) * _u);
        var dashed = new Pen(brush, 1, new DashStyle([4, 3], 0));

        // Laterais do vão
        c.DrawLine(thin, ToScreen(p0 - half), ToScreen(p0 + half));
        c.DrawLine(thin, ToScreen(p1 - half), ToScreen(p1 + half));

        switch (g.Type)
        {
            case GateType.Deslizante:
                // Folha rente à face da parede; aberta, ocupa o trecho ao lado do vão
                DrawSlidingLeaf(c, brush, thin, p0 + face, p1 + face, normal, g.SlidesToStart ? -axis : axis, 0.06);
                break;
            case GateType.Basculante:
                // Aberta, a folha fica na horizontal, no alto: a projeção tem a altura do portão
                c.DrawLine(leaf, ToScreen(p0), ToScreen(p1));
                c.DrawGeometry(null, dashed, PolygonGeometry([p0, p1, p1 + normal * g.Height, p0 + normal * g.Height]));
                break;
            case GateType.Abrir:
            {
                var r = width / 2;
                var center = p0 + axis * r;
                c.DrawLine(thin, ToScreen(p0), ToScreen(p1));
                foreach (var hinge in new[] { p0, p1 })
                {
                    var (sh, st, sc) = (ToScreen(hinge), ToScreen(hinge + normal * r), ToScreen(center));
                    var (va, vb) = (st - sh, sc - sh);
                    var arc = new StreamGeometry();
                    using (var ctx = arc.Open())
                    {
                        ctx.BeginFigure(st, false);
                        ctx.ArcTo(sc, new Size(r * _scale, r * _scale), 0, false,
                            va.X * vb.Y - va.Y * vb.X > 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
                        ctx.EndFigure(false);
                    }
                    c.DrawGeometry(null, dashed, arc);
                    c.DrawLine(leaf, sh, st);
                }
                break;
            }
            case GateType.Enrolar:
            {
                // Esteira fechada no eixo e caixa do rolo, no alto, junto à face
                const double box = 0.30;
                c.DrawLine(leaf, ToScreen(p0), ToScreen(p1));
                c.DrawGeometry(null, dashed,
                    PolygonGeometry([p0 + face, p1 + face, p1 + face + normal * box, p0 + face + normal * box]));
                break;
            }
        }
    }

    private double WindowDepth(Area a, int side) => WallGeometry.OpeningDepth(Plan, a, side);

    private void DrawWindow(DrawingContext c, Area a, WallWindow win, bool selected)
    {
        var (start, axis, inward) = WallLine(a, win.SideIndex);
        var (s, e) = OpeningSpan(a, win);
        var len = e - s;
        if (len <= 0) return;

        var t = WindowDepth(a, win.SideIndex);
        var half = inward * (t / 2);
        var p0 = start + axis * s;
        var p1 = start + axis * e;
        var mid = start + axis * ((s + e) / 2);

        c.DrawGeometry(selected ? SelectFill : Brushes.White, null, BandGeometry(p0, p1, half));

        // Janela alta (acima do plano de corte) fica tracejada
        var brush = selected ? SelectBrush : WindowBrush;
        var dash = win.IsHigh ? new DashStyle([4, 3], 0) : null;
        var pen = new Pen(brush, selected ? 1.8 : 1.2, dash);
        var glass = new Pen(brush, selected ? 2 : 1.5, dash);

        // Faces da parede (peitoril) e laterais do vão
        c.DrawLine(pen, ToScreen(p0 - half), ToScreen(p1 - half));
        c.DrawLine(pen, ToScreen(p0 + half), ToScreen(p1 + half));
        c.DrawLine(pen, ToScreen(p0 - half), ToScreen(p0 + half));
        c.DrawLine(pen, ToScreen(p1 - half), ToScreen(p1 + half));

        switch (win.Type)
        {
            case WindowType.Correr:
            {
                // Duas folhas sobrepostas, em trilhos diferentes
                var off = inward * (t * 0.15);
                c.DrawLine(glass, ToScreen(p0 + off), ToScreen(p0 + axis * (len * 0.55) + off));
                c.DrawLine(glass, ToScreen(p1 - axis * (len * 0.55) - off), ToScreen(p1 - off));
                break;
            }
            case WindowType.Abrir:
            {
                // Vidro ao centro e as duas folhas abrindo para dentro
                c.DrawLine(glass, ToScreen(p0), ToScreen(p1));
                var leaf = Math.Min(len / 2, 0.6);
                var leafPen = new Pen(brush, 1, new DashStyle([3, 2], 0));
                c.DrawLine(leafPen, ToScreen(p0 + half), ToScreen(p0 + half + inward * leaf + axis * (leaf * 0.35)));
                c.DrawLine(leafPen, ToScreen(p1 + half), ToScreen(p1 + half + inward * leaf - axis * (leaf * 0.35)));
                break;
            }
            case WindowType.Basculante:
                c.DrawLine(glass, ToScreen(p0), ToScreen(p1));
                c.DrawLine(pen, ToScreen(p0 - half), ToScreen(mid + half));
                c.DrawLine(pen, ToScreen(mid + half), ToScreen(p1 - half));
                break;
            default: // Fixa
                c.DrawLine(glass, ToScreen(p0), ToScreen(p1));
                break;
        }
    }

    /// <summary>Anotação "largura × altura / peitoril" do lado de fora da parede.</summary>
    private void DrawWindowAnnotation(DrawingContext c, Area a, WallWindow win)
    {
        var (start, axis, inward) = WallLine(a, win.SideIndex);
        var (s, e) = OpeningSpan(a, win);
        var code = _schedule?.CodeOf(win);
        var ft = MakeText(code != null ? $"{code}  {win.Annotation}" : win.Annotation, 9.5, _print ? DimBrush : WindowBrush);
        var outward = -inward;
        var dist = WindowDepth(a, win.SideIndex) / 2 * _scale + 3 * _u + TextReach(ft, outward);
        var center = ToScreen(start + axis * ((s + e) / 2)) + outward * dist;
        c.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    /// <summary>Código da porta (P1…) ou do portão (PT1…) do lado oposto ao da folha.</summary>
    private void DrawOpeningCode(DrawingContext c, Area a, IWallOpening d, bool opensInward)
    {
        var code = _schedule?.CodeOf(d);
        if (code == null) return;
        var (start, axis, inward) = WallLine(a, d.SideIndex);
        var (s, e) = OpeningSpan(a, d);
        var away = opensInward ? -inward : inward;
        var ft = MakeText(code, 9.5, _print ? DimBrush : DoorBrush, true);
        var dist = WindowDepth(a, d.SideIndex) / 2 * _scale + 3 * _u + TextReach(ft, away);
        var center = ToScreen(start + axis * ((s + e) / 2)) + away * dist;
        c.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    /// <summary>Quanto o texto (centralizado) se estende na direção <paramref name="dir"/>: para afastá-lo da parede.</summary>
    private static double TextReach(FormattedText ft, Vector dir) => (Math.Abs(dir.X) * ft.Width + Math.Abs(dir.Y) * ft.Height) / 2;

    #region Cotas

    private const double DimFont = 9.5;
    private const double DimSpacing = 17;

    private static string Fmt(double v) => v.ToString("0.00", CultureInfo.CurrentCulture);

    /// <summary>
    /// Faces (externa e interna) da parede de um lado alinhado a um eixo, na coordenada perpendicular a ela
    /// (x para lados verticais, y para horizontais).
    /// </summary>
    private IEnumerable<double> FacesOf(Area a, int side)
    {
        var info = Info(a, side);
        var vertical = a.IsVertical(side);
        var p = a.Vertex(side);
        var edge = vertical ? p.X : p.Y;
        var inSign = vertical ? a.Inward(side).X : a.Inward(side).Y;
        if (info.Thickness <= 0) return [edge];
        return [edge - inSign * info.Outer, edge + inSign * info.Inner];
    }

    private static List<double> Distinct(IEnumerable<double> pts)
    {
        var list = new List<double>();
        foreach (var p in pts.OrderBy(p => p))
            if (list.Count == 0 || p - list[^1] > 0.02) list.Add(Math.Round(p, 4));
        return list;
    }

    /// <summary>
    /// Cadeias de cotas externas da edificação (áreas com pelo menos uma parede), acima e à esquerda:
    /// 1ª linha os vãos de portas e janelas da fachada, 2ª as paredes e ambientes, 3ª o total.
    /// Lados inclinados da edificação ganham uma cota alinhada à face externa.
    /// </summary>
    private void DrawExternalDimensions(DrawingContext c, FloorPlan plan)
    {
        var building = Shapes(plan).Where(WallSpec.IsBuilding).ToList();
        if (building.Count == 0) return;

        // Faces dos lados alinhados aos eixos e, para o total, os extremos da face externa
        // (que também cobrem os lados inclinados)
        var xFaces = new List<double>();
        var yFaces = new List<double>();
        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        foreach (var a in building)
            for (var i = 0; i < a.Count; i++)
            {
                if (a.IsVertical(i)) xFaces.AddRange(FacesOf(a, i));
                else if (a.IsHorizontal(i)) yFaces.AddRange(FacesOf(a, i));
                var f = Faces(a, i);
                foreach (var p in new[] { f.Outer + f.Axis * f.OuterStart, f.Outer + f.Axis * f.OuterEnd })
                {
                    (minX, maxX) = (Math.Min(minX, p.X), Math.Max(maxX, p.X));
                    (minY, maxY) = (Math.Min(minY, p.Y), Math.Max(maxY, p.Y));
                }
            }
        var xs = Distinct(xFaces.Append(minX).Append(maxX));
        var ys = Distinct(yFaces.Append(minY).Append(maxY));
        if (xs.Count < 2 || ys.Count < 2) return;

        // Vãos nas fachadas superior e esquerda (bordas mais externas da edificação)
        var topAxis = building.Min(a => a.Y);
        var leftAxis = building.Min(a => a.X);
        var topOpenings = new List<double>();
        var leftOpenings = new List<double>();
        foreach (var a in building)
        foreach (var o in a.Openings.Where(o => a.IsValidSide(o.SideIndex)))
        {
            var i = o.SideIndex;
            var start = a.Vertex(i);
            var (s, e) = OpeningSpan(a, o);
            var p0 = WallSpec.PointOn(a, i, s);
            var p1 = WallSpec.PointOn(a, i, e);
            // (usa a borda da área, não o eixo deslocado, para reconhecer a fachada)
            if (a.IsHorizontal(i))
            {
                if (Math.Abs(start.Y - topAxis) <= WallSpec.SharedTolerance)
                    topOpenings.AddRange([p0.X, p1.X]);
            }
            else if (a.IsVertical(i) && Math.Abs(start.X - leftAxis) <= WallSpec.SharedTolerance)
                leftOpenings.AddRange([p0.Y, p1.Y]);
        }

        var topFace = ToScreen(0, ys[0]).Y;
        var leftFace = ToScreen(xs[0], 0).X;

        var line = topFace - (DimSpacing + 14) * _u; // espaço para as anotações das janelas
        if (topOpenings.Count > 0)
        {
            DrawChain(c, Distinct(topOpenings.Append(xs[0]).Append(xs[^1])), true, line, topFace);
            line -= DimSpacing * _u;
        }
        DrawChain(c, xs, true, line, topFace);
        DrawChain(c, [xs[0], xs[^1]], true, line - DimSpacing * _u, topFace);

        line = leftFace - (DimSpacing + 14) * _u;
        if (leftOpenings.Count > 0)
        {
            DrawChain(c, Distinct(leftOpenings.Append(ys[0]).Append(ys[^1])), false, line, leftFace);
            line -= DimSpacing * _u;
        }
        DrawChain(c, ys, false, line, leftFace);
        DrawChain(c, [ys[0], ys[^1]], false, line - DimSpacing * _u, leftFace);

        // Lados inclinados externos: cota alinhada à face externa
        foreach (var a in building)
            for (var i = 0; i < a.Count; i++)
            {
                if (a.IsHorizontal(i) || a.IsVertical(i)) continue;
                var info = Info(a, i);
                if (info.Type == WallType.Aberto || (info.Type == WallType.Parede && !info.External)) continue;
                var f = Faces(a, i);
                DrawAligned(c, f.Outer + f.Axis * f.OuterStart, f.Outer + f.Axis * f.OuterEnd, -a.Inward(i),
                    (DimSpacing + 14) * _u, true);
            }
    }

    /// <summary>Cotas internas do ambiente, de face a face das paredes.</summary>
    private void DrawInternalDimensions(DrawingContext c, Area a)
    {
        if (a.UsefulArea <= 0) return;
        var clear = a.ClearPolygon();

        if (a.IsRectangle)
        {
            double x0 = clear.Min(p => p.X), x1 = clear.Max(p => p.X);
            double y0 = clear.Min(p => p.Y), y1 = clear.Max(p => p.Y);
            var tl = ToScreen(x0, y0);
            var br = ToScreen(x1, y1);
            if (br.X - tl.X < 60 * _u || br.Y - tl.Y < 60 * _u) return;
            DrawChain(c, [x0, x1], true, tl.Y + 14 * _u, double.NaN);
            DrawChain(c, [y0, y1], false, tl.X + 14 * _u, double.NaN);
            return;
        }

        // Outras formas: cada face interna recebe a sua cota, alinhada a ela e um pouco para dentro
        if (a.InscribedDiameter * _scale < 50 * _u) return;
        for (var i = 0; i < clear.Count; i++)
        {
            var p = clear[i];
            var q = clear[(i + 1) % clear.Count];
            if (Polygon.Distance(p, q) * _scale < 45 * _u) continue;
            DrawAligned(c, p, q, a.Inward(i), 12 * _u, false);
        }
    }

    /// <summary>
    /// Cota alinhada a um segmento qualquer (em metros), afastada <paramref name="offset"/> pixels na direção
    /// <paramref name="normal"/>, com o texto sempre legível (nunca de cabeça para baixo).
    /// </summary>
    private void DrawAligned(DrawingContext c, Point a, Point b, Vector normal, double offset, bool extension)
    {
        var sa = ToScreen(a);
        var sb = ToScreen(b);
        Vector along = sb - sa;
        var len = along.Length;
        if (len < 1) return;
        var u = along / len;
        var la = sa + normal * offset;
        var lb = sb + normal * offset;

        var pen = new Pen(DimBrush, 0.7 * _u);
        var tick = new Pen(DimBrush, 1.3 * _u);
        var k = 3 * _u;
        c.DrawLine(pen, la - u * (4 * _u), lb + u * (4 * _u));
        if (extension)
        {
            c.DrawLine(pen, sa + normal * k, la + normal * (4 * _u));
            c.DrawLine(pen, sb + normal * k, lb + normal * (4 * _u));
        }
        var t = (u + new Vector(u.Y, -u.X)) * k;
        c.DrawLine(tick, la - t, la + t);
        c.DrawLine(tick, lb - t, lb + t);

        var ft = MakeText(Fmt(Polygon.Distance(a, b)), DimFont, DimBrush);
        var angle = Math.Atan2(u.Y, u.X);
        if (angle >= Math.PI / 2 - 1e-6) angle -= Math.PI;
        else if (angle < -Math.PI / 2 - 1e-6) angle += Math.PI;
        var mid = (la + lb) / 2;
        using (c.PushTransform(Matrix.CreateTranslation(-ft.Width / 2, -ft.Height - 1) *
                               Matrix.CreateRotation(angle) *
                               Matrix.CreateTranslation(mid.X, mid.Y)))
            c.DrawText(ft, new Point(0, 0));
    }

    /// <summary>
    /// Linha de cota com traços oblíquos nos pontos e o valor de cada trecho. <paramref name="linePos"/> é a
    /// coordenada na tela (y para cotas horizontais, x para verticais); com <paramref name="facePos"/>
    /// definido, desenha também as linhas de chamada até perto do objeto.
    /// </summary>
    private void DrawChain(DrawingContext c, List<double> pts, bool horizontal, double linePos, double facePos)
    {
        if (pts.Count < 2) return;
        var pen = new Pen(DimBrush, 0.7 * _u);
        var tick = new Pen(DimBrush, 1.3 * _u);
        var k = 3 * _u;
        Point P(double along, double perp) => horizontal ? new Point(along, perp) : new Point(perp, along);
        double S(double v) => horizontal ? ToScreen(v, 0).X : ToScreen(0, v).Y;

        c.DrawLine(pen, P(S(pts[0]) - 4 * _u, linePos), P(S(pts[^1]) + 4 * _u, linePos));
        var dir = double.IsNaN(facePos) ? 0 : Math.Sign(facePos - linePos);
        foreach (var v in pts)
        {
            var a = S(v);
            if (dir != 0)
                c.DrawLine(pen, P(a, facePos - dir * k), P(a, linePos - dir * 4 * _u));
            c.DrawLine(tick, horizontal ? new Point(a - k, linePos + k) : new Point(linePos - k, a - k),
                horizontal ? new Point(a + k, linePos - k) : new Point(linePos + k, a + k));
        }

        var stagger = false;
        for (var i = 0; i < pts.Count - 1; i++)
        {
            var len = pts[i + 1] - pts[i];
            var ft = MakeText(Fmt(len), DimFont, DimBrush);
            var a0 = S(pts[i]);
            var a1 = S(pts[i + 1]);
            var fits = Math.Abs(a1 - a0) >= ft.Width + 4 * _u;
            // Trechos curtos (como a espessura de parede) alternam a altura do texto para não sobrepor
            var lift = fits ? 0 : (stagger ? ft.Height : 0);
            stagger = !fits && !stagger;
            var mid = (a0 + a1) / 2;
            if (horizontal)
                c.DrawText(ft, new Point(mid - ft.Width / 2, linePos - ft.Height - 1 - lift));
            else
            {
                using (c.PushTransform(Matrix.CreateTranslation(-ft.Width / 2, -ft.Height - 1 - lift) *
                                       Matrix.CreateRotation(-Math.PI / 2) *
                                       Matrix.CreateTranslation(linePos, mid)))
                    c.DrawText(ft, new Point(0, 0));
            }
        }
    }

    #endregion

    #region Norte e escala gráfica

    /// <summary>Indicação do Norte: círculo com seta apontando para o Norte (ângulo em graus, horário a partir do topo).</summary>
    public static void DrawNorthArrow(DrawingContext c, Point center, double r, double angle)
    {
        var pen = new Pen(DimBrush, Math.Max(0.6, r / 18));
        c.DrawEllipse(Brushes.White, pen, center, r, r);
        var m = Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateTranslation(center.X, center.Y);
        using (c.PushTransform(m))
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(0, -r * 0.85), true);
                ctx.LineTo(new Point(r * 0.32, r * 0.55));
                ctx.LineTo(new Point(0, r * 0.3));
                ctx.LineTo(new Point(-r * 0.32, r * 0.55));
                ctx.EndFigure(true);
            }
            c.DrawGeometry(DimBrush, null, g);
            var ft = MakeText("N", r * 0.6, DimBrush, true);
            c.DrawText(ft, new Point(-ft.Width / 2, -r - ft.Height - 1));
        }
    }

    /// <summary>Escala gráfica: segmentos alternados preto/branco com as distâncias em metros.</summary>
    public static void DrawScaleBar(DrawingContext c, Point origin, double unitsPerMeter, double segmentMeters, int segments, double fontSize, string? caption)
    {
        var segW = segmentMeters * unitsPerMeter;
        var h = Math.Max(3, fontSize * 0.45);
        var pen = new Pen(DimBrush, 0.6);
        for (var i = 0; i < segments; i++)
            c.DrawRectangle(i % 2 == 0 ? DimBrush : Brushes.White, pen, new Rect(origin.X + i * segW, origin.Y, segW, h));
        for (var i = 0; i <= segments; i++)
        {
            var ft = MakeText((i * segmentMeters).ToString("0.##", CultureInfo.CurrentCulture), fontSize, DimBrush);
            c.DrawText(ft, new Point(origin.X + i * segW - ft.Width / 2, origin.Y + h + 1));
        }
        var unit = MakeText("m", fontSize, DimBrush);
        c.DrawText(unit, new Point(origin.X + segments * segW + 8, origin.Y + h + 1));
        if (caption != null)
        {
            var ft = MakeText(caption, fontSize, DimBrush, true);
            c.DrawText(ft, new Point(origin.X, origin.Y - ft.Height - 2));
        }
    }

    /// <summary>Escolhe um tamanho "redondo" de segmento para a escala gráfica.</summary>
    public static double NiceSegment(double targetMeters)
    {
        double[] nice = [0.1, 0.2, 0.25, 0.5, 1, 2, 2.5, 5, 10, 20, 25, 50, 100];
        return nice.OrderBy(n => Math.Abs(Math.Log(n / targetMeters))).First();
    }

    private void DrawScreenScaleBar(DrawingContext c)
    {
        var seg = NiceSegment(30 / _scale);
        DrawScaleBar(c, new Point(16, Bounds.Height - 30), _scale, seg, 4, 10, null);
    }

    #endregion

    private void DrawFurniture(DrawingContext c, FurnitureItem f)
    {
        if (f.Width <= 0 || f.Height <= 0) return;
        var m = Matrix.CreateTranslation(-f.Width / 2, -f.Height / 2) *
                Matrix.CreateRotation(f.Rotation * Math.PI / 180) *
                Matrix.CreateTranslation(f.X + f.Width / 2, f.Y + f.Height / 2) *
                Matrix.CreateScale(_scale, _scale) *
                Matrix.CreateTranslation(_offset.X, _offset.Y);
        using (c.PushTransform(m))
            FurnitureRenderer.Draw(c, f.Type, f.Width, f.Height, 1 / _scale);
    }

    /// <summary>Fundo do rótulo da área, ou null se ela é pequena demais para ter rótulo.</summary>
    private Rect? LabelPlateRect(Area a)
    {
        var (anchor, radius) = a.LabelAnchor();
        if (radius * _scale < 15 * _u) return null;
        var center = ToScreen(anchor);
        var width = Math.Max(MakeText(a.Name, 13, TextBrush, true).Width, 70 * _u) + 12 * _u;
        return new Rect(center.X - width / 2, center.Y - 24 * _u, width, (a.IsRectangle ? 48 : 34) * _u);
    }

    private void DrawAreaLabel(DrawingContext c, Area a)
    {
        // O rótulo fica no centro do maior círculo inscrito: sempre dentro, mesmo em formas em L
        var (anchor, radius) = a.LabelAnchor();
        if (radius * _scale < 15 * _u) return;
        var center = ToScreen(anchor);
        var dims = a.IsRectangle ? $"{Fmt(a.ClearWidth)} × {Fmt(a.ClearHeight)}" : null;
        if (!_print && LabelPlateRect(a) is { } plate) c.DrawRectangle(LabelPlate, null, plate, 4, 4);
        DrawText(c, a.Name, center + new Vector(0, -14 * _u), 13, TextBrush, true);
        DrawText(c, $"A = {Fmt(a.UsefulArea)} m²", center + new Vector(0, 2 * _u), 11, SubTextBrush);
        if (dims != null) DrawText(c, dims, center + new Vector(0, 16 * _u), 10, SubTextBrush);
    }

    private void DrawSelection(DrawingContext c, FloorPlan plan)
    {
        switch (SelectedItem)
        {
            case Area { Count: >= 3 } a:
            {
                c.DrawGeometry(SelectFill, SelectPen, PolygonGeometry(a.Points));
                for (var i = 0; i < a.Count; i++)
                {
                    var (p, q) = a.Edge(i);
                    var sp = ToScreen(p);
                    var sq = ToScreen(q);
                    var mid = (sp + sq) / 2;

                    // Número do lado (é a referência das portas e janelas), um pouco para dentro
                    var ft = MakeText((i + 1).ToString(), 10, SelectBrush, true);
                    var at = mid + a.Inward(i) * (TextReach(ft, a.Inward(i)) + 12);
                    var badge = new Rect(at.X - ft.Width / 2 - 3, at.Y - ft.Height / 2 - 1, ft.Width + 6, ft.Height + 2);
                    c.DrawRectangle(Brushes.White, new Pen(SelectBrush, 1), badge, 3, 3);
                    c.DrawText(ft, new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2));

                    // Ponto do meio: arraste para criar um vértice novo
                    if (Polygon.Distance(sp, sq) > 4 * HandleSize)
                        c.DrawEllipse(Brushes.White, new Pen(SelectBrush, 1.5), mid, HandleSize / 2 - 1, HandleSize / 2 - 1);
                }
                foreach (var v in a.Points) DrawHandle(c, ToScreen(v));
                break;
            }
            case FurnitureItem f:
            {
                var pts = new[] { (0.0, 0.0), (f.Width, 0.0), (f.Width, f.Height), (0.0, f.Height) }
                    .Select(p => LocalToWorld(f, p.Item1, p.Item2)).ToArray();
                c.DrawGeometry(SelectFill, SelectPen, PolygonGeometry(pts));
                DrawHandle(c, ToScreen(pts[2]));
                break;
            }
            case Door d when plan.FindAreaOf(d) is { } area && area.IsValidSide(d.SideIndex):
                DrawDoor(c, area, d, true);
                break;
            case WallWindow win when plan.FindAreaOf(win) is { } area && area.IsValidSide(win.SideIndex):
                DrawWindow(c, area, win, true);
                break;
            case Passage v when plan.FindAreaOf(v) is { } area && area.IsValidSide(v.SideIndex):
                DrawPassage(c, area, v, true);
                break;
            case Gate g when plan.FindAreaOf(g) is { } area && area.IsValidSide(g.SideIndex):
                DrawGate(c, area, g, true);
                break;
        }
    }

    private static void DrawHandle(DrawingContext c, Point p) =>
        c.DrawRectangle(Brushes.White, new Pen(SelectBrush, 2),
            new Rect(p.X - HandleSize / 2, p.Y - HandleSize / 2, HandleSize, HandleSize));

    private static FormattedText MakeText(string text, double size, IBrush brush, bool bold = false) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold ? Bold : Regular, size * s_textScale, brush);

    private static void DrawText(DrawingContext c, string text, Point center, double size, IBrush brush, bool bold = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        var ft = MakeText(text, size, brush, bold);
        c.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    private static string FormatMeters(double v) => Fmt(v) + " m";

    #endregion

    #region Seleção

    /// <summary>Ponto dentro do retângulo orientado ao longo de uma parede (coordenadas ao longo e perpendiculares a ela).</summary>
    private static bool InBand(Point w, Point origin, Vector axis, Vector normal, double a0, double a1, double n0, double n1, double tol)
    {
        var d = w - origin;
        var t = Polygon.Dot(d, axis);
        var n = Polygon.Dot(d, normal);
        return t >= Math.Min(a0, a1) - tol && t <= Math.Max(a0, a1) + tol &&
               n >= Math.Min(n0, n1) - tol && n <= Math.Max(n0, n1) + tol;
    }

    private object? HitTest(Point w)
    {
        var plan = Plan;
        if (plan == null) return null;

        foreach (var f in plan.Furniture.Reverse())
        {
            var l = WorldToLocal(f, w);
            if (l.X >= 0 && l.Y >= 0 && l.X <= f.Width && l.Y <= f.Height) return f;
        }

        var tolerance = 6 / _scale;
        var areas = Shapes(plan).Reverse().ToList();

        // Janelas, vãos, portões e portas de correr: faixa da espessura da parede
        foreach (var a in areas)
        foreach (var o in a.Windows.Cast<IWallOpening>().Concat(a.Passages).Concat(a.Gates)
                     .Concat(a.Doors.Where(d => !d.IsSwing)).Where(o => a.IsValidSide(o.SideIndex)))
        {
            var (start, axis, inward) = WallLine(a, o.SideIndex);
            var (s, e) = OpeningSpan(a, o);
            var half = Math.Max(WindowDepth(a, o.SideIndex), 0.15) / 2;
            if (InBand(w, start, axis, inward, s, e, -half, half, tolerance)) return o;
        }

        // Portas de giro: área de giro da folha
        foreach (var a in areas)
        foreach (var d in a.Doors.Where(d => d.IsSwing && a.IsValidSide(d.SideIndex)))
        {
            var (start, axis, inward) = WallLine(a, d.SideIndex);
            var (s, e) = OpeningSpan(a, d);
            var reach = d.OpensInward ? e - s : -(e - s);
            if (InBand(w, start, axis, inward, s, e, 0, reach, tolerance)) return d;
        }

        foreach (var a in areas)
            if (a.Contains(w) || Polygon.DistanceToBoundary(a.Points, w) <= tolerance)
                return a;

        return null;
    }

    /// <summary>Vértice da área selecionada sob o cursor (posição na tela), ou -1.</summary>
    private int VertexAt(Area a, Point screen)
    {
        for (var i = a.Count - 1; i >= 0; i--)
        {
            var v = ToScreen(a.Vertex(i));
            if (Math.Abs(v.X - screen.X) <= HandleSize && Math.Abs(v.Y - screen.Y) <= HandleSize) return i;
        }
        return -1;
    }

    /// <summary>Lado cujo ponto do meio está sob o cursor, ou -1.</summary>
    private int MidpointAt(Area a, Point screen)
    {
        for (var i = 0; i < a.Count; i++)
        {
            var (p, q) = a.Edge(i);
            var sp = ToScreen(p);
            var sq = ToScreen(q);
            if (Polygon.Distance(sp, sq) <= 4 * HandleSize) continue;
            if (Polygon.Distance((sp + sq) / 2, screen) <= HandleSize * 0.75) return i;
        }
        return -1;
    }

    /// <summary>Lado sob o cursor (a poucos pixels da linha), ou -1.</summary>
    private int EdgeAt(Area a, Point screen)
    {
        var best = -1;
        var bestD = 5.0;
        for (var i = 0; i < a.Count; i++)
        {
            var (p, q) = a.Edge(i);
            var d = Polygon.DistanceToSegment(screen, ToScreen(p), ToScreen(q));
            if (d <= bestD) (best, bestD) = (i, d);
        }
        return best;
    }

    private Point? FurnitureHandle => SelectedItem is FurnitureItem f ? ToScreen(LocalToWorld(f, f.Width, f.Height)) : null;

    private bool IsOnFurnitureHandle(Point screen) =>
        FurnitureHandle is { } h && Math.Abs(h.X - screen.X) <= HandleSize && Math.Abs(h.Y - screen.Y) <= HandleSize;

    #endregion

    #region Magnetismo

    private static (double MinX, double MinY, double MaxX, double MaxY) ItemBounds(FurnitureItem f)
    {
        var pts = new[] { LocalToWorld(f, 0, 0), LocalToWorld(f, f.Width, 0), LocalToWorld(f, f.Width, f.Height), LocalToWorld(f, 0, f.Height) };
        return (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
    }

    /// <summary>
    /// Monta as linhas de alinhamento para o item que começa a ser arrastado. Para vértices e lados de uma área,
    /// <paramref name="fixedVertices"/> diz quais vértices da própria área continuam parados e servem de referência
    /// (alinhar um vértice com outro da mesma área é o jeito de fazer ângulos retos).
    /// </summary>
    private void CollectTargets(object item, IEnumerable<int>? fixedVertices = null)
    {
        _targetsX.Clear();
        _targetsY.Clear();
        _guides.Clear();
        var plan = Plan;
        if (plan == null) return;
        const double inf = double.PositiveInfinity;

        // Limites do terreno
        _targetsX.Add(new(0, -inf, inf));
        _targetsX.Add(new(plan.LandWidth, -inf, inf));
        _targetsY.Add(new(0, -inf, inf));
        _targetsY.Add(new(plan.LandDepth, -inf, inf));

        if (item is Area self)
        {
            // Áreas: alinham com os vértices (eixo das paredes) das outras áreas, em qualquer lugar da planta
            foreach (var a in Shapes(plan).Where(a => a != self))
            foreach (var v in a.Points)
            {
                _targetsX.Add(new(v.X, -inf, inf));
                _targetsY.Add(new(v.Y, -inf, inf));
            }
            foreach (var i in fixedVertices ?? [])
            {
                var v = self.Vertex(i);
                _targetsX.Add(new(v.X, -inf, inf));
                _targetsY.Add(new(v.Y, -inf, inf));
            }
        }
        else if (item is FurnitureItem me)
        {
            // Objetos: encostam nas faces internas/externas das paredes alinhadas aos eixos (só onde a parede existe)
            foreach (var a in Shapes(plan))
                for (var i = 0; i < a.Count; i++)
                {
                    var (p, q) = a.Edge(i);
                    if (a.IsVertical(i))
                        foreach (var f in FacesOf(a, i)) _targetsX.Add(new(f, Math.Min(p.Y, q.Y), Math.Max(p.Y, q.Y)));
                    else if (a.IsHorizontal(i))
                        foreach (var f in FacesOf(a, i)) _targetsY.Add(new(f, Math.Min(p.X, q.X), Math.Max(p.X, q.X)));
                }
            // ... e se alinham com as bordas dos outros objetos
            foreach (var f in plan.Furniture.Where(f => f != me))
            {
                var (x0, y0, x1, y1) = ItemBounds(f);
                _targetsX.Add(new(x0, -inf, inf));
                _targetsX.Add(new(x1, -inf, inf));
                _targetsY.Add(new(y0, -inf, inf));
                _targetsY.Add(new(y1, -inf, inf));
            }
        }
    }

    /// <summary>
    /// Procura a linha de alinhamento mais próxima de alguma das bordas (raw + offset).
    /// Se achar (dentro de alguns pixels), encaixa nela e registra a guia; senão aplica a grade.
    /// rangeFrom/rangeTo é a extensão do item no outro eixo (para só considerar paredes ao lado dele).
    /// </summary>
    private double MagnetOrSnap(double raw, double[] offsets, List<SnapLine> targets, double rangeFrom, double rangeTo, bool vertical)
    {
        if (MagnetActive)
        {
            var tol = MagnetPixels / _scale;
            var best = tol;
            double? result = null;
            double guide = 0;
            foreach (var t in targets)
            {
                if (rangeTo < t.From - tol || rangeFrom > t.To + tol) continue;
                foreach (var o in offsets)
                {
                    var dist = Math.Abs(t.Pos - (raw + o));
                    if (dist < best)
                    {
                        best = dist;
                        result = t.Pos - o;
                        guide = t.Pos;
                    }
                }
            }
            if (result is { } r)
            {
                _guides.Add(new Guide(vertical, guide));
                return Math.Round(r, 4);
            }
        }
        return Snap(raw);
    }

    #endregion

    #region Mouse

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        var p = point.Position;
        _startScreen = p;
        _startWorld = ToWorld(p);
        _dragStarted = false;

        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsRightButtonPressed)
        {
            BeginPan(e);
            return;
        }
        if (!point.Properties.IsLeftButtonPressed || Plan == null) return;

        if (SelectedItem is Area { Count: >= 3 } sel && BeginShapeEdit(sel, p, e.ClickCount))
        {
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (IsOnFurnitureHandle(p))
        {
            BeginEdit(SelectedItem!);
            _mode = DragMode.Resize;
        }
        else
        {
            var hit = HitTest(_startWorld);
            SelectedItem = hit;
            if (hit == null)
            {
                BeginPan(e);
                return;
            }
            BeginEdit(hit);
            _mode = DragMode.Move;
        }
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    /// <summary>
    /// Edição da forma da área selecionada: vértices (arrastar; duplo clique remove), pontos do meio (arrastar cria
    /// um vértice) e lados (arrastar desloca o lado; duplo clique cria um vértice no ponto clicado).
    /// </summary>
    private bool BeginShapeEdit(Area a, Point screen, int clicks)
    {
        _origPoints = a.Points.ToList();
        _mode = DragMode.None;

        var v = VertexAt(a, screen);
        if (v >= 0)
        {
            if (clicks >= 2)
            {
                if (!a.RemoveVertex(v)) return true;
                _origPoints = a.Points.ToList();
                return true;
            }
            _dragIndex = v;
            CollectTargets(a, Enumerable.Range(0, a.Count).Where(i => i != v));
            _mode = DragMode.Vertex;
            return true;
        }

        var m = MidpointAt(a, screen);
        if (m >= 0)
        {
            _dragIndex = m;
            _mode = DragMode.Midpoint;
            return true;
        }

        var edge = EdgeAt(a, screen);
        if (edge >= 0)
        {
            if (clicks >= 2)
            {
                var at = Polygon.Dot(ToWorld(screen) - a.Vertex(edge), a.Direction(edge));
                a.InsertVertex(edge, Snap(at));
                return true;
            }
            _dragIndex = edge;
            var next = (edge + 1) % a.Count;
            CollectTargets(a, Enumerable.Range(0, a.Count).Where(i => i != edge && i != next));
            _mode = DragMode.Edge;
            return true;
        }
        return false;
    }

    private void BeginPan(PointerPressedEventArgs e)
    {
        _mode = DragMode.Pan;
        _panOrigin = _offset;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void BeginEdit(object item)
    {
        _carried.Clear();
        CollectTargets(item);
        switch (item)
        {
            case Area a:
                _origPoints = a.Points.ToList();
                (_origX, _origY, _origW, _origH) = (a.X, a.Y, a.BoundsWidth, a.BoundsHeight);
                // Objetos cujo centro está dentro da área se movem junto com ela
                if (Plan != null)
                    foreach (var f in Plan.Furniture)
                        if (a.Contains(new Point(f.X + f.Width / 2, f.Y + f.Height / 2)))
                            _carried.Add((f, f.X, f.Y));
                break;
            case FurnitureItem f:
                (_origX, _origY, _origW, _origH) = (f.X, f.Y, f.Width, f.Height);
                break;
            case IWallOpening o:
                _origPos = o.Position;
                break;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        var w = ToWorld(p);
        var dx = w.X - _startWorld.X;
        var dy = w.Y - _startWorld.Y;
        _magnetSuspended = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (_mode is not (DragMode.None or DragMode.Pan) && !_dragStarted)
        {
            if (Polygon.Distance(p, _startScreen) < DragThreshold) return;
            _dragStarted = true;
            IsDragging = true;
        }

        switch (_mode)
        {
            case DragMode.Pan:
                _offset = _panOrigin + new Vector(p.X - _startScreen.X, p.Y - _startScreen.Y);
                InvalidateVisual();
                break;
            case DragMode.Move:
                MoveSelected(dx, dy);
                break;
            case DragMode.Resize:
                ResizeSelected(w);
                break;
            case DragMode.Midpoint when SelectedItem is Area a:
            {
                // Começou a puxar o meio do lado: cria o vértice e passa a arrastá-lo
                var side = _dragIndex;
                _dragIndex = a.InsertVertex(side, a.SideLength(side) / 2);
                _origPoints = a.Points.ToList();
                CollectTargets(a, Enumerable.Range(0, a.Count).Where(i => i != _dragIndex));
                _mode = DragMode.Vertex;
                MoveVertex(a, dx, dy);
                break;
            }
            case DragMode.Vertex when SelectedItem is Area a:
                MoveVertex(a, dx, dy);
                break;
            case DragMode.Edge when SelectedItem is Area a:
                MoveEdge(a, dx, dy);
                break;
            default:
                UpdateCursor(p, w);
                break;
        }
    }

    private void UpdateCursor(Point p, Point w)
    {
        if (SelectedItem is Area { Count: >= 3 } a)
        {
            if (VertexAt(a, p) >= 0 || MidpointAt(a, p) >= 0)
            {
                Cursor = CrossCursor;
                return;
            }
            var edge = EdgeAt(a, p);
            if (edge >= 0)
            {
                Cursor = a.IsHorizontal(edge) ? SizeNsCursor : a.IsVertical(edge) ? SizeWeCursor : SizeAllCursor;
                return;
            }
        }
        Cursor = IsOnFurnitureHandle(p) ? ResizeCursor : HitTest(w) != null ? HandCursor : Cursor.Default;
    }

    private bool InsideLand(Point p) =>
        Plan is { } plan && p.X >= -1e-6 && p.Y >= -1e-6 && p.X <= plan.LandWidth + 1e-6 && p.Y <= plan.LandDepth + 1e-6;

    private void MoveVertex(Area a, double dx, double dy)
    {
        var plan = Plan;
        var i = _dragIndex;
        if (plan == null || i < 0 || i >= a.Count || i >= _origPoints.Count) return;
        _guides.Clear();
        var raw = _origPoints[i] + new Vector(dx, dy);
        var nx = MagnetOrSnap(raw.X, [0], _targetsX, raw.Y, raw.Y, true);
        var ny = MagnetOrSnap(raw.Y, [0], _targetsY, nx, nx, false);
        var side = a.Sides[i];
        side.X = Math.Clamp(nx, 0, plan.LandWidth);
        side.Y = Math.Clamp(ny, 0, plan.LandDepth);
    }

    private void MoveEdge(Area a, double dx, double dy)
    {
        var i = _dragIndex;
        if (Plan == null || i < 0 || i >= a.Count || _origPoints.Count != a.Count) return;
        var j = (i + 1) % a.Count;
        var p = _origPoints[i];
        var q = _origPoints[j];
        _guides.Clear();

        Vector delta;
        if (Math.Abs(p.Y - q.Y) < 1e-6)
        {
            var ny = MagnetOrSnap(p.Y + dy, [0], _targetsY, Math.Min(p.X, q.X), Math.Max(p.X, q.X), false);
            delta = new Vector(0, ny - p.Y);
        }
        else if (Math.Abs(p.X - q.X) < 1e-6)
        {
            var nx = MagnetOrSnap(p.X + dx, [0], _targetsX, Math.Min(p.Y, q.Y), Math.Max(p.Y, q.Y), true);
            delta = new Vector(nx - p.X, 0);
        }
        else
        {
            // Lado inclinado: desloca na perpendicular, com a distância na grade
            var normal = a.Inward(i);
            delta = normal * Snap(Polygon.Dot(new Vector(dx, dy), normal));
        }

        var np = p + delta;
        var nq = q + delta;
        if (!InsideLand(np) || !InsideLand(nq)) return;
        a.Sides[i].X = Math.Round(np.X, 4);
        a.Sides[i].Y = Math.Round(np.Y, 4);
        a.Sides[j].X = Math.Round(nq.X, 4);
        a.Sides[j].Y = Math.Round(nq.Y, 4);
    }

    private void MoveSelected(double dx, double dy)
    {
        var plan = Plan;
        if (plan == null) return;
        switch (SelectedItem)
        {
            case Area a when _origPoints.Count == a.Count:
            {
                _guides.Clear();
                var rawX = _origX + dx;
                var rawY = _origY + dy;
                // Qualquer vértice pode encaixar nas linhas de alinhamento
                var offX = _origPoints.Select(v => v.X - _origX).Distinct().ToArray();
                var offY = _origPoints.Select(v => v.Y - _origY).Distinct().ToArray();
                var nx = MagnetOrSnap(rawX, offX, _targetsX, rawY, rawY + _origH, true);
                var ny = MagnetOrSnap(rawY, offY, _targetsY, nx, nx + _origW, false);
                nx = Math.Clamp(nx, 0, Math.Max(0, plan.LandWidth - _origW));
                ny = Math.Clamp(ny, 0, Math.Max(0, plan.LandDepth - _origH));
                var (tx, ty) = (nx - _origX, ny - _origY);
                for (var i = 0; i < a.Count; i++)
                {
                    a.Sides[i].X = Math.Round(_origPoints[i].X + tx, 4);
                    a.Sides[i].Y = Math.Round(_origPoints[i].Y + ty, 4);
                }
                foreach (var (f, fx, fy) in _carried)
                {
                    f.X = Math.Round(fx + tx, 3);
                    f.Y = Math.Round(fy + ty, 3);
                }
                break;
            }
            case FurnitureItem f:
            {
                _guides.Clear();
                // Caixa envolvente (considerando a rotação) relativa a (X, Y)
                var (minX, minY, maxX, maxY) = ItemBounds(f);
                double ox0 = minX - f.X, ox1 = maxX - f.X, oy0 = minY - f.Y, oy1 = maxY - f.Y;
                var rawX = _origX + dx;
                var rawY = _origY + dy;
                var nx = MagnetOrSnap(rawX, [ox0, ox1, (ox0 + ox1) / 2], _targetsX, rawY + oy0, rawY + oy1, true);
                var ny = MagnetOrSnap(rawY, [oy0, oy1, (oy0 + oy1) / 2], _targetsY, nx + ox0, nx + ox1, false);
                f.X = nx;
                f.Y = ny;
                break;
            }
            case IWallOpening d when plan.FindAreaOf(d) is { } area && area.IsValidSide(d.SideIndex):
            {
                // Desliza ao longo do lado: só conta o movimento na direção dele
                var along = Polygon.Dot(new Vector(dx, dy), area.Direction(d.SideIndex));
                var max = Math.Max(0, area.SideLength(d.SideIndex) - d.Width);
                var raw = _origPos + along;
                var pos = Snap(raw);
                if (MagnetActive)
                {
                    // Encosta nos cantos ou centraliza na parede
                    var tol = MagnetPixels / _scale;
                    foreach (var t in new[] { 0, max, max / 2 })
                        if (Math.Abs(raw - t) < tol) { pos = Math.Round(t, 4); tol = Math.Abs(raw - t); }
                }
                d.Position = Math.Clamp(pos, 0, max);
                break;
            }
        }
    }

    private void ResizeSelected(Point w)
    {
        if (Plan == null || SelectedItem is not FurnitureItem f) return;

        // Mantém fixo o canto oposto (local 0,0) e posiciona o canto local (W,H) sob o cursor
        var anchor = LocalToWorld(_origX, _origY, _origW, _origH, f.Rotation, 0, 0);
        var ang = f.Rotation * Math.PI / 180;
        var vx = w.X - anchor.X;
        var vy = w.Y - anchor.Y;
        var lx = vx * Math.Cos(-ang) - vy * Math.Sin(-ang);
        var ly = vx * Math.Sin(-ang) + vy * Math.Cos(-ang);
        var nw = Math.Max(0.1, Snap(lx));
        var nh = Math.Max(0.1, Snap(ly));
        _guides.Clear();
        if (MagnetActive && f.Rotation % 360 == 0)
        {
            // Sem rotação, a borda direita/inferior pode encostar nas paredes
            nw = Math.Max(0.1, Math.Round(MagnetOrSnap(anchor.X + lx, [0], _targetsX, anchor.Y, anchor.Y + nh, true) - anchor.X, 4));
            nh = Math.Max(0.1, Math.Round(MagnetOrSnap(anchor.Y + ly, [0], _targetsY, anchor.X, anchor.X + nw, false) - anchor.Y, 4));
        }
        var cx = anchor.X + (nw / 2) * Math.Cos(ang) - (nh / 2) * Math.Sin(ang);
        var cy = anchor.Y + (nw / 2) * Math.Sin(ang) + (nh / 2) * Math.Cos(ang);
        f.Width = nw;
        f.Height = nh;
        f.X = Math.Round(cx - nw / 2, 3);
        f.Y = Math.Round(cy - nh / 2, 3);
    }

    private void EndDrag()
    {
        _mode = DragMode.None;
        _dragIndex = -1;
        _dragStarted = false;
        _carried.Clear();
        _guides.Clear();
        IsDragging = false;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_mode == DragMode.None) return;
        EndDrag();
        InvalidateVisual();
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.15 : 1 / 1.15);
        e.Handled = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_needsFit) ScheduleFit();
    }

    #endregion
}
