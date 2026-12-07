using MySqlConnector;

namespace Server.Infrastructure;

public interface IDbConnectionFactory { MySqlConnection Create(); }

public class MySqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public MySqlConnectionFactory(IConfiguration config)
    {
        var raw = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Thiếu ConnectionStrings:Default");

        // Mặc định MySqlConnector đọc cột CHAR(36) thành Guid, nhưng model dùng string
        // (request_id, dispense_request_id) nên Dapper không ép kiểu được. Giữ UUID là chuỗi.
        _connectionString = new MySqlConnectionStringBuilder(raw)
        {
            GuidFormat = MySqlGuidFormat.None
        }.ConnectionString;
    }

    public MySqlConnection Create() => new(_connectionString);
}
