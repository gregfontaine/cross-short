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
            var json = File.ReadAllText(FilePath);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            _snippets = parsed ?? new Dictionary<string, string>();
        }
        catch
        {
            // Bad JSON mid-edit: keep the previous snippet set.
        }
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _debounce?.Dispose();
    }
}
