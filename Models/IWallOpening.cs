namespace TutiEditor.Models;

/// <summary>
/// Abertura em uma parede (porta, portão, janela ou vão): lado da área (índice a partir de 0), posição a partir do vértice
/// inicial do lado e largura (m).
/// </summary>
public interface IWallOpening
{
    int SideIndex { get; set; }
    double Position { get; set; }
    double Width { get; }

    /// <summary>Área onde a abertura está (definido pela própria área).</summary>
    Area? Host { get; set; }
}
