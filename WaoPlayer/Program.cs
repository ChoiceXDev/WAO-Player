namespace WaoPlayer;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        // Der Installer erkennt über diesen Mutex, dass der Player noch läuft.
        using var mutex = new Mutex(true, "WeAreOne-Player-SingleInstance");
        Application.Run(new MainForm());
        GC.KeepAlive(mutex);
    }
}
