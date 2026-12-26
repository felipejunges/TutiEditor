using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using TutiEditor.Models;
using TutiEditor.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TutiEditor.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private const string AppName = "TutiEditor — Editor de Planta Baixa";

    public static IReadOnlyList<string> ColorPresets { get; } =
    [
        "#FFF3E0", "#E3F2FD", "#F3E5F5", "#E8F5E9", "#FFFDE7",
        "#FCE4EC", "#E0F7FA", "#ECEFF1", "#FFFFFF", "#D7CCC8",
        "#EBD3AE", "#F5EFE6", "#DADCDD", "#E3CFC1", "#D5E8C4"
    ];

    public static string AutoSaveFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlantaBaixa", "autosave");

    public IReadOnlyList<FurnitureCategory> FurnitureCategories => FurnitureCatalog.Categories;

    private readonly DispatcherTimer _autoSaveTimer;
    private bool _pendingAutoSave;

    public IDialogService? Dialogs { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlan), nameof(PropertiesTarget), nameof(WindowTitle))]
    private FloorPlan? _plan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PropertiesTarget))]
    private object? _selectedItem;

    [ObservableProperty] private Area? _selectedArea;
    [ObservableProperty] private FurnitureItem? _selectedFurniture;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private string? _currentFilePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private bool _isDirty;

    [ObservableProperty] private bool _autoSaveEnabled = true;
    [ObservableProperty] private decimal _autoSaveIntervalMinutes = 2;
    [ObservableProperty] private string _statusMessage = "Pronto";
    [ObservableProperty] private bool _showGrid = true;
    [ObservableProperty] private bool _snapToGrid = true;
    [ObservableProperty] private bool _magnetism = true;
    [ObservableProperty] private bool _showDimensions = true;

    private PdfExportOptions _lastPdfOptions = new(PaperSize.A3, true, 0, true, true, true);

    partial void OnMagnetismChanged(bool value) =>
        StatusMessage = value ? "Magnetismo ativado (segure Shift ao arrastar para ignorar)." : "Magnetismo desativado.";

    public bool HasPlan => Plan != null;

    /// <summary>O que o painel de propriedades mostra: o item selecionado ou, sem seleção, o projeto.</summary>
    public object? PropertiesTarget => SelectedItem ?? Plan;

    public string WindowTitle => Plan == null
        ? AppName
        : $"{Plan.Name}{(IsDirty ? " *" : "")} — {(CurrentFilePath != null ? Path.GetFileName(CurrentFilePath) : "não salvo")} — {AppName}";

    public MainWindowViewModel()
    {
        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes((double)AutoSaveIntervalMinutes) };
        _autoSaveTimer.Tick += async (_, _) => await AutoSaveAsync();
        _autoSaveTimer.Start();
    }

    #region Seleção

    partial void OnSelectedItemChanged(object? value)
    {
        SelectedArea = value as Area;
        SelectedFurniture = value as FurnitureItem;
    }

    partial void OnSelectedAreaChanged(Area? value)
    {
        if (value != null) SelectedItem = value;
    }

    partial void OnSelectedFurnitureChanged(FurnitureItem? value)
    {
        if (value != null) SelectedItem = value;
    }

    [RelayCommand]
    private void SelectItem(object? item) => SelectedItem = item;

    [RelayCommand]
    private void ToggleMagnetism() => Magnetism = !Magnetism;

    [RelayCommand]
    private void ClearSelection() => SelectedItem = null;

    [RelayCommand]
    private void SelectParentArea()
    {
        if (SelectedItem is IWallOpening o) SelectedItem = Plan?.FindAreaOf(o);
    }

    private Area? ContextArea => SelectedItem switch
    {
        Area a => a,
        IWallOpening o => Plan?.FindAreaOf(o),
        _ => null
    };

    #endregion

    #region Projeto / arquivos

    partial void OnPlanChanged(FloorPlan? oldValue, FloorPlan? newValue)
    {
        if (oldValue != null) oldValue.Changed -= OnPlanContentChanged;
        if (newValue != null) newValue.Changed += OnPlanContentChanged;
    }

    private void OnPlanContentChanged(object? sender, PlanChangedEventArgs e)
    {
        TrackChange(e);

        // Escolher o piso já aplica a cor dele, no mesmo passo do desfazer; a cor pode ser trocada depois
        if (e is { Source: Area area, Property: nameof(Area.Floor) } && FloorTypes.SuggestedColor(area.Floor) is { } color)
            area.Color = color;

        IsDirty = true;
        _pendingAutoSave = true;
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void LoadPlan(FloorPlan plan, string? path, bool dirty)
    {
        plan.AttachChangeTracking();
        SelectedItem = null;
        Plan = plan;
        CurrentFilePath = path;
        IsDirty = dirty;
        _pendingAutoSave = dirty;
        ResetHistory(plan);
    }

    /// <summary>Pergunta se deve salvar alterações pendentes. Retorna false se o usuário cancelar.</summary>
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (Plan == null || !IsDirty || Dialogs == null) return true;
        var choice = await Dialogs.ShowChoiceAsync("Alterações não salvas",
            $"O projeto \"{Plan.Name}\" tem alterações não salvas. Deseja salvá-las?",
            "Salvar", "Descartar", "Cancelar");
        return choice switch
        {
            "Salvar" => await SaveInternalAsync(false),
            "Descartar" => true,
            _ => false
        };
    }

    [RelayCommand]
    private async Task NewPlan()
    {
        if (Dialogs == null || !await ConfirmDiscardAsync()) return;
        var result = await Dialogs.AskNewPlanAsync();
        if (result == null) return;

        LoadPlan(new FloorPlan
        {
            Name = string.IsNullOrWhiteSpace(result.Name) ? "Nova planta" : result.Name.Trim(),
            LandWidth = result.LandWidth,
            LandDepth = result.LandDepth
        }, null, false);
        StatusMessage = $"Novo projeto criado: terreno de {result.LandWidth:0.00} × {result.LandDepth:0.00} m.";
    }

    [RelayCommand]
    private async Task Open()
    {
        if (Dialogs == null || !await ConfirmDiscardAsync()) return;
        var path = await Dialogs.PickOpenFileAsync("Abrir planta");
        if (path != null) await LoadFromFileAsync(path);
    }

    [RelayCommand]
    private async Task RecoverAutoSave()
    {
        if (Dialogs == null || !await ConfirmDiscardAsync()) return;
        var path = await Dialogs.PickOpenFileAsync("Recuperar salvamento automático", AutoSaveFolder);
        if (path == null) return;
        try
        {
            var plan = await PlanSerializer.LoadAsync(path);
            // Sem caminho: o próximo "Salvar" pede onde salvar, preservando o original.
            LoadPlan(plan, null, true);
            StatusMessage = $"Recuperado de {path}. Use \"Salvar como\" para guardar.";
        }
        catch (Exception ex)
        {
            await Dialogs.ShowMessageAsync("Erro ao abrir", $"Não foi possível abrir o arquivo:\n{ex.Message}");
        }
    }

    public async Task LoadFromFileAsync(string path)
    {
        try
        {
            var plan = await PlanSerializer.LoadAsync(path);
            var auto = GetAutoSavePath(path, plan.Name);
            var dirty = false;

            if (Dialogs != null && !SamePath(auto, path) && File.Exists(auto) &&
                File.GetLastWriteTimeUtc(auto) > File.GetLastWriteTimeUtc(path))
            {
                var choice = await Dialogs.ShowChoiceAsync("Salvamento automático encontrado",
                    $"Existe um salvamento automático mais recente deste projeto ({File.GetLastWriteTime(auto):dd/MM/yyyy HH:mm}).\n" +
                    "Deseja recuperá-lo? O arquivo original não será alterado até você salvar.",
                    "Recuperar", "Abrir original");
                if (choice == "Recuperar")
                {
                    plan = await PlanSerializer.LoadAsync(auto);
                    dirty = true;
                }
            }

            LoadPlan(plan, path, dirty);
            StatusMessage = dirty ? $"Recuperado do salvamento automático: {auto}" : $"Aberto: {path}";
        }
        catch (Exception ex)
        {
            if (Dialogs != null)
                await Dialogs.ShowMessageAsync("Erro ao abrir", $"Não foi possível abrir o arquivo:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task Save() => await SaveInternalAsync(false);

    [RelayCommand]
    private async Task SaveAs() => await SaveInternalAsync(true);

    private async Task<bool> SaveInternalAsync(bool askPath)
    {
        if (Plan == null) return false;
        var path = CurrentFilePath;
        if (askPath || path == null)
        {
            if (Dialogs == null) return false;
            path = await Dialogs.PickSaveFileAsync(SanitizeFileName(Plan.Name) + ".json");
            if (path == null) return false;
        }

        try
        {
            await PlanSerializer.SaveAsync(Plan, path);
            CurrentFilePath = path;
            IsDirty = false;
            _pendingAutoSave = false;
            StatusMessage = $"Salvo em {path} às {DateTime.Now:HH:mm:ss}";
            return true;
        }
        catch (Exception ex)
        {
            if (Dialogs != null)
                await Dialogs.ShowMessageAsync("Erro ao salvar", $"Não foi possível salvar:\n{ex.Message}");
            return false;
        }
    }

    [RelayCommand]
    private async Task ExportPdf()
    {
        if (Plan == null || Dialogs == null) return;
        var options = await Dialogs.AskPdfOptionsAsync(_lastPdfOptions);
        if (options == null) return;
        _lastPdfOptions = options;

        var path = await Dialogs.PickSavePdfAsync(SanitizeFileName(Plan.Name) + ".pdf");
        if (path == null) return;
        try
        {
            var scale = await PdfExporter.ExportAsync(Plan, options, path);
            StatusMessage = $"PDF exportado em {path} (escala 1:{scale}).";
            var choice = await Dialogs.ShowChoiceAsync("PDF exportado",
                $"A folha {options.Paper} foi exportada na escala 1:{scale}.\n{path}", "Abrir PDF", "Fechar");
            if (choice == "Abrir PDF") await Dialogs.OpenExternallyAsync(path);
        }
        catch (PdfExportException ex)
        {
            await Dialogs.ShowMessageAsync("A planta não cabe na folha", ex.Message);
        }
        catch (Exception ex)
        {
            await Dialogs.ShowMessageAsync("Erro ao exportar", $"Não foi possível gerar o PDF:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ShowSchedule()
    {
        if (Plan == null || Dialogs == null) return;
        await Dialogs.ShowScheduleAsync(OpeningSchedule.Build(Plan).Rows);
    }

    #endregion

    #region Salvamento automático

    partial void OnAutoSaveIntervalMinutesChanged(decimal value) =>
        _autoSaveTimer.Interval = TimeSpan.FromMinutes((double)Math.Max(0.25m, value));

    partial void OnAutoSaveEnabledChanged(bool value) =>
        StatusMessage = value ? "Salvamento automático ativado." : "Salvamento automático desativado.";

    /// <summary>
    /// Caminho do salvamento automático. Nunca é o arquivo original: fica ao lado dele como
    /// "nome.autosave.json" ou, se o projeto ainda não foi salvo, na pasta de dados do aplicativo.
    /// </summary>
    private static string GetAutoSavePath(string? filePath, string planName)
    {
        if (filePath == null)
            return Path.Combine(AutoSaveFolder, SanitizeFileName(planName) + ".autosave.json");

        var name = Path.GetFileNameWithoutExtension(filePath);
        if (name.EndsWith(".autosave", StringComparison.OrdinalIgnoreCase)) name = name[..^".autosave".Length];
        return Path.Combine(Path.GetDirectoryName(filePath) ?? "", name + ".autosave.json");
    }

    private async Task AutoSaveAsync()
    {
        if (!AutoSaveEnabled || Plan == null || !_pendingAutoSave) return;
        var path = GetAutoSavePath(CurrentFilePath, Plan.Name);
        if (CurrentFilePath != null && SamePath(path, CurrentFilePath)) return;
        try
        {
            await PlanSerializer.SaveAsync(Plan, path);
            _pendingAutoSave = false;
            StatusMessage = $"Salvo automaticamente às {DateTime.Now:HH:mm:ss} em {path}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Falha no salvamento automático: {ex.Message}";
        }
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return string.IsNullOrEmpty(clean) ? "planta" : clean;
    }

    #endregion

    #region Desfazer / refazer

    private readonly UndoHistory _history = new();
    private readonly HashSet<(object, string?)> _pendingChanges = new();
    private bool _commitScheduled;
    private bool _restoring;

    /// <summary>Informado pelo canvas: durante um arraste nada é registrado; ao soltar, tudo vira um passo.</summary>
    [ObservableProperty] private bool _isDragging;

    partial void OnIsDraggingChanged(bool value)
    {
        // O que veio antes do arraste é outro passo
        CommitChanges(fromDrag: !value);
    }

    private void TrackChange(PlanChangedEventArgs e)
    {
        if (_restoring) return;
        if (e.Property == nameof(FloorPlan.UndoLimit))
        {
            _history.Limit = Plan!.UndoLimit;
            NotifyHistory();
            return;
        }
        _pendingChanges.Add((e.Source, e.Property));
        if (IsDragging || _commitScheduled) return;

        // Um comando altera várias propriedades seguidas: registra uma vez só, quando ele terminar
        _commitScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _commitScheduled = false;
            if (!IsDragging) CommitChanges();
        });
    }

    private void CommitChanges(bool fromDrag = false)
    {
        if (Plan == null || _pendingChanges.Count == 0) return;
        var canMerge = !fromDrag && _pendingChanges.All(c => c.Item2 != null);
        _history.Record(PlanSerializer.ToSnapshot(Plan), canMerge ? _pendingChanges.ToHashSet() : null);
        _pendingChanges.Clear();
        NotifyHistory();
    }

    private void ResetHistory(FloorPlan plan)
    {
        _pendingChanges.Clear();
        _history.Limit = plan.UndoLimit;
        _history.Reset(PlanSerializer.ToSnapshot(plan));
        NotifyHistory();
    }

    private void NotifyHistory()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private bool CanUndo => _history.UndoCount > 0;
    private bool CanRedo => _history.RedoCount > 0;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (IsDragging) return;
        CommitChanges();
        if (_history.Undo() is not { } state) return;
        Restore(state);
        StatusMessage = $"Desfeito. Passos restantes para desfazer: {_history.UndoCount}.";
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (IsDragging) return;
        CommitChanges();
        if (_history.Redo() is not { } state) return;
        Restore(state);
        StatusMessage = $"Refeito. Passos restantes para refazer: {_history.RedoCount}.";
    }

    private void Restore(string state)
    {
        if (Plan == null) return;
        // Os itens são recriados: a seleção é reencontrada pelo Id
        var selectedId = IdOf(SelectedItem);
        _restoring = true;
        try
        {
            SelectedItem = null;
            Plan.RestoreFrom(PlanSerializer.FromSnapshot(state));
        }
        finally
        {
            _restoring = false;
            _pendingChanges.Clear();
        }
        if (selectedId != null)
            SelectedItem = Plan.Areas.Cast<object>().Concat(Plan.Furniture).Concat(Plan.Areas.SelectMany(a => a.Openings))
                .FirstOrDefault(o => IdOf(o) == selectedId);
        NotifyHistory();
    }

    private static Guid? IdOf(object? item) => item switch
    {
        Area a => a.Id,
        FurnitureItem f => f.Id,
        Door d => d.Id,
        WallWindow w => w.Id,
        Passage v => v.Id,
        Gate g => g.Id,
        _ => null
    };

    #endregion

    #region Edição

    /// <summary>
    /// Adiciona uma área no centro do terreno. Formas: "Retangulo" (padrão), "L", "Triangulo" ou "Chanfro"
    /// (retângulo com um canto cortado). Depois, os vértices podem ser arrastados livremente.
    /// </summary>
    [RelayCommand]
    private void AddArea(string? shape)
    {
        if (Plan == null) return;
        var n = Plan.Areas.Count + 1;
        var w = Math.Min(4, Plan.LandWidth);
        var h = Math.Min(3, Plan.LandDepth);
        var shift = (n - 1) % 6 * 0.5;
        var x = Math.Round(Math.Clamp((Plan.LandWidth - w) / 2 + shift, 0, Plan.LandWidth - w), 2);
        var y = Math.Round(Math.Clamp((Plan.LandDepth - h) / 2 + shift, 0, Plan.LandDepth - h), 2);
        double hw = Math.Round(w / 2, 2), hh = Math.Round(h / 2, 2), c = Math.Round(Math.Min(w, h) / 3, 2);

        (double, double)[] points = shape switch
        {
            "L" => [(x, y), (x + hw, y), (x + hw, y + hh), (x + w, y + hh), (x + w, y + h), (x, y + h)],
            "Triangulo" => [(x, y), (x + w, y + h), (x, y + h)],
            "Chanfro" => [(x, y), (x + w - c, y), (x + w, y + c), (x + w, y + h), (x, y + h)],
            _ => [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]
        };
        var area = Area.FromPoints($"Área {n}", points);
        area.Color = ColorPresets[(n - 1) % 8];
        Plan.Areas.Add(area);
        SelectedItem = area;
        StatusMessage = "Área adicionada. Arraste para mover; arraste os vértices, os lados ou o ponto do meio de um lado para mudar a forma.";
    }

    [RelayCommand]
    private void AddDoor(AreaSide? side) => AddOpening(side, "uma porta", len =>
    {
        var width = Math.Min(0.8, len);
        return new Door { Width = width, Position = Math.Round((len - width) / 2, 2) };
    }, "Porta adicionada. Arraste-a ao longo da parede para posicioná-la.");

    [RelayCommand]
    private void AddWindow(AreaSide? side) => AddOpening(side, "uma janela", len =>
    {
        var width = Math.Min(1.2, len);
        return new WallWindow { Width = width, Position = Math.Round((len - width) / 2, 2) };
    }, "Janela adicionada. Arraste-a ao longo da parede para posicioná-la.");

    [RelayCommand]
    private void AddPassage(AreaSide? side) => AddOpening(side, "um vão livre", len =>
    {
        var width = Math.Min(0.9, len);
        return new Passage { Width = width, Position = Math.Round((len - width) / 2, 2) };
    }, "Vão livre adicionado. Arraste-o ao longo da parede para posicioná-lo.");

    [RelayCommand]
    private void AddGate(AreaSide? side) => AddOpening(side, "um portão", len =>
    {
        var width = Math.Min(3.0, len);
        // Deslizante: encosta no início do lado, deixando o resto livre para a folha correr
        return new Gate { Width = width, Position = Math.Round(Math.Min(0.2, len - width), 2) };
    }, "Portão adicionado. Arraste-o ao longo da parede; escolha o tipo no painel à direita.");

    private void AddOpening(AreaSide? side, string what, Func<double, IWallOpening> create, string done)
    {
        if (side?.Owner is not { } area || side.Index < 0)
        {
            StatusMessage = $"Escolha o lado da área onde colocar {what}.";
            return;
        }
        var opening = create(area.SideLength(side.Index));
        opening.SideIndex = side.Index;
        switch (opening)
        {
            case Door d: area.Doors.Add(d); break;
            case WallWindow w: area.Windows.Add(w); break;
            case Passage v: area.Passages.Add(v); break;
            case Gate g: area.Gates.Add(g); break;
        }
        SelectedItem = opening;
        StatusMessage = done;
    }

    /// <summary>Divide o lado ao meio, criando um vértice novo.</summary>
    [RelayCommand]
    private void SplitSide(AreaSide? side)
    {
        if (side?.Owner is not { } area || side.Index < 0) return;
        _history.BreakMerge();
        area.InsertVertex(side.Index, Math.Round(area.SideLength(side.Index) / 2, 3));
        StatusMessage = $"Vértice criado no meio do lado {side.Number}.";
    }

    /// <summary>Remove o vértice inicial do lado, unindo-o ao lado anterior.</summary>
    [RelayCommand]
    private void RemoveVertex(AreaSide? side)
    {
        if (side?.Owner is not { } area || side.Index < 0) return;
        var number = side.Number;
        _history.BreakMerge();
        StatusMessage = area.RemoveVertex(side.Index)
            ? $"Vértice {number} removido."
            : "Uma área precisa de pelo menos três vértices.";
    }

    [RelayCommand]
    private void RemovePassage(Passage? passage)
    {
        if (passage == null || Plan?.FindAreaOf(passage) is not { } area) return;
        area.Passages.Remove(passage);
        if (SelectedItem == passage) SelectedItem = area;
    }

    [RelayCommand]
    private void RemoveGate(Gate? gate)
    {
        if (gate == null || Plan?.FindAreaOf(gate) is not { } area) return;
        area.Gates.Remove(gate);
        if (SelectedItem == gate) SelectedItem = area;
    }

    [RelayCommand]
    private void RemoveWindow(WallWindow? window)
    {
        if (window == null || Plan?.FindAreaOf(window) is not { } area) return;
        area.Windows.Remove(window);
        if (SelectedItem == window) SelectedItem = area;
    }

    [RelayCommand]
    private void RemoveDoor(Door? door)
    {
        if (door == null || Plan?.FindAreaOf(door) is not { } area) return;
        area.Doors.Remove(door);
        if (SelectedItem == door) SelectedItem = area;
    }

    [RelayCommand]
    private void AddFurniture(FurnitureType type)
    {
        if (Plan == null) return;
        var info = FurnitureCatalog.Get(type);
        var area = ContextArea;
        double cx, cy;
        if (area is { Count: >= 3 })
        {
            var center = area.LabelAnchor().Center;
            (cx, cy) = (center.X, center.Y);
        }
        else
        {
            cx = Plan.LandWidth / 2;
            cy = Plan.LandDepth / 2;
        }

        var item = new FurnitureItem
        {
            Type = type,
            Width = info.Width,
            Height = info.Depth,
            X = Math.Round(cx - info.Width / 2, 2),
            Y = Math.Round(cy - info.Depth / 2, 2)
        };
        Plan.Furniture.Add(item);
        SelectedItem = item;
        StatusMessage = $"{info.Label} adicionado(a). Tecla R gira 90°.";
    }

    [RelayCommand]
    private void ResetFurnitureSize(FurnitureItem? item)
    {
        if (item == null) return;
        var info = FurnitureCatalog.Get(item.Type);
        item.Width = info.Width;
        item.Height = info.Depth;
    }

    [RelayCommand]
    private void DeleteSelected()
    {
        if (Plan == null) return;
        switch (SelectedItem)
        {
            case Area a:
                Plan.Areas.Remove(a);
                break;
            case FurnitureItem f:
                Plan.Furniture.Remove(f);
                break;
            case Door d:
                Plan.FindAreaOf(d)?.Doors.Remove(d);
                break;
            case WallWindow w:
                Plan.FindAreaOf(w)?.Windows.Remove(w);
                break;
            case Passage v:
                Plan.FindAreaOf(v)?.Passages.Remove(v);
                break;
            case Gate g:
                Plan.FindAreaOf(g)?.Gates.Remove(g);
                break;
            default:
                return;
        }
        SelectedItem = null;
    }

    [RelayCommand]
    private void RotateSelected()
    {
        _history.BreakMerge();
        if (SelectedItem is FurnitureItem f) f.Rotation = (f.Rotation + 90) % 360;
        else if (SelectedItem is Door d)
        {
            if (d.IsSwing) d.HingeAtStart = !d.HingeAtStart;
            else if (d.IsSingleSliding) d.SlidesToStart = !d.SlidesToStart;
            else if (d.SlidesOnFace) d.OpensInward = !d.OpensInward;
        }
        else if (SelectedItem is Gate { IsSliding: true } s) s.SlidesToStart = !s.SlidesToStart;
        else if (SelectedItem is Gate g) g.OpensInward = !g.OpensInward;
    }

    [RelayCommand]
    private void DuplicateSelected()
    {
        if (Plan == null) return;
        switch (SelectedItem)
        {
            case Area a:
            {
                var copy = a.Clone();
                copy.X = Math.Min(a.X + 0.5, Math.Max(0, Plan.LandWidth - a.BoundsWidth));
                copy.Y = Math.Min(a.Y + 0.5, Math.Max(0, Plan.LandDepth - a.BoundsHeight));
                Plan.Areas.Add(copy);
                SelectedItem = copy;
                break;
            }
            case FurnitureItem f:
            {
                var copy = f.Clone();
                copy.X += 0.3;
                copy.Y += 0.3;
                Plan.Furniture.Add(copy);
                SelectedItem = copy;
                break;
            }
        }
    }

    [RelayCommand]
    private void Nudge(string? direction)
    {
        var (dx, dy) = direction switch
        {
            "Left" => (-0.05, 0.0),
            "Right" => (0.05, 0.0),
            "Up" => (0.0, -0.05),
            "Down" => (0.0, 0.05),
            _ => (0.0, 0.0)
        };
        switch (SelectedItem)
        {
            case Area a:
                a.Translate(dx, dy);
                break;
            case FurnitureItem f:
                f.X = Math.Round(f.X + dx, 3);
                f.Y = Math.Round(f.Y + dy, 3);
                break;
            case IWallOpening d when Plan?.FindAreaOf(d) is { } area && area.IsValidSide(d.SideIndex):
            {
                // Só conta o movimento na direção do lado
                var dir = area.Direction(d.SideIndex);
                var along = dx * dir.X + dy * dir.Y;
                if (Math.Abs(along) < 1e-9) break;
                var max = Math.Max(0, area.SideLength(d.SideIndex) - d.Width);
                d.Position = Math.Clamp(Math.Round(d.Position + Math.Sign(along) * 0.05, 3), 0, max);
                break;
            }
        }
    }

    #region Camadas (ordem de desenho)

    [RelayCommand]
    private void BringForward() => Reorder(up: true, toEnd: false);

    [RelayCommand]
    private void SendBackward() => Reorder(up: false, toEnd: false);

    [RelayCommand]
    private void BringToFront() => Reorder(up: true, toEnd: true);

    [RelayCommand]
    private void SendToBack() => Reorder(up: false, toEnd: true);

    /// <summary>
    /// Muda a ordem de desenho do item selecionado. Um passo "para cima/baixo" pula até o próximo item
    /// que realmente se sobrepõe a ele, para a mudança sempre ter efeito visível.
    /// </summary>
    private void Reorder(bool up, bool toEnd)
    {
        if (Plan == null) return;
        var moved = SelectedItem switch
        {
            FurnitureItem f => MoveInList(Plan.Furniture, f, up, toEnd, Overlaps),
            Area a => MoveInList(Plan.Areas, a, up, toEnd, Overlaps),
            _ => (bool?)null
        };
        if (moved == null) return;
        StatusMessage = moved.Value
            ? (up ? "Item movido para cima." : "Item movido para baixo.")
            : (up ? "O item já está acima dos que o cobrem." : "O item já está abaixo dos que o cobrem.");
    }

    private static bool MoveInList<T>(ObservableCollection<T> list, T item, bool up, bool toEnd, Func<T, T, bool> overlaps)
    {
        var i = list.IndexOf(item);
        if (i < 0) return false;
        int target;
        if (toEnd)
            target = up ? list.Count - 1 : 0;
        else
        {
            target = i;
            for (var j = up ? i + 1 : i - 1; j >= 0 && j < list.Count; j += up ? 1 : -1)
                if (overlaps(item, list[j])) { target = j; break; }
        }
        if (target == i) return false;
        list.Move(i, target);
        return true;
    }

    private static bool Overlaps(Area a, Area b) =>
        a.X < b.X + b.BoundsWidth && b.X < a.X + a.BoundsWidth && a.Y < b.Y + b.BoundsHeight && b.Y < a.Y + a.BoundsHeight;

    private static bool Overlaps(FurnitureItem a, FurnitureItem b)
    {
        var (ax0, ay0, ax1, ay1) = BoundsOf(a);
        var (bx0, by0, bx1, by1) = BoundsOf(b);
        return ax0 < bx1 && bx0 < ax1 && ay0 < by1 && by0 < ay1;
    }

    /// <summary>Caixa envolvente do objeto já considerando a rotação.</summary>
    private static (double X0, double Y0, double X1, double Y1) BoundsOf(FurnitureItem f)
    {
        var rad = f.Rotation * Math.PI / 180;
        var hw = (Math.Abs(f.Width * Math.Cos(rad)) + Math.Abs(f.Height * Math.Sin(rad))) / 2;
        var hh = (Math.Abs(f.Width * Math.Sin(rad)) + Math.Abs(f.Height * Math.Cos(rad))) / 2;
        var cx = f.X + f.Width / 2;
        var cy = f.Y + f.Height / 2;
        return (cx - hw, cy - hh, cx + hw, cy + hh);
    }

    #endregion

    [RelayCommand]
    private void SetAreaColor(string? color)
    {
        _history.BreakMerge();
        if (SelectedItem is Area a && color != null) a.Color = color;
    }

    #endregion
}
