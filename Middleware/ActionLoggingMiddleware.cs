using DatabaseCrudApi.Services;
using System.Diagnostics;
using System.Text;

namespace DatabaseCrudApi.Middleware;

public class ActionLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IActionLogService _actionLogService;
    private readonly IConfiguration _configuration;

    public ActionLoggingMiddleware(RequestDelegate next, IActionLogService actionLogService, IConfiguration configuration)
    {
        _next = next;
        _actionLogService = actionLogService;
        _configuration = configuration;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var config = _configuration.GetSection("ActionLog").Get<DatabaseCrudApi.Configuration.ActionLogConfig>();
        if (config == null || !config.Enabled || !config.LogBackendActions)
        {
            await _next(context);
            return;
        }

        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "";
        
        // Path'i normalize et (query string'i kaldır) - frontend action log kontrolü için
        var normalizedPath = path.Split('?')[0].ToLower();
        
        // Path'i açıklayıcı metne çevir
        var endpointDescription = GetEndpointDescription(method, path);
        
        // Kullanıcı adını al - UserController'daki mantığı kullan
        var userId = Environment.UserName ?? "Unknown";

        // Request body'yi oku (eğer config'de isteniyorsa)
        string? requestBody = null;
        if (config.IncludeRequestBody && context.Request.ContentLength > 0)
        {
            context.Request.EnableBuffering();
            var bodyStream = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
            requestBody = await bodyStream.ReadToEndAsync();
            context.Request.Body.Position = 0;
        }

        // Response body'yi yakalamak için stream'i değiştir
        var originalBodyStream = context.Response.Body;
        string? responseBody = null;
        if (config.IncludeResponseBody)
        {
            using var responseBodyStream = new MemoryStream();
            context.Response.Body = responseBodyStream;

            await _next(context);

            responseBodyStream.Seek(0, SeekOrigin.Begin);
            responseBody = await new StreamReader(responseBodyStream).ReadToEndAsync();
            responseBodyStream.Seek(0, SeekOrigin.Begin);
            await responseBodyStream.CopyToAsync(originalBodyStream);
        }
        else
        {
            await _next(context);
        }

        // IP adresini doğru şekilde al (öncelik sırasına göre)
        string? ipAddress = null;
        
        // 1. X-Client-IP header'ını kontrol et (frontend'den gönderilen gerçek client IP)
        ipAddress = context.Request.Headers["X-Client-IP"].FirstOrDefault();
        
        // 2. X-Forwarded-For header'ını kontrol et (proxy/load balancer arkasında)
        if (string.IsNullOrEmpty(ipAddress))
        {
            var xForwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(xForwardedFor))
            {
                // Birden fazla IP varsa ilkini al (gerçek client IP)
                ipAddress = xForwardedFor.Split(',').FirstOrDefault()?.Trim();
            }
        }
        
        // 3. X-Real-IP header'ını kontrol et
        if (string.IsNullOrEmpty(ipAddress))
        {
            ipAddress = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        }
        
        // 4. CF-Connecting-IP header'ını kontrol et (Cloudflare)
        if (string.IsNullOrEmpty(ipAddress))
        {
            ipAddress = context.Request.Headers["CF-Connecting-IP"].FirstOrDefault();
        }
        
        // 5. RemoteIpAddress'i kontrol et (son çare)
        if (string.IsNullOrEmpty(ipAddress))
        {
            ipAddress = context.Connection.RemoteIpAddress?.ToString();
        }
        
        // IPv6 localhost'u IPv4'e çevir (sadece gerçekten localhost ise)
        if (ipAddress == "::1" || ipAddress == "::ffff:127.0.0.1")
        {
            ipAddress = "127.0.0.1";
        }

        var metadata = new Dictionary<string, object?>();
        
        // Endpoint açıklamasını ekle (Aksiyon key'i ile)
        // Frontend action log endpoint'i için özel işlem yapma (ActionLogController'da işlenecek)
        if (normalizedPath != "/api/actionlog" || method.ToUpper() != "POST")
        {
            metadata["Aksiyon"] = endpointDescription;
        }
        
        // IP'yi her zaman ekle (localhost olsa bile)
        if (!string.IsNullOrEmpty(ipAddress))
        {
            metadata["IP"] = ipAddress;
        }

        if (config.IncludeRequestHeaders)
        {
            var headers = new Dictionary<string, string>();
            foreach (var header in context.Request.Headers)
            {
                headers[header.Key] = header.Value.ToString();
            }
            metadata["RequestHeaders"] = headers;
        }

        if (requestBody != null)
        {
            metadata["RequestBody"] = requestBody;
        }

        if (responseBody != null)
        {
            metadata["ResponseBody"] = responseBody;
        }

        // Log action
        await _actionLogService.LogBackendActionAsync(
            method,
            path,
            context.Response.StatusCode,
            userId,
            metadata
        );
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

