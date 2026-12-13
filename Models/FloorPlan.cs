using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TutiEditor.Models;

/// <summary>Projeto de planta baixa: terreno, áreas e objetos. Todas as medidas em metros.</summary>
public partial class FloorPlan : ObservableObject
{
    /// <summary>Versão atual do formato do arquivo (2: áreas como polígonos).</summary>
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    [ObservableProperty] private string _name = "Nova planta";
    [ObservableProperty] private double _landWidth = 12;
    [ObservableProperty] private double _landDepth = 25;

    // Espessuras padrão (m)
    [ObservableProperty] private double _externalWallThickness = WallSpec.DefaultExternal;
    [ObservableProperty] private double _internalWallThickness = WallSpec.DefaultInternal;
    [ObservableProperty] private double _fenceThickness = WallSpec.DefaultFence;

    /// <summary>Direção do Norte, em graus no sentido horário a partir do topo do desenho.</summary>
    [ObservableProperty] private double _northAngle;

    // Dados do carimbo (selo) da folha
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _owner = "";
    [ObservableProperty] private string _author = "";
    [ObservableProperty] private string _authorRegistration = "";

    public ObservableCollection<Area> Areas { get; set; } = new();
    public ObservableCollection<FurnitureItem> Furniture { get; set; } = new();

    [JsonIgnore] public double BuiltArea => Areas.Sum(a => a.AreaSize);

    /// <summary>Soma das áreas úteis (faces internas) de todas as áreas.</summary>
    [JsonIgnore] public double UsefulArea => Areas.Sum(a => a.UsefulArea);

    /// <summary>Disparado sempre que qualquer coisa no projeto muda.</summary>
    public event EventHandler? Changed;

    private bool _tracking;

    /// <summary>Liga o rastreamento de alterações em todo o grafo (chamar após criar/carregar).</summary>
    public void AttachChangeTracking()
    {
        if (_tracking) return;
        _tracking = true;
        Areas ??= new();
        Furniture ??= new();
        Areas.CollectionChanged += OnCollectionChanged;
        Furniture.CollectionChanged += OnCollectionChanged;
        foreach (var a in Areas) Hook(a);
        foreach (var f in Furniture) Hook(f);
    }

    private void Hook(INotifyPropertyChanged item)
    {
        item.PropertyChanged += OnItemPropertyChanged;
        if (item is Area area)
        {
            area.Owner = this;
            area.Attach();
            area.Doors.CollectionChanged += OnCollectionChanged;
            area.Windows.CollectionChanged += OnCollectionChanged;
            area.Passages.CollectionChanged += OnCollectionChanged;
            foreach (var d in area.Doors) Hook(d);
            foreach (var w in area.Windows) Hook(w);
            foreach (var v in area.Passages) Hook(v);
        }
    }

    private void Unhook(INotifyPropertyChanged item)
    {
        item.PropertyChanged -= OnItemPropertyChanged;
        if (item is Area area)
        {
            area.Owner = null;
            area.Doors.CollectionChanged -= OnCollectionChanged;
            area.Windows.CollectionChanged -= OnCollectionChanged;
            area.Passages.CollectionChanged -= OnCollectionChanged;
            foreach (var d in area.Doors) Unhook(d);
            foreach (var w in area.Windows) Unhook(w);
            foreach (var v in area.Passages) Unhook(v);
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var o in e.OldItems ?? (IList)Array.Empty<object>())
            if (o is INotifyPropertyChanged n) Unhook(n);
        foreach (var o in e.NewItems ?? (IList)Array.Empty<object>())
            if (o is INotifyPropertyChanged n) Hook(n);
        NotifyAreaWalls();
        RaiseAreaTotals();
        RaiseChanged();
    }

    /// <summary>Paredes dependem dos vizinhos (interna/externa) e do terreno (divisa): avisa todas as áreas.</summary>
    private void NotifyAreaWalls()
    {
        foreach (var a in Areas) a.NotifyWallsChanged();
    }

    private void RaiseAreaTotals()
    {
        OnPropertyChanged(nameof(BuiltArea));
        OnPropertyChanged(nameof(UsefulArea));
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is Area)
        {
            // Propriedades derivadas são avisadas por nós mesmos: não geram nova alteração
            if (Area.DerivedWallProperties.Contains(e.PropertyName)) return;
            NotifyAreaWalls();
            RaiseAreaTotals();
        }
        RaiseChanged();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(BuiltArea) or nameof(UsefulArea)) return;
        if (e.PropertyName is nameof(ExternalWallThickness) or nameof(InternalWallThickness) or nameof(FenceThickness)
            or nameof(LandWidth) or nameof(LandDepth))
        {
            NotifyAreaWalls();
            RaiseAreaTotals();
        }
        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public Area? FindAreaOf(IWallOpening opening) => opening switch
    {
        Door d => Areas.FirstOrDefault(a => a.Doors.Contains(d)),
        WallWindow w => Areas.FirstOrDefault(a => a.Windows.Contains(w)),
        Passage v => Areas.FirstOrDefault(a => a.Passages.Contains(v)),
        _ => null
    };
}
