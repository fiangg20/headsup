namespace HeadsUp;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "HeadsUp.SingleInstance.Mutex", out bool first);
        if (!first)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        bool hidden = args.Contains("--tray");
        Application.Run(new MainForm(hidden));
    }
}
