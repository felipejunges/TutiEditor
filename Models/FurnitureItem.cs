using System;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>
/// Objeto posicionado na planta. (X, Y) é o canto superior esquerdo do retângulo sem rotação;
/// a rotação (graus, sentido horário) é aplicada em torno do centro.
/// </summary>
public partial class FurnitureItem : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private FurnitureType _type;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private string _label = "";

    [ObservableProperty] private double _x;
    [ObservableProperty] private double _y;
    [ObservableProperty] private double _width = 1;
    [ObservableProperty] private double _height = 1;
    [ObservableProperty] private double _rotation;

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(Label) ? FurnitureCatalog.Get(Type).Label : Label;

    public FurnitureItem Clone() => new()
    {
        Type = Type,
        Label = Label,
        X = X,
        Y = Y,
        Width = Width,
        Height = Height,
        Rotation = Rotation
    };
}
