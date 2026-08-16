using System.Diagnostics;

namespace CrossShort;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly KeyboardHook _hook;
    private readonly SnippetStore _store;
    private readonly ExpansionEngine _engine;
    private readonly string _repoDir;
    private bool _paused;

    public TrayApplicationContext()
    {
        _repoDir = FindRepoDir();
        _store = new SnippetStore(Path.Combine(_repoDir, "snippets.json"));
        _engine = new ExpansionEngine(_store);
        _hook = new KeyboardHook();

        _hook.CharTyped += c => { DebugLog.Write($"char '{c}'"); if (!_paused) _engine.OnChar(c); };
        _hook.BackspacePressed += () => _engine.OnBackspace();
        _hook.BufferResetKey += () => _engine.Reset();

        // Never block the hook thread: injection (which sleeps) runs on the pool,
        // after a short delay so the shortcut's final keystroke lands first.
        _engine.ExpansionTriggered += (len, text) => Task.Run(() =>
        {
            DebugLog.Write($"trigger: len {len}");
            Thread.Sleep(30);
            TextInjector.ReplaceText(len, text);
        });

        var menu = new ContextMenuStrip();

        var pauseItem = new ToolStripMenuItem("Pause expansion");
        pauseItem.Click += (_, _) =>
        {
            _paused = !_paused;
            pauseItem.Checked = _paused;
            _trayIcon!.Text = TrayTitle();
        };

        var editItem = new ToolStripMenuItem("Edit snippets…");
        editItem.Click += (_, _) => Process.Start(new ProcessStartInfo(_store.FilePath) { UseShellExecute = true });

        var reloadItem = new ToolStripMenuItem("Reload snippets");
        reloadItem.Click += (_, _) =>
        {
            _store.Load();
            _trayIcon!.Text = TrayTitle();
        };

        var syncItem = new ToolStripMenuItem("Sync with GitHub");
        syncItem.Click += (_, _) => Task.Run(() =>
        {
            string result = GitSync.Sync(_repoDir);
            _trayIcon!.BalloonTipTitle = "CrossShort sync";
            _trayIcon.BalloonTipText = result.Length > 250 ? result[..250] : result;
            _trayIcon.ShowBalloonTip(4000);
        });

        var autostartItem = new ToolStripMenuItem("Start with Windows") { Checked = Autostart.IsEnabled() };
        autostartItem.Click += (_, _) =>
        {
            if (Autostart.IsEnabled()) Autostart.Disable();
            else Autostart.Enable();
            autostartItem.Checked = Autostart.IsEnabled();
        };

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitThread();

        menu.Items.Add(pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(editItem);
        menu.Items.Add(reloadItem);
        menu.Items.Add(syncItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(autostartItem);
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true,
            Text = TrayTitle()
        };

        _store.Changed += () =>
        {
            _trayIcon.Text = TrayTitle();
        };
    }

    private string TrayTitle()
    {
        string t = $"CrossShort — {_store.Snippets.Count} snippet(s){(_paused ? " (paused)" : "")}";
        return t.Length > 63 ? t[..63] : t; // NotifyIcon.Text max length
    }

    private static string FindRepoDir()
    {
        // Walk up from the exe looking for snippets.json (repo root).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var d = dir; d != null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "snippets.json")))
                return d.FullName;
        }
        // Fallback: keep snippets next to the exe.
        string fallback = Path.Combine(AppContext.BaseDirectory, "snippets.json");
        if (!File.Exists(fallback))
            File.WriteAllText(fallback, "{\n}\n");
        return AppContext.BaseDirectory;
    }

    protected override void ExitThreadCore()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _hook.Dispose();
        _store.Dispose();
        base.ExitThreadCore();
    }
}
