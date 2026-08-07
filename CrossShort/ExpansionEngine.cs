using System.Text;

namespace CrossShort;

/// <summary>
/// Keeps a rolling buffer of recently typed characters and fires when the
/// buffer's tail matches a shortcut. Longest shortcut wins on overlap.
/// </summary>
public sealed class ExpansionEngine
{
    private const int MaxBuffer = 64;

    private readonly StringBuilder _buffer = new();
    private readonly SnippetStore _store;

    /// <summary>(shortcutLength, replacementText)</summary>
    public event Action<int, string>? ExpansionTriggered;

    public ExpansionEngine(SnippetStore store) => _store = store;

    public void OnChar(char c)
    {
        _buffer.Append(c);
        if (_buffer.Length > MaxBuffer)
            _buffer.Remove(0, _buffer.Length - MaxBuffer);

        string tail = _buffer.ToString();
        string? bestShortcut = null;
        foreach (var shortcut in _store.Snippets.Keys)
        {
            if (shortcut.Length > 0 && tail.EndsWith(shortcut, StringComparison.Ordinal))
            {
                if (bestShortcut == null || shortcut.Length > bestShortcut.Length)
                    bestShortcut = shortcut;
            }
        }

        if (bestShortcut != null)
        {
            _buffer.Clear();
            ExpansionTriggered?.Invoke(bestShortcut.Length, _store.Snippets[bestShortcut]);
        }
    }

    public void OnBackspace()
    {
        if (_buffer.Length > 0)
            _buffer.Remove(_buffer.Length - 1, 1);
    }

    public void Reset() => _buffer.Clear();
}
