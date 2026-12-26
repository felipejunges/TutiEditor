using System;

namespace TutiEditor.Models;

/// <summary>Tipo de cada um dos lados de uma área.</summary>
public enum WallType
{
    Muro,
    Parede,
    Aberto
}

public enum FurnitureType
{
    // Quarto
    CamaCasal,
    CamaSolteiro,
    Berco,
    GuardaRoupa,
    CriadoMudo,
    Escrivaninha,

    // Banheiro
    Privada,
    PiaBanheiro,
    Chuveiro,
    Banheira,

    // Cozinha / Serviço
    PiaCozinha,
    Fogao,
    Geladeira,
    Balcao,
    MaquinaLavar,
    Tanque,

    // Sala
    Mesa,
    MesaRedonda,
    Cadeira,
    Sofa,
    Poltrona,
    Tv,
    Estante,

    // Escritório
    Computador,
    Notebook,
    Monitor,
    Impressora,
    CadeiraEscritorio,

    // Garagem
    CarroHatch,
    CarroSedan,
    CarroSuv,
    Caminhonete,
    Van,
    CarroEsportivo,
    Moto,
    Bicicleta,

    // Externo
    Arvore,
    Planta,
    Piscina,
    Escada
}

public static class EnumLists
{
    public static WallType[] WallTypes { get; } = Enum.GetValues<WallType>();
    public static FurnitureType[] FurnitureTypes { get; } = Enum.GetValues<FurnitureType>();
    public static WindowType[] WindowTypes { get; } = Enum.GetValues<WindowType>();
    public static FloorType[] FloorTypes { get; } = Enum.GetValues<FloorType>();
    public static DoorType[] DoorTypes { get; } = Enum.GetValues<DoorType>();
    public static GateType[] GateTypes { get; } = Enum.GetValues<GateType>();
}
