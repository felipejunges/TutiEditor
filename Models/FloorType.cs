namespace TutiEditor.Models;

/// <summary>Tipo de piso de uma área. Define a textura desenhada na planta sobre a cor do piso.</summary>
public enum FloorType
{
    /// <summary>Só a cor, sem textura.</summary>
    Liso,
    Madeira,
    Ceramica,
    Porcelanato,
    Cimentado,
    Intertravado,
    Grama
}

public static class FloorTypes
{
    public static string Label(FloorType type) => type switch
    {
        FloorType.Madeira => "Madeira (tábuas)",
        FloorType.Ceramica => "Cerâmica (45 × 45 cm)",
        FloorType.Porcelanato => "Porcelanato (80 × 80 cm)",
        FloorType.Cimentado => "Cimentado (garagem)",
        FloorType.Intertravado => "Intertravado (blocos)",
        FloorType.Grama => "Grama",
        _ => "Liso (só a cor)"
    };

    /// <summary>Cor aplicada à área ao escolher o piso, ou null para manter a atual.</summary>
    public static string? SuggestedColor(FloorType type) => type switch
    {
        FloorType.Madeira => "#EBD3AE",
        FloorType.Ceramica => "#F5EFE6",
        FloorType.Porcelanato => "#ECEFF1",
        FloorType.Cimentado => "#DADCDD",
        FloorType.Intertravado => "#E3CFC1",
        FloorType.Grama => "#D5E8C4",
        _ => null
    };
}
