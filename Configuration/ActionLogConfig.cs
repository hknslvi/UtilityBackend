namespace DatabaseCrudApi.Configuration;

public class ActionLogConfig
{
    public bool Enabled { get; set; } = true;
    public string LogDirectory { get; set; } = "logs/actions";
    public string LogFileNameFormat { get; set; } = "actions-{date}.log";
    public bool LogBackendActions { get; set; } = true;
    public bool LogFrontendActions { get; set; } = true;
    public string LogLevel { get; set; } = "Information"; // Information, Warning, Error, All
    public bool IncludeRequestHeaders { get; set; } = false;
    public bool IncludeRequestBody { get; set; } = false;
    public bool IncludeResponseBody { get; set; } = false;
    public int MaxLogFileSizeMB { get; set; } = 10;
    public int MaxLogFiles { get; set; } = 30; // Günlük log dosyaları için
}

