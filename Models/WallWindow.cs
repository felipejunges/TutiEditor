using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

public enum WindowType
{
    Correr,
    Abrir,
    Basculante,
    Fixa
}

/// <summary>
/// Janela em uma parede de uma área. Como na porta, <see cref="Position"/> é a distância (m) do início
/// da parede até o início do vão. Altura e peitoril (altura do piso até a base) aparecem na anotação.
/// </summary>
public partial class WallWindow : ObservableObject, IWallOpening
{
    /// <summary>Altura do plano de corte da planta baixa. Janelas com peitoril acima dele são desenhadas tracejadas.</summary>
    public const double CutPlaneHeight = 1.5;

    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonIgnore] public Area? Host { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private int _sideIndex;

    [ObservableProperty] private double _position = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(Annotation))]
    private double _width = 1.2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Annotation))]
    private double _height = 1.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Annotation), nameof(IsHigh))]
    private double _sillHeight = 1.1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private WindowType _type = WindowType.Correr;

    /// <summary>Janela alta: fica acima do plano de corte.</summary>
    [JsonIgnore] public bool IsHigh => SillHeight >= CutPlaneHeight;

    /// <summary>Anotação padrão: largura × altura / peitoril.</summary>
    [JsonIgnore] public string Annotation => $"{Width:0.00} × {Height:0.00} / {SillHeight:0.00}";

    [JsonIgnore]
    public string DisplayName => $"Janela lado {SideIndex + 1} · {Width:0.00} m · {TypeLabel(Type)}";

    public static string TypeLabel(WindowType type) => type switch
    {
        WindowType.Correr => "de correr",
        WindowType.Abrir => "de abrir",
        WindowType.Basculante => "basculante",
        _ => "fixa"
    };

    public WallWindow Clone() => new()
    {
        SideIndex = SideIndex,
        Position = Position,
        Width = Width,
        Height = Height,
        SillHeight = SillHeight,
        Type = Type
    };
}
