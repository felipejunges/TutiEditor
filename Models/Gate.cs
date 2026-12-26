using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

public enum GateType
{
    Deslizante,
    Basculante,
    Abrir,
    Enrolar
}

/// <summary>
/// Portão de veículos em uma parede ou muro de uma área. Como na porta, <see cref="Position"/> é a distância (m)
/// do início do lado até o início do vão.
/// </summary>
public partial class Gate : ObservableObject, IWallOpening
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonIgnore] public Area? Host { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(LacksSlideSpace))]
    private int _sideIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LacksSlideSpace))]
    private double _position = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(LacksSlideSpace))]
    private double _width = 3.0;

    [ObservableProperty] private double _height = 2.40;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(IsSliding), nameof(LacksSlideSpace))]
    private GateType _type = GateType.Deslizante;

    /// <summary>A folha (ou a caixa do rolo) fica ou abre para dentro da área.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpensOutward))]
    private bool _opensInward = true;

    /// <summary>Portão deslizante: corre em direção ao início do lado (vértice inicial).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SlidesToEnd), nameof(LacksSlideSpace))]
    private bool _slidesToStart;

    [JsonIgnore]
    public bool OpensOutward
    {
        get => !OpensInward;
        set => OpensInward = !value;
    }

    [JsonIgnore]
    public bool SlidesToEnd
    {
        get => !SlidesToStart;
        set => SlidesToStart = !value;
    }

    [JsonIgnore] public bool IsSliding => Type == GateType.Deslizante;

    /// <summary>Portão deslizante sem trecho livre suficiente no lado para a folha aberta.</summary>
    [JsonIgnore]
    public bool LacksSlideSpace
    {
        get
        {
            if (!IsSliding || Host is not { } a || !a.IsValidSide(SideIndex)) return false;
            var free = SlidesToStart ? Position : a.SideLength(SideIndex) - Position - Width;
            return free < Width - 0.005;
        }
    }

    [JsonIgnore]
    public string DisplayName => $"Portão lado {SideIndex + 1} · {Width:0.00} m · {TypeLabel(Type)}";

    public static string TypeLabel(GateType type) => type switch
    {
        GateType.Deslizante => "deslizante",
        GateType.Basculante => "basculante",
        GateType.Abrir => "de abrir (2 folhas)",
        _ => "de enrolar"
    };

    public Gate Clone() => new()
    {
        SideIndex = SideIndex,
        Position = Position,
        Width = Width,
        Height = Height,
        Type = Type,
        OpensInward = OpensInward,
        SlidesToStart = SlidesToStart
    };
}
