using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace AdminApp.Config;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

public class AppConfig
{
    public string BaseUrl { get; init; } = "http://localhost:5000/api";
    public bool UseFake { get; init; }

    public static AppConfig Load()
    {
        var cfg = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
            .Build();

        return new AppConfig
        {
            BaseUrl = (cfg["Api:BaseUrl"] ?? "http://localhost:5000/api").TrimEnd('/'),
            UseFake = cfg.GetValue("Api:UseFake", false)
        };
    }
}
