using System;
using System.Collections.Generic;
using TutiEditor.Models;

namespace TutiEditor.Services;

/// <summary>
/// Histórico de desfazer/refazer. Guarda fotografias (JSON) do projeto: a atual e as anteriores a cada passo.
/// Alterações seguidas nas mesmas propriedades (digitar um nome, segurar uma seta) viram um passo só.
/// </summary>
public class UndoHistory
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1);

    private readonly List<string> _undo = new();
    private readonly List<string> _redo = new();
    private string _current = "";
    private int _limit = FloorPlan.DefaultUndoLimit;

    // O que mudou no último passo; null = o próximo passo não pode se juntar a ele
    private HashSet<(object, string?)>? _lastChanges;
    private DateTime _lastTime;

    public int UndoCount => _undo.Count;
    public int RedoCount => _redo.Count;

    /// <summary>Quantidade máxima de passos; ao diminuir, os mais antigos são descartados.</summary>
    public int Limit
    {
        get => _limit;
        set
        {
            _limit = Math.Clamp(value, 1, FloorPlan.MaxUndoLimit);
            Trim();
        }
    }

    /// <summary>Começa um histórico vazio a partir do estado dado.</summary>
    public void Reset(string state)
    {
        _undo.Clear();
        _redo.Clear();
        _current = state;
        _lastChanges = null;
    }

    /// <summary>Impede que a próxima alteração seja juntada ao passo anterior.</summary>
    public void BreakMerge() => _lastChanges = null;

    /// <summary>Registra o novo estado. <paramref name="changes"/> null = passo que nunca se junta a outro.</summary>
    public void Record(string state, HashSet<(object, string?)>? changes)
    {
        if (state == _current) return;

        var now = DateTime.UtcNow;
        var merge = changes != null && _lastChanges != null && _undo.Count > 0 &&
                    now - _lastTime < MergeWindow && _lastChanges.SetEquals(changes);
        if (!merge) _undo.Add(_current);
        _current = state;
        _redo.Clear();
        _lastChanges = changes;
        _lastTime = now;

        // Foi e voltou dentro do mesmo passo: não sobrou nada para desfazer
        if (merge && _undo[^1] == state)
        {
            _undo.RemoveAt(_undo.Count - 1);
            _lastChanges = null;
        }
        Trim();
    }

    /// <summary>Volta um passo e devolve o estado a restaurar, ou null se não houver.</summary>
    public string? Undo() => Step(_undo, _redo);

    /// <summary>Avança um passo desfeito e devolve o estado a restaurar, ou null se não houver.</summary>
    public string? Redo() => Step(_redo, _undo);

    private string? Step(List<string> from, List<string> to)
    {
        if (from.Count == 0) return null;
        to.Add(_current);
        _current = from[^1];
        from.RemoveAt(from.Count - 1);
        _lastChanges = null;
        return _current;
    }

    private void Trim()
    {
        if (_undo.Count > _limit) _undo.RemoveRange(0, _undo.Count - _limit);
        if (_redo.Count > _limit) _redo.RemoveRange(0, _redo.Count - _limit);
    }
}
