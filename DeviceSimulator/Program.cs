using DeviceSimulator.Config;

namespace DeviceSimulator;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var config = DeviceConfig.Load(args);
        Application.Run(new MainForm(config));
    }
}
