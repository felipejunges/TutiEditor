using System.Collections.Generic;
using System.Linq;

namespace TutiEditor.Models;

/// <summary>Informações padrão de um tipo de objeto (tamanho em metros; a altura só aparece na visão 3D).</summary>
public record FurnitureInfo(FurnitureType Type, string Label, string Category, double Width, double Depth, double Height);

public record FurnitureCategory(string Name, IReadOnlyList<FurnitureInfo> Items);

public static class FurnitureCatalog
{
    public static IReadOnlyList<FurnitureInfo> All { get; } =
    [
        new(FurnitureType.CamaCasal, "Cama de casal", "Quarto", 1.40, 1.90, 0.55),
        new(FurnitureType.CamaSolteiro, "Cama de solteiro", "Quarto", 0.90, 1.90, 0.55),
        new(FurnitureType.Berco, "Berço", "Quarto", 0.70, 1.30, 0.95),
        new(FurnitureType.GuardaRoupa, "Guarda-roupa", "Quarto", 1.80, 0.60, 2.10),
        new(FurnitureType.CriadoMudo, "Criado-mudo", "Quarto", 0.45, 0.40, 0.50),
        new(FurnitureType.Escrivaninha, "Escrivaninha", "Quarto", 1.20, 0.60, 0.75),

        new(FurnitureType.Privada, "Privada", "Banheiro", 0.40, 0.65, 0.78),
        new(FurnitureType.PiaBanheiro, "Pia de banheiro", "Banheiro", 0.60, 0.45, 0.85),
        new(FurnitureType.Chuveiro, "Box / Chuveiro", "Banheiro", 0.90, 0.90, 2.00),
        new(FurnitureType.Banheira, "Banheira", "Banheiro", 0.75, 1.70, 0.55),

        new(FurnitureType.PiaCozinha, "Pia de cozinha", "Cozinha e serviço", 1.20, 0.60, 0.90),
        new(FurnitureType.Fogao, "Fogão", "Cozinha e serviço", 0.60, 0.60, 0.90),
        new(FurnitureType.Geladeira, "Geladeira", "Cozinha e serviço", 0.70, 0.70, 1.75),
        new(FurnitureType.Balcao, "Balcão", "Cozinha e serviço", 1.50, 0.60, 0.90),
        new(FurnitureType.MaquinaLavar, "Máquina de lavar", "Cozinha e serviço", 0.60, 0.65, 0.90),
        new(FurnitureType.Tanque, "Tanque", "Cozinha e serviço", 0.60, 0.55, 0.90),

        new(FurnitureType.Mesa, "Mesa", "Sala", 1.60, 0.90, 0.75),
        new(FurnitureType.MesaRedonda, "Mesa redonda", "Sala", 1.10, 1.10, 0.75),
        new(FurnitureType.Cadeira, "Cadeira", "Sala", 0.45, 0.50, 0.90),
        new(FurnitureType.Sofa, "Sofá", "Sala", 2.10, 0.90, 0.85),
        new(FurnitureType.Poltrona, "Poltrona", "Sala", 0.85, 0.85, 0.85),
        new(FurnitureType.Tv, "TV / Rack", "Sala", 1.60, 0.40, 0.50),
        new(FurnitureType.Estante, "Estante", "Sala", 1.20, 0.35, 1.80),

        new(FurnitureType.Computador, "Computador", "Escritório", 0.90, 0.50, 0.45),
        new(FurnitureType.Notebook, "Notebook", "Escritório", 0.34, 0.24, 0.24),
        new(FurnitureType.Monitor, "Monitor", "Escritório", 0.60, 0.22, 0.42),
        new(FurnitureType.Impressora, "Impressora", "Escritório", 0.45, 0.38, 0.25),
        new(FurnitureType.CadeiraEscritorio, "Cadeira de escritório", "Escritório", 0.62, 0.62, 1.00),

        new(FurnitureType.CarroHatch, "Carro hatch", "Garagem", 1.75, 3.90, 1.50),
        new(FurnitureType.CarroSedan, "Carro sedã", "Garagem", 1.80, 4.60, 1.45),
        new(FurnitureType.CarroSuv, "SUV", "Garagem", 1.90, 4.70, 1.70),
        new(FurnitureType.Caminhonete, "Caminhonete", "Garagem", 1.95, 5.40, 1.80),
        new(FurnitureType.Van, "Van", "Garagem", 2.00, 5.20, 2.20),
        new(FurnitureType.CarroEsportivo, "Esportivo", "Garagem", 1.90, 4.40, 1.25),
        new(FurnitureType.Moto, "Moto", "Garagem", 0.80, 2.10, 1.10),
        new(FurnitureType.Bicicleta, "Bicicleta", "Garagem", 0.60, 1.75, 1.05),

        new(FurnitureType.Arvore, "Árvore", "Externo", 3.00, 3.00, 4.00),
        new(FurnitureType.Planta, "Vaso / Planta", "Externo", 0.60, 0.60, 1.00),
        new(FurnitureType.Piscina, "Piscina", "Externo", 3.00, 6.00, 0.12),
        new(FurnitureType.Escada, "Escada", "Externo", 1.00, 3.00, 2.80),
    ];

    private static readonly Dictionary<FurnitureType, FurnitureInfo> ByType = All.ToDictionary(i => i.Type);

    public static IReadOnlyList<FurnitureCategory> Categories { get; } = All
        .GroupBy(i => i.Category)
        .Select(g => new FurnitureCategory(g.Key, g.ToList()))
        .ToList();

    public static FurnitureInfo Get(FurnitureType type) => ByType[type];
}
