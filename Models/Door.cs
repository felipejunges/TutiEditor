using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>
/// Porta em uma parede de uma área. <see cref="Position"/> é a distância (m) do início da parede
/// (vértice inicial do lado) até o início do vão.
/// </summary>
public partial class Door : ObservableObject, IWallOpening
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [JsonIgnore] public Area? Host { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private int _sideIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private double _position = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private double _width = 0.8;

    [ObservableProperty] private double _height = 2.10;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpensOutward), nameof(DisplayName))]
    private bool _opensInward = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HingeAtEnd))]
    private bool _hingeAtStart = true;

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
    public string DisplayName =>
        $"Porta lado {SideIndex + 1} · {Width:0.00} m · {(OpensInward ? "p/ dentro" : "p/ fora")}";

    public Door Clone() => new()
    {
        SideIndex = SideIndex,
        Position = Position,
        Width = Width,
        Height = Height,
        OpensInward = OpensInward,
        HingeAtStart = HingeAtStart
    };
}
