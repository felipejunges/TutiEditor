using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

public enum DoorType
{
    /// <summary>Uma folha com dobradiça.</summary>
    Giro,
    /// <summary>Uma folha que corre rente à face da parede.</summary>
    CorrerSimples,
    /// <summary>Duas folhas em trilhos paralelos, dentro do vão: abre só um lado por vez.</summary>
    CorrerAlternada,
    /// <summary>Duas folhas que correm do centro para os lados, rentes à face da parede.</summary>
    CorrerCentral
}

/// <summary>
/// Porta em uma parede de uma área. <see cref="Position"/> é a distância (m) do início da parede
/// (vértice inicial do lado) até o início do vão.
/// </summary>
public partial class Door : ObservableObject, IWallOpening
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
    private double _width = 0.8;

    [ObservableProperty] private double _height = 2.10;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName), nameof(IsSwing), nameof(IsSingleSliding), nameof(SlidesOnFace),
        nameof(LacksSlideSpace))]
    private DoorType _type = DoorType.Giro;

    /// <summary>A folha abre (giro) ou fica (correr, rente à parede) para dentro da área.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpensOutward), nameof(DisplayName))]
    private bool _opensInward = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HingeAtEnd))]
    private bool _hingeAtStart = true;

    /// <summary>Porta de correr de uma folha: corre em direção ao início do lado (vértice inicial).</summary>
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
    public bool HingeAtEnd
    {
        get => !HingeAtStart;
        set => HingeAtStart = !value;
    }

    [JsonIgnore]
    public bool SlidesToEnd
    {
        get => !SlidesToStart;
        set => SlidesToStart = !value;
    }

    [JsonIgnore] public bool IsSwing => Type == DoorType.Giro;
    [JsonIgnore] public bool IsSingleSliding => Type == DoorType.CorrerSimples;

    /// <summary>As folhas correm por fora do vão, rentes à face da parede.</summary>
    [JsonIgnore] public bool SlidesOnFace => Type is DoorType.CorrerSimples or DoorType.CorrerCentral;

    /// <summary>Porta de correr sem trecho livre suficiente no lado para as folhas abertas.</summary>
    [JsonIgnore]
    public bool LacksSlideSpace
    {
        get
        {
            if (!SlidesOnFace || Host is not { } a || !a.IsValidSide(SideIndex)) return false;
            var before = Position;
            var after = a.SideLength(SideIndex) - Position - Width;
            var (free, leaf) = IsSingleSliding
                ? (SlidesToStart ? before : after, Width)
                : (Math.Min(before, after), Width / 2);
            return free < leaf - 0.005;
        }
    }

    [JsonIgnore]
    public string DisplayName =>
        $"Porta lado {SideIndex + 1} · {Width:0.00} m · {(IsSwing ? OpensInward ? "p/ dentro" : "p/ fora" : "de correr")}";

    public static string TypeLabel(DoorType type) => type switch
    {
        DoorType.CorrerSimples => "de correr (1 folha)",
        DoorType.CorrerAlternada => "de correr (2 folhas, um lado por vez)",
        DoorType.CorrerCentral => "de correr (2 folhas, do centro para os lados)",
        _ => "de abrir (giro)"
    };

    /// <summary>Descrição curta, que cabe na coluna do quadro de esquadrias.</summary>
    public static string ScheduleLabel(DoorType type) => type switch
    {
        DoorType.CorrerSimples => "Correr, 1 folha",
        DoorType.CorrerAlternada => "Correr, 2 folhas alternadas",
        DoorType.CorrerCentral => "Correr, 2 folhas centrais",
        _ => "De abrir (giro)"
    };

    public Door Clone() => new()
    {
        SideIndex = SideIndex,
        Position = Position,
        Width = Width,
        Height = Height,
        Type = Type,
        OpensInward = OpensInward,
        HingeAtStart = HingeAtStart,
        SlidesToStart = SlidesToStart
    };
}
