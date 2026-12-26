using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>
/// Área (cômodo) com a forma de um polígono qualquer: retângulo, L, triângulo, canto chanfrado...
/// Cada lado começa num vértice e tem a sua própria parede. Coordenadas em metros, a partir do canto
/// superior esquerdo do terreno.
/// </summary>
public partial class Area : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [ObservableProperty] private string _name = "Área";
    [ObservableProperty] private string _color = "#FFF3E0";
    [ObservableProperty] private FloorType _floor = FloorType.Liso;

    /// <summary>Lados em ordem: o lado i vai do vértice i ao vértice i + 1 (o último fecha no primeiro).</summary>
    public ObservableCollection<AreaSide> Sides { get; set; } = new();

    /// <summary>Projeto ao qual a área pertence (definido pelo próprio projeto).</summary>
    [JsonIgnore] public FloorPlan? Owner { get; internal set; }

    public ObservableCollection<Door> Doors { get; set; } = new();
    public ObservableCollection<WallWindow> Windows { get; set; } = new();

    /// <summary>Vãos livres (passagens sem porta).</summary>
    public ObservableCollection<Passage> Passages { get; set; } = new();

    /// <summary>Portões de veículos.</summary>
    public ObservableCollection<Gate> Gates { get; set; } = new();

    /// <summary>Portas, janelas, vãos livres e portões desta área.</summary>
    [JsonIgnore]
    public IEnumerable<IWallOpening> Openings => Doors.Cast<IWallOpening>().Concat(Windows).Concat(Passages).Concat(Gates);

    #region Criação

    public static Area FromPoints(string name, IEnumerable<(double X, double Y)> points, WallType type = WallType.Parede)
    {
        var area = new Area { Name = name };
        foreach (var (x, y) in points) area.Sides.Add(new AreaSide(x, y, type));
        area.Attach();
        return area;
    }

    public static Area Rectangle(string name, double x, double y, double w, double h) =>
        FromPoints(name, [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]);

    #endregion

    #region Ligação com lados e aberturas

    private ObservableCollection<AreaSide>? _attachedSides;
    private readonly List<INotifyCollectionChanged> _attachedOpenings = new();

    /// <summary>Liga os lados e as aberturas a esta área (chamado pelo projeto ao receber a área).</summary>
    internal void Attach()
    {
        if (_attachedSides != Sides)
        {
            if (_attachedSides != null)
            {
                _attachedSides.CollectionChanged -= OnSidesCollectionChanged;
                foreach (var s in _attachedSides) s.PropertyChanged -= OnSidePropertyChanged;
            }
            Sides ??= new();
            _attachedSides = Sides;
            Sides.CollectionChanged += OnSidesCollectionChanged;
            foreach (var s in Sides)
            {
                s.Owner = this;
                s.PropertyChanged += OnSidePropertyChanged;
            }
        }

        foreach (var c in _attachedOpenings) c.CollectionChanged -= OnOpeningsCollectionChanged;
        _attachedOpenings.Clear();
        Doors ??= new();
        Windows ??= new();
        Passages ??= new();
        Gates ??= new();
        foreach (INotifyCollectionChanged c in new IEnumerable[] { Doors, Windows, Passages, Gates })
        {
            c.CollectionChanged += OnOpeningsCollectionChanged;
            _attachedOpenings.Add(c);
        }
        foreach (var o in Openings) o.Host = this;
    }

    private void OnSidesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var o in e.OldItems ?? (IList)Array.Empty<object>())
            if (o is AreaSide s)
            {
                s.PropertyChanged -= OnSidePropertyChanged;
                if (s.Owner == this) s.Owner = null;
            }
        foreach (var o in e.NewItems ?? (IList)Array.Empty<object>())
            if (o is AreaSide s)
            {
                s.Owner = this;
                s.PropertyChanged += OnSidePropertyChanged;
            }
        GeometryChanged();
    }

    private void OnSidePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (AreaSide.DerivedProperties.Contains(e.PropertyName)) return;
        GeometryChanged();
    }

    private void OnOpeningsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var o in e.NewItems ?? (IList)Array.Empty<object>())
            if (o is IWallOpening w) w.Host = this;
    }

    /// <summary>Aviso único de que a forma mudou; o projeto reage atualizando paredes e totais.</summary>
    private void GeometryChanged()
    {
        OnPropertyChanged(nameof(Sides));
        if (Owner == null) NotifyWallsChanged();
    }

    /// <summary>Propriedades que dependem da forma, das paredes e dos vizinhos; o projeto as notifica quando algo muda.</summary>
    internal static readonly string[] DerivedWallProperties =
    [
        nameof(X), nameof(Y), nameof(BoundsWidth), nameof(BoundsHeight), nameof(AreaSize), nameof(UsefulArea),
        nameof(Perimeter), nameof(IsRectangle), nameof(ClearWidth), nameof(ClearHeight), nameof(InscribedDiameter),
        nameof(ShapeDescription), nameof(CanRemoveVertex)
    ];

    internal void NotifyWallsChanged()
    {
        foreach (var name in DerivedWallProperties) OnPropertyChanged(name);
        foreach (var s in Sides) s.NotifyDerived();
    }

    #endregion

    #region Geometria

    [JsonIgnore] public int Count => Sides.Count;

    public Point Vertex(int i)
    {
        var s = Sides[((i % Count) + Count) % Count];
        return new Point(s.X, s.Y);
    }

    public IReadOnlyList<Point> Points => Sides.Select(s => new Point(s.X, s.Y)).ToList();

    public (Point Start, Point End) Edge(int i) => (Vertex(i), Vertex(i + 1));

    public double SideLength(int i) => Count < 2 ? 0 : Polygon.Distance(Vertex(i), Vertex(i + 1));

    /// <summary>Direção (unitária) do lado, do vértice inicial para o final.</summary>
    public Vector Direction(int i)
    {
        var (a, b) = Edge(i);
        var len = Polygon.Distance(a, b);
        return len < 1e-12 ? new Vector(1, 0) : (b - a) / len;
    }

    /// <summary>Normal unitária do lado apontando para dentro da área.</summary>
    public Vector Inward(int i)
    {
        var d = Direction(i);
        // Sentido horário (na tela): o interior fica à direita de quem percorre o lado
        return Polygon.SignedArea(Points) >= 0 ? new Vector(-d.Y, d.X) : new Vector(d.Y, -d.X);
    }

    public bool IsValidSide(int i) => i >= 0 && i < Count && Count >= 3;

    public bool Contains(Point p) => Count >= 3 && Polygon.Contains(Points, p);

    /// <summary>Lado alinhado com o eixo X (horizontal no desenho).</summary>
    public bool IsHorizontal(int i) => Math.Abs(Direction(i).Y) < 1e-6;

    /// <summary>Lado alinhado com o eixo Y (vertical no desenho).</summary>
    public bool IsVertical(int i) => Math.Abs(Direction(i).X) < 1e-6;

    /// <summary>Canto superior esquerdo da caixa envolvente. Alterar move a área inteira.</summary>
    [JsonIgnore]
    public double X
    {
        get => Count == 0 ? 0 : Sides.Min(s => s.X);
        set => Translate(Math.Round(value - X, 4), 0);
    }

    [JsonIgnore]
    public double Y
    {
        get => Count == 0 ? 0 : Sides.Min(s => s.Y);
        set => Translate(0, Math.Round(value - Y, 4));
    }

    [JsonIgnore] public double BoundsWidth => Count == 0 ? 0 : Sides.Max(s => s.X) - X;
    [JsonIgnore] public double BoundsHeight => Count == 0 ? 0 : Sides.Max(s => s.Y) - Y;

    public void Translate(double dx, double dy)
    {
        if (dx == 0 && dy == 0) return;
        foreach (var s in Sides)
        {
            s.X = Math.Round(s.X + dx, 4);
            s.Y = Math.Round(s.Y + dy, 4);
        }
    }

    /// <summary>Área pelos eixos das paredes (pelo polígono dos vértices).</summary>
    [JsonIgnore] public double AreaSize => Count < 3 ? 0 : Math.Abs(Polygon.SignedArea(Points));

    [JsonIgnore] public double Perimeter => Count < 2 ? 0 : Polygon.Perimeter(Points);

    /// <summary>Retângulo com os lados alinhados aos eixos.</summary>
    [JsonIgnore]
    public bool IsRectangle => Count == 4 && Enumerable.Range(0, 4).All(i => IsHorizontal(i) || IsVertical(i));

    [JsonIgnore]
    public string ShapeDescription => Count switch
    {
        3 => "Triângulo",
        4 when IsRectangle => "Retângulo",
        4 => "Quadrilátero",
        6 when Enumerable.Range(0, 6).All(i => IsHorizontal(i) || IsVertical(i)) => "Forma em L",
        _ => $"Polígono de {Count} lados"
    };

    [JsonIgnore] public bool CanRemoveVertex => Count > 3;

    #endregion

    #region Paredes e área útil

    public WallInfo Wall(int side) => WallSpec.Resolve(Owner, this, side);

    /// <summary>
    /// Polígono das faces internas das paredes: cada lado é deslocado para dentro pela parte da parede que
    /// fica dentro da área, e os vértices vêm da interseção dos lados deslocados vizinhos.
    /// </summary>
    public IReadOnlyList<Point> ClearPolygon()
    {
        var n = Count;
        if (n < 3) return Points;
        var inner = Enumerable.Range(0, n).Select(i => Wall(i).Inner).ToArray();
        var result = new List<Point>(n);
        for (var i = 0; i < n; i++)
        {
            var prev = (i + n - 1) % n;
            var a = Vertex(i) + Inward(i) * inner[i];
            var u = Direction(i);
            var b = Vertex(prev) + Inward(prev) * inner[prev];
            var t = Polygon.IntersectParam(a, u, b, Direction(prev));
            result.Add(t is { } v ? a + u * v : a);
        }
        return result;
    }

    /// <summary>Área útil: medida pelas faces internas das paredes.</summary>
    [JsonIgnore]
    public double UsefulArea
    {
        get
        {
            if (Count < 3) return 0;
            var outer = Polygon.SignedArea(Points);
            var clear = Polygon.SignedArea(ClearPolygon());
            // Paredes mais grossas que o cômodo "viram" o polígono do avesso: não sobra área útil
            return Math.Sign(clear) == Math.Sign(outer) ? Math.Abs(clear) : 0;
        }
    }

    /// <summary>Largura livre interna (só faz sentido para retângulos).</summary>
    [JsonIgnore] public double ClearWidth => ClearBounds().W;

    /// <summary>Profundidade livre interna (só faz sentido para retângulos).</summary>
    [JsonIgnore] public double ClearHeight => ClearBounds().H;

    private (double W, double H) ClearBounds()
    {
        if (Count < 3 || UsefulArea <= 0) return (0, 0);
        var c = ClearPolygon();
        return (c.Max(p => p.X) - c.Min(p => p.X), c.Max(p => p.Y) - c.Min(p => p.Y));
    }

    /// <summary>
    /// Diâmetro do maior círculo que cabe entre as faces internas: é como os códigos de obras costumam
    /// verificar a dimensão mínima de um cômodo de forma irregular.
    /// </summary>
    [JsonIgnore] public double InscribedDiameter => UsefulArea <= 0 ? 0 : 2 * Polygon.InscribedCircle(ClearPolygon()).Radius;

    /// <summary>Ponto para o rótulo: centro do maior círculo inscrito (sempre dentro, mesmo em formas côncavas).</summary>
    public (Point Center, double Radius) LabelAnchor() =>
        Polygon.InscribedCircle(UsefulArea > 0 ? ClearPolygon() : Points);

    #endregion

    #region Edição de vértices

    /// <summary>
    /// Divide o lado <paramref name="side"/> criando um vértice a <paramref name="at"/> metros do início.
    /// As aberturas que ficam depois do novo vértice passam para o novo lado.
    /// </summary>
    public int InsertVertex(int side, double at)
    {
        if (!IsValidSide(side)) return -1;
        at = Math.Clamp(at, 0, SideLength(side));
        var p = Vertex(side) + Direction(side) * at;
        var src = Sides[side];
        var newIndex = side + 1;

        foreach (var o in Openings)
        {
            if (o.SideIndex > side) o.SideIndex++;
            else if (o.SideIndex == side && o.Position >= at)
            {
                o.SideIndex = newIndex;
                o.Position = Math.Round(o.Position - at, 4);
            }
        }
        Sides.Insert(newIndex, new AreaSide(Math.Round(p.X, 4), Math.Round(p.Y, 4), src.Type, src.Thickness));
        return newIndex;
    }

    /// <summary>
    /// Remove o vértice <paramref name="vertex"/>, unindo os dois lados que se encontram nele. As aberturas desses
    /// lados vão para o lado resultante, na posição mais próxima da que tinham.
    /// </summary>
    public bool RemoveVertex(int vertex)
    {
        if (Count <= 3 || vertex < 0 || vertex >= Count) return false;
        var n = Count;
        var prev = (vertex + n - 1) % n;

        // Posição (no mundo) do início de cada abertura dos dois lados que serão unidos
        var moved = Openings
            .Where(o => o.SideIndex == prev || o.SideIndex == vertex)
            .Select(o => (Opening: o, Start: Vertex(o.SideIndex) + Direction(o.SideIndex) * o.Position))
            .ToList();

        Sides.RemoveAt(vertex);
        var merged = prev > vertex ? prev - 1 : prev;

        foreach (var o in Openings)
            if (o.SideIndex > vertex && moved.All(m => m.Opening != o)) o.SideIndex--;

        var origin = Vertex(merged);
        var dir = Direction(merged);
        var len = SideLength(merged);
        foreach (var (o, start) in moved)
        {
            o.SideIndex = merged;
            o.Position = Math.Round(Math.Clamp(Polygon.Dot(start - origin, dir), 0, Math.Max(0, len - o.Width)), 4);
        }
        return true;
    }

    #endregion

    public Area Clone()
    {
        var copy = new Area
        {
            Name = Name + " (cópia)",
            Color = Color,
            Floor = Floor,
            Sides = new ObservableCollection<AreaSide>(Sides.Select(s => s.Clone())),
            Doors = new ObservableCollection<Door>(Doors.Select(d => d.Clone())),
            Windows = new ObservableCollection<WallWindow>(Windows.Select(w => w.Clone())),
            Passages = new ObservableCollection<Passage>(Passages.Select(v => v.Clone())),
            Gates = new ObservableCollection<Gate>(Gates.Select(g => g.Clone()))
        };
        copy.Attach();
        return copy;
    }
}
