namespace DatabaseCrudApi.Services;

public interface IActionLogService
{
    Task LogActionAsync(string action, string source, Dictionary<string, object?>? metadata = null);
    Task LogBackendActionAsync(string method, string path, int statusCode, string? userId = null, Dictionary<string, object?>? metadata = null);
    Task LogFrontendActionAsync(string action, string? userId = null, Dictionary<string, object?>? metadata = null);
}

