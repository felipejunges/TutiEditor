using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>
/// Vão livre (passagem sem porta) em uma parede de uma área. Como na porta, <see cref="Position"/> é a
/// distância (m) do início da parede até o início do vão. Corta a parede, mas não tem folha nem entra no
/// quadro de esquadrias; na planta aparece com as laterais do vão e a verga (acima do corte) tracejada.
/// </summary>
public partial class Passage : ObservableObject, IWallOpening
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonIgnore] public Area? Host { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private int _sideIndex;

    [ObservableProperty] private double _position = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private double _width = 0.9;

    /// <summary>Altura do vão (até a verga).</summary>
    [ObservableProperty] private double _height = 2.10;

    [JsonIgnore]
    public string DisplayName => $"Vão lado {SideIndex + 1} · {Width:0.00} m";

    public Passage Clone() => new()
    {
        SideIndex = SideIndex,
        Position = Position,
        Width = Width,
        Height = Height
    };
}
