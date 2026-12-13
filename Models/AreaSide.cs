using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>
/// Lado de uma área: começa no vértice (X, Y) e vai até o vértice do lado seguinte. Carrega o tipo
/// (parede, muro ou aberto) e a espessura própria da parede desse lado.
/// </summary>
public partial class AreaSide : ObservableObject
{
    [ObservableProperty] private double _x;
    [ObservableProperty] private double _y;
    [ObservableProperty] private WallType _type = WallType.Parede;

    /// <summary>Espessura própria (m); null = usa o padrão do projeto.</summary>
    [ObservableProperty] private double? _thickness;

    public AreaSide() { }

    public AreaSide(double x, double y, WallType type = WallType.Parede, double? thickness = null)
    {
        _x = x;
        _y = y;
        _type = type;
        _thickness = thickness;
    }

    /// <summary>Área à qual o lado pertence (definido pela própria área).</summary>
    [JsonIgnore] public Area? Owner { get; internal set; }

    [JsonIgnore] public int Index => Owner?.Sides.IndexOf(this) ?? -1;

    /// <summary>Número do lado (a partir de 1), como aparece na planta.</summary>
    [JsonIgnore] public int Number => Index + 1;

    [JsonIgnore] public double Length => Owner is { } a && Index >= 0 ? a.SideLength(Index) : 0;

    [JsonIgnore] public string Title => $"Lado {Number} · {Length:0.00} m";

    [JsonIgnore] public string WallInfo => Owner is { } a && Index >= 0 ? a.Wall(Index).Describe() : "";

    /// <summary>Propriedades calculadas: a área as avisa quando algo muda (não geram nova alteração).</summary>
    internal static readonly string[] DerivedProperties =
        [nameof(Index), nameof(Number), nameof(Length), nameof(Title), nameof(WallInfo)];

    internal void NotifyDerived()
    {
        foreach (var name in DerivedProperties) OnPropertyChanged(name);
    }

    public AreaSide Clone() => new(X, Y, Type, Thickness);
}
