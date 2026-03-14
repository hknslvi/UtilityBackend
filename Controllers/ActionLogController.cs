using DatabaseCrudApi.Models;
using DatabaseCrudApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("api")]
public class ActionLogController : ControllerBase
{
    private readonly IActionLogService _actionLogService;
    private readonly ILogger<ActionLogController> _logger;

    public ActionLogController(IActionLogService actionLogService, ILogger<ActionLogController> logger)
    {
        _actionLogService = actionLogService;
        _logger = logger;
    }

    [HttpPost("actionlog")]
    public async Task<IActionResult> LogAction([FromBody] FrontendActionLogRequest request)
    {
        try
        {
            var metadata = new Dictionary<string, object?>
            {
                ["UserAgent"] = request.Metadata?.GetValueOrDefault("userAgent"),
                ["Url"] = request.Metadata?.GetValueOrDefault("url"),
                ["Path"] = request.Metadata?.GetValueOrDefault("path")
            };

            // Metadata'dan diğer alanları ekle
            if (request.Metadata != null)
            {
                foreach (var item in request.Metadata)
                {
                    if (!metadata.ContainsKey(item.Key))
                    {
                        metadata[item.Key] = item.Value;
                    }
                }
            }

            // Frontend'den gelen action'ı Aksiyon olarak ekle
            var frontendAction = request.Action ?? "Unknown";
            
            // Eğer "API Çağrısı:" ile başlıyorsa, endpoint açıklamasını ekle
            if (frontendAction.StartsWith("API Çağrısı:"))
            {
                // Format: "API Çağrısı: GET /labelobjects/6/5"
                var colonIndex = frontendAction.IndexOf(':');
                if (colonIndex >= 0 && colonIndex < frontendAction.Length - 1)
                {
                    var afterColon = frontendAction.Substring(colonIndex + 1).Trim();
                    var parts = afterColon.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2)
                    {
                        var method = parts[0];
                        var endpoint = parts[1];
                        // /api prefix'i olmayabilir, ekle
                        var fullPath = endpoint.StartsWith("/api/") ? endpoint : $"/api{endpoint}";
                        var description = GetEndpointDescription(method, fullPath);
                        frontendAction = description; // "API Çağrısı:" prefix'ini kaldır
                    }
                }
            }
            
            metadata["Aksiyon"] = frontendAction;

            await _actionLogService.LogFrontendActionAsync(
                frontendAction,
                request.UserId,
                metadata
            );

            return Ok(ApiResponse<object>.SuccessResponse(new { message = "Action logged" }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Frontend action log hatası");
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Action log hatası"));
        }
    }

    private static string GetEndpointDescription(string method, string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "Bilinmeyen Endpoint";
        }

        // Path'i normalize et (query string'i kaldır)
        var normalizedPath = path.Split('?')[0].ToLower();
        var originalPath = path.Split('?')[0]; // Parametreleri çıkarmak için orijinal path

        // Method ve path'e göre açıklayıcı metin döndür
        return (method.ToUpper(), normalizedPath) switch
        {
            // Health Check
            ("GET", "/") => "Health Check",
            ("GET", "/api/test") => "Veritabanı Bağlantı Testi",
            
            // Tables
            ("GET", "/api/tables") => "Tabloları Listele",
            ("GET", var p) when p.StartsWith("/api/schema/") => 
                $"Tablo Şemasını Getir ({ExtractTableName(originalPath, "/api/schema/")})",
            
            // User
            ("GET", "/api/user") => "Kullanıcı Bilgisini Getir",
            
            // Records
            ("GET", var p) when p.StartsWith("/api/records/") && p.EndsWith("/filter") => 
                $"Kayıtları Filtrele ({ExtractTableName(originalPath, "/api/records/", "/filter")})",
            ("GET", var p) when p.StartsWith("/api/records/") && p.EndsWith("/check") => 
                $"Kayıt Kontrolü ({ExtractTableName(originalPath, "/api/records/", "/check")})",
            ("GET", var p) when p.StartsWith("/api/records/") => 
                $"Kayıtları Listele ({ExtractTableName(originalPath, "/api/records/")})",
            
            // CRUD Operations
            ("POST", var p) when p.StartsWith("/api/create/") => 
                $"Kayıt Oluştur ({ExtractTableName(originalPath, "/api/create/")})",
            ("PUT", var p) when p.StartsWith("/api/update/") => 
                ExtractUpdateDescription(originalPath),
            ("DELETE", var p) when p.StartsWith("/api/delete/") => 
                ExtractDeleteDescription(originalPath),
            
            // Label Objects
            ("GET", var p) when p.StartsWith("/api/labelobjects/check/") => 
                $"Label Object Kontrolü (LabelID: {ExtractLabelId(originalPath, "/api/labelobjects/check/")})",
            ("GET", var p) when p.StartsWith("/api/labelobjects/") => 
                ExtractLabelObjectsDescription(originalPath),
            
            // Action Log
            ("POST", "/api/actionlog") => "Frontend Action Log",
            
            // Default
            _ => $"{method} {path}"
        };
    }

    private static string ExtractTableName(string path, string prefix, string? suffix = null)
    {
        var startIndex = prefix.Length;
        var endIndex = suffix != null ? path.IndexOf(suffix, startIndex) : path.Length;
        if (endIndex == -1) endIndex = path.Length;
        
        var tableName = path.Substring(startIndex, endIndex - startIndex);
        return tableName;
    }

    private static string ExtractUpdateDescription(string path)
    {
        // /api/update/{tableName}/{id}
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4)
        {
            var tableName = parts[2];
            var id = parts[3];
            return $"Kayıt Güncelle ({tableName}, ID: {id})";
        }
        return "Kayıt Güncelle";
    }

    private static string ExtractDeleteDescription(string path)
    {
        // /api/delete/{tableName}/{id}
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4)
        {
            var tableName = parts[2];
            var id = parts[3];
            return $"Kayıt Sil ({tableName}, ID: {id})";
        }
        return "Kayıt Sil";
    }

    private static string ExtractLabelId(string path, string prefix)
    {
        var startIndex = prefix.Length;
        var labelId = path.Substring(startIndex);
        return labelId;
    }

    private static string ExtractLabelObjectsDescription(string path)
    {
        // /api/labelobjects/{labelId}/{enumValue}
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4)
        {
            var labelId = parts[2];
            var enumValue = parts[3];
            
            // Enum değerini tablo adına çevir
            var enumToTableName = new Dictionary<string, string>
            {
                { "0", "VpStringResource" },
                { "1", "VpTransaction" },
                { "2", "VpTransactionAttributes" },
                { "3", "VpTransactionConfig" },
                { "4", "VpTransactionLoggingConfig" },
                { "5", "VpDefaultLogConfig" },
                { "6", "VpFraudMapConfig" },
                { "7", "VpCMSContentParameters" }
            };
            
            var tableName = enumToTableName.GetValueOrDefault(enumValue, $"Enum:{enumValue}");
            return $"Label Object Kayıtlarını Getir (LabelID: {labelId}, {tableName})";
        }
        return "Label Object Kayıtlarını Getir";
    }
}

public class FrontendActionLogRequest
{
    public string? Action { get; set; }
    public string? Source { get; set; }
    public string? UserId { get; set; }
    public string? Timestamp { get; set; }
    public Dictionary<string, object?>? Metadata { get; set; }
}

