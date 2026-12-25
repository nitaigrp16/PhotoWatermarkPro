using System.Text.Json;

namespace PhotoWatermarkPro.Core.History;

/// <summary>
/// Lightweight bounded undo/redo stack storing serialized editor state snapshots
/// rather than full-resolution image copies.
/// </summary>
public sealed class UndoRedoManager<T>
{
    private readonly LinkedList<string> _undoStack = new();
    private readonly Stack<string> _redoStack = new();
    private string? _currentSnapshot;
    private int _maxEntries;

    public int MaxEntries
    {
        get => _maxEntries;
        set
        {
            _maxEntries = Math.Clamp(value, 5, 200);
            TrimUndo();
        }
    }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int UndoCount => _undoStack.Count;
    public int RedoCount => _redoStack.Count;

    public event EventHandler? StateChanged;

    public UndoRedoManager(int maxEntries = 50)
    {
        _maxEntries = Math.Clamp(maxEntries, 5, 200);
    }

    public void Initialize(T initialState)
    {
        _undoStack.Clear();
        _redoStack.Clear();
        _currentSnapshot = Serialize(initialState);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Record(T newState)
    {
        var json = Serialize(newState);
        if (_currentSnapshot is not null && string.Equals(_currentSnapshot, json, StringComparison.Ordinal))
            return;

        if (_currentSnapshot is not null)
        {
            _undoStack.AddLast(_currentSnapshot);
            TrimUndo();
        }

        _currentSnapshot = json;
        _redoStack.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool TryUndo(out T? state)
    {
        state = default;
        if (!CanUndo) return false;

        if (_currentSnapshot is not null)
            _redoStack.Push(_currentSnapshot);

        _currentSnapshot = _undoStack.Last!.Value;
        _undoStack.RemoveLast();
        state = Deserialize(_currentSnapshot);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return state is not null;
    }

    public bool TryRedo(out T? state)
    {
        state = default;
        if (!CanRedo) return false;

        if (_currentSnapshot is not null)
            _undoStack.AddLast(_currentSnapshot);

        _currentSnapshot = _redoStack.Pop();
        state = Deserialize(_currentSnapshot);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return state is not null;
    }

    private void TrimUndo()
    {
        while (_undoStack.Count > _maxEntries)
            _undoStack.RemoveFirst();
    }

    private static string Serialize(T value) => JsonSerializer.Serialize(value);
    private static T? Deserialize(string json) => JsonSerializer.Deserialize<T>(json);
}
