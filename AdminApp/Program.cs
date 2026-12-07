using AdminApp.Config;
using AdminApp.Forms;
using AdminApp.Services;

namespace AdminApp;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var config = AppConfig.Load();
        IApiClient api = config.UseFake
            ? new FakeApiClient()
            : new ApiClient(config.BaseUrl);

        try
        {
            while (true)
            {
                using var login = new LoginForm(api, config.UseFake ? "FAKE (offline)" : config.BaseUrl);
                if (login.ShowDialog() != DialogResult.OK || login.LoginResult == null)
                    break;

                using var main = new MainForm(api, login.LoginResult.User);
                Application.Run(main);

                if (!main.ReloginRequested)
                    break;
            }
        }
        finally
        {
            (api as IDisposable)?.Dispose();
        }
    }
}
