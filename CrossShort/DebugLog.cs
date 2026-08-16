namespace CrossShort;

/// <summary>Lightweight diagnostic log at %LOCALAPPDATA%\CrossShort\debug.log.</summary>
public static class DebugLog
{
    private static readonly object Lock = new();
    private static readonly string LogPath;

    static DebugLog()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrossShort");
        Directory.CreateDirectory(dir);
        LogPath = Path.Combine(dir, "debug.log");
    }

    public static void Write(string message)
    {
        try
        {
            lock (Lock)
                File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch { }
    }
}
