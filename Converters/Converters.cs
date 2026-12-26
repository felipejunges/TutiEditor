using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using TutiEditor.Models;

namespace TutiEditor.Converters;

/// <summary>Converte valores de enum em textos amigáveis.</summary>
public class EnumLabelConverter : IValueConverter
{
    public static EnumLabelConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        FurnitureType t => FurnitureCatalog.Get(t).Label,
        WindowType w => char.ToUpper(WallWindow.TypeLabel(w)[0]) + WallWindow.TypeLabel(w)[1..],
        FloorType f => FloorTypes.Label(f),
        DoorType d => char.ToUpper(Door.TypeLabel(d)[0]) + Door.TypeLabel(d)[1..],
        GateType g => char.ToUpper(Gate.TypeLabel(g)[0]) + Gate.TypeLabel(g)[1..],
        WallType.Muro => "Muro",
        WallType.Parede => "Parede",
        WallType.Aberto => "Aberto",
        null => "",
        _ => value.ToString()
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class HexToBrushConverter : IValueConverter
{
    public static HexToBrushConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && Color.TryParse(s, out var c) ? new SolidColorBrush(c) : Brushes.Transparent;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
