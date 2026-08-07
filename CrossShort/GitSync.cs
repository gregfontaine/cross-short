using System.Diagnostics;

namespace CrossShort;

/// <summary>
/// Syncs the repo containing snippets.json with GitHub: pull remote changes,
/// commit and push local ones. Relies on the user's existing git credentials.
/// </summary>
public static class GitSync
{
    public static string Sync(string repoDir)
    {
        var log = new List<string>();

        var status = Run(repoDir, "status --porcelain -- snippets.json", log);
        if (!string.IsNullOrWhiteSpace(status.Output))
        {
            Run(repoDir, "add snippets.json", log);
            Run(repoDir, "commit -m \"Update snippets\"", log);
        }

        Run(repoDir, "pull --rebase", log);
        Run(repoDir, "push", log);

        return string.Join(Environment.NewLine, log);
    }

    private static (int ExitCode, string Output) Run(string dir, string args, List<string> log)
    {
        var psi = new ProcessStartInfo("git", args)
        {
            WorkingDirectory = dir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var p = Process.Start(psi)!;
        string stdout = p.StandardOutput.ReadToEnd();
        string stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(30000);
        string combined = (stdout + stderr).Trim();
        log.Add($"git {args}: {(combined.Length > 0 ? combined : "ok")}");
        return (p.HasExited ? p.ExitCode : -1, stdout);
    }
}
