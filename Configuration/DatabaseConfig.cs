namespace DatabaseCrudApi.Configuration;

public class DatabaseConfig
{
    public string Server { get; set; } = "localhost";
    public int Port { get; set; } = 1433;
    public string Database { get; set; } = string.Empty;
    public int MaxPoolSize { get; set; } = 10;
    public int MinPoolSize { get; set; } = 0;
    public int ConnectionTimeout { get; set; } = 30;
    public int RequestTimeout { get; set; } = 30;
}

