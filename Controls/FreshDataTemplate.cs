using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Templates;

namespace TutiEditor.Controls;

/// <summary>
/// DataTemplate que recria os controles a cada item, em vez de reaproveitar os do item anterior. Necessário nos
/// painéis das aberturas: ao reaproveitar o ComboBox de lados, a troca da lista zera a seleção e gravaria
/// SideIndex = -1 na abertura recém-selecionada, que sumiria da planta.
/// </summary>
public class FreshDataTemplate : DataTemplate, IRecyclingDataTemplate
{
    Control? IRecyclingDataTemplate.Build(object? data, Control? existing) => Build(data);
}
