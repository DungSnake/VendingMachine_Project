using Microsoft.Extensions.Configuration;

namespace DeviceSimulator.Config;

public class DeviceConfig
{
    public string MqttHost { get; init; } = "localhost";
    public int MqttPort { get; init; } = 1883;
    public string MqttUsername { get; init; } = "device";
    public string MqttPassword { get; init; } = "";
    public string MachineCode { get; init; } = "M01";

    public static DeviceConfig Load(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
            .Build();

        var machineCode = config["Device:MachineCode"] ?? "M01";

        // Cho phép truyền mã máy qua dòng lệnh để chạy cùng lúc nhiều máy (VD: DeviceSimulator.exe M02 hoặc --machine M02)
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--machine", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                machineCode = args[i + 1].Trim();
                break;
            }
            if (!args[i].StartsWith('-'))
            {
                machineCode = args[i].Trim();
                break;
            }
        }

        return new DeviceConfig
        {
            MqttHost = config["Mqtt:Host"] ?? "localhost",
            MqttPort = config.GetValue("Mqtt:Port", 1883),
            MqttUsername = config["Mqtt:Username"] ?? "device",
            MqttPassword = config["Mqtt:Password"] ?? "",
            MachineCode = string.IsNullOrWhiteSpace(machineCode) ? "M01" : machineCode.ToUpperInvariant()
        };
    }
}
