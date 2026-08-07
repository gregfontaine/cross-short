using System.Text.Json;

namespace CrossShort;

/// <summary>
/// Loads shortcuts from snippets.json (a flat {"shortcut": "expansion"} object)
/// and reloads automatically when the file changes on disk.
/// </summary>
public sealed class SnippetStore : IDisposable
{
    public event Action? Changed;

    public string FilePath { get; }
    public IReadOnlyDictionary<string, string> Snippets => _snippets;

    private Dictionary<string, string> _snippets = new();
    private readonly FileSystemWatcher _watcher;

    public SnippetStore(string filePath)
    {
        FilePath = filePath;
        Load();

        _watcher = new FileSystemWatcher(Path.GetDirectoryName(filePath)!, Path.GetFileName(filePath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
            EnableRaisingEvents = true
        };
        _watcher.Changed += (_, _) => ReloadDebounced();
        _watcher.Created += (_, _) => ReloadDebounced();
        _watcher.Renamed += (_, _) => ReloadDebounced();
    }

    private System.Threading.Timer? _debounce;

    private void ReloadDebounced()
    {
        _debounce?.Dispose();
        _debounce = new System.Threading.Timer(_ =>
        {
            Load();
            Changed?.Invoke();
        }, null, 300, Timeout.Infinite);
    }

    public void Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                _snippets = new Dictionary<string, string>();
                return;
            }
            var json = EscapeRawNewlinesInStrings(File.ReadAllText(FilePath));
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            _snippets = parsed ?? new Dictionary<string, string>();
        }
        catch
        {
            // Bad JSON mid-edit: keep the previous snippet set.
        }
    }

    /// <summary>
    /// Strict JSON forbids raw line breaks inside strings, but they are much
    /// nicer to type for multi-line snippets — so escape them before parsing.
    /// </summary>
    private static string EscapeRawNewlinesInStrings(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length + 16);
        bool inString = false, escaped = false;
        foreach (char c in raw)
        {
            if (inString)
            {
                if (escaped) { escaped = false; sb.Append(c); continue; }
                switch (c)
                {
                    case '\\': escaped = true; sb.Append(c); continue;
                    case '"': inString = false; sb.Append(c); continue;
                    case '\r': continue; // swallow; the \n that follows handles it
                    case '\n': sb.Append("\\n"); continue;
                    case '\t': sb.Append("\\t"); continue;
                    default: sb.Append(c); continue;
                }
            }
            if (c == '"') inString = true;
            sb.Append(c);
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _debounce?.Dispose();
    }
}
