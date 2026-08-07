namespace CrossShort;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Single instance guard.
        using var mutex = new Mutex(true, "CrossShort_SingleInstance", out bool createdNew);
        if (!createdNew)
            return;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }
}
