using DatabaseCrudApi.Configuration;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Linq;

namespace DatabaseCrudApi.Services;

public class ActionLogService : IActionLogService
{
    private readonly ActionLogConfig _config;
    private readonly ILogger<ActionLogService> _logger;
    private readonly string _logDirectory;
    private static readonly SemaphoreSlim _fileLock = new SemaphoreSlim(1, 1);

    public ActionLogService(IConfiguration configuration, ILogger<ActionLogService> logger)
    {
        _config = configuration.GetSection("ActionLog").Get<ActionLogConfig>() ?? new ActionLogConfig();
        _logger = logger;
        _logDirectory = Path.IsPathRooted(_config.LogDirectory) 
            ? _config.LogDirectory 
            : Path.Combine(Directory.GetCurrentDirectory(), _config.LogDirectory);
        
        // Log klasörünü oluştur
        if (_config.Enabled && !Directory.Exists(_logDirectory))
        {
            Directory.CreateDirectory(_logDirectory);
        }
    }

    public async Task LogActionAsync(string action, string source, Dictionary<string, object?>? metadata = null)
    {
        if (!_config.Enabled) return;

        try
        {
            var timeString = DateTime.Now.ToString("HH:mm:ss") + $" ({source})";
            var metadataDict = metadata ?? new Dictionary<string, object?>();
            
            // Tek satır log formatı: {Saat}:{Detaylar}
            var details = new List<string>();

            // Metadata'yı ekle
            if (metadataDict.Count > 0)
            {
                // Önemli alanları önce ekle (Method, Duration, UserAgent, success hariç - bunlar zaten Aksiyon'da veya gereksiz)
                // Kullanıcı ve IP bilgilerini önce ekle (sıralı)
                if (metadataDict.ContainsKey("UserId") && metadataDict["UserId"] != null)
                {
                    var value = FormatMetadataValueForSingleLine(metadataDict["UserId"]);
                    details.Add($"Kullanıcı={value}");
                }
                
                // IP bilgisini Kullanıcı'dan hemen sonra ekle (her zaman)
                if (metadataDict.ContainsKey("IP") && metadataDict["IP"] != null)
                {
                    var value = FormatMetadataValueForSingleLine(metadataDict["IP"]);
                    details.Add($"IP={value}");
                }
                
                // Diğer önemli alanları ekle (UserId ve IP hariç - bunlar zaten yukarıda eklendi)
                var importantFields = new[] { "Aksiyon", "StatusCode", "operation", "tableName", "recordId", "labelId", "labelName", "error" };
                foreach (var field in importantFields)
                {
                    if (metadataDict.ContainsKey(field) && metadataDict[field] != null)
                    {
                        // Aksiyon için özel formatlama (boşlukları koru, emoji'leri temizle, çift tırnak içine al)
                        var value = field == "Aksiyon" 
                            ? $"\"{RemoveEmojis(metadataDict[field]?.ToString() ?? "null")}\""
                            : FormatMetadataValueForSingleLine(metadataDict[field]);
                        var displayName = GetFieldDisplayName(field);
                        details.Add($"{displayName}={value}");
                    }
                }
                
                // Diğer alanları ekle (Method, Duration, UserAgent, type, url, UserId, IP hariç - UserId ve IP zaten yukarıda eklendi)
                var excludedFields = new[] { "Method", "Path", "Duration", "UserAgent", "type", "Url", "success", "İşlem Durumu", "UserId", "IP", "Endpoint", "Aksiyon" };
                foreach (var item in metadataDict)
                {
                    if (!importantFields.Contains(item.Key) && 
                        !excludedFields.Contains(item.Key) && 
                        item.Value != null)
                    {
                        var value = FormatMetadataValueForSingleLine(item.Value);
                        details.Add($"{item.Key}={value}");
                    }
                }
            }

            var time = timeString.PadRight(17);
            var logLine = $"{time} : {string.Join(" | ", details)}";
            await WriteLogAsync(logLine);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Action log yazılamadı: {Action}", action);
        }
    }

    private string FormatMetadataValueForSingleLine(object? value)
    {
        if (value == null) return "null";
        
        try
        {
            if (value is Dictionary<string, object?> dict)
            {
                var items = dict.Select(kv => $"{kv.Key}={FormatMetadataValueForSingleLine(kv.Value)}").Take(3);
                var result = string.Join(",", items);
                if (dict.Count > 3) result += $"...(+{dict.Count - 3})";
                return $"{{{result}}}";
            }
            
            if (value is string str)
            {
                // Boşlukları ve özel karakterleri temizle, uzun string'leri kısalt
                str = str.Replace(" ", "_").Replace("\n", "").Replace("\r", "");
                if (str.Length > 50)
                {
                    return $"{str.Substring(0, 50)}...";
                }
                return str;
            }
            
            return value.ToString() ?? "null";
        }
        catch
        {
            return value.ToString() ?? "null";
        }
    }

    private string FormatMetadataValue(object? value)
    {
        if (value == null) return "null";
        
        try
        {
            if (value is Dictionary<string, object?> dict)
            {
                var items = dict.Select(kv => $"{kv.Key}={FormatMetadataValue(kv.Value)}").Take(5);
                var result = string.Join(", ", items);
                if (dict.Count > 5) result += $" ... (+{dict.Count - 5} daha)";
                return $"{{ {result} }}";
            }
            
            if (value is string str)
            {
                if (str.Length > 100)
                {
                    return $"{str.Substring(0, 100)}... (uzunluk: {str.Length})";
                }
                return str;
            }
            
            // JSON serialization için complex objeleri string'e çevir
            if (value.GetType().IsClass && value.GetType() != typeof(string))
            {
                try
                {
                    return JsonSerializer.Serialize(value);
                }
                catch
                {
                    return value.ToString() ?? "null";
                }
            }
            
            return value.ToString() ?? "null";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Metadata value formatlanamadı");
            return value.ToString() ?? "null";
        }
    }

    private string GetFieldEmoji(string field)
    {
        return field.ToLower() switch
        {
            "userid" => "👤",
            "method" => "🔧",
            "path" => "🛤️",
            "statuscode" => "📊",
            "duration" => "⏱️",
            "operation" => "⚙️",
            "tablename" => "📊",
            "recordid" => "🆔",
            "labelid" => "🏷️",
            "labelname" => "📝",
            "success" => "✅",
            "error" => "❌",
            "ip" => "🌐",
            "useragent" => "🌍",
            _ => "•"
        };
    }

    private string GetFieldDisplayName(string field)
    {
        return field switch
        {
            "UserId" => "Kullanıcı",
            "Method" => "HTTP Metodu",
            "Path" => "Endpoint",
            "Endpoint" => "Endpoint",
            "Aksiyon" => "Aksiyon",
            "StatusCode" => "Durum Kodu",
            "Duration" => "Süre",
            "operation" => "İşlem Tipi",
            "tableName" => "Tablo Adı",
            "recordId" => "Kayıt ID",
            "labelId" => "Label ID",
            "labelName" => "Label Adı",
            "success" => "İşlem Durumu",
            "error" => "Hata",
            "IP" => "IP Adresi",
            "UserAgent" => "Tarayıcı",
            _ => field
        };
    }

    private string RemoveEmojis(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        
        // Emoji karakterlerini temizle (Unicode emoji range'leri)
        var emojiRanges = new[]
        {
            new { Start = 0x1F300, End = 0x1F9FF }, // Miscellaneous Symbols and Pictographs
            new { Start = 0x2600, End = 0x26FF },   // Miscellaneous Symbols
            new { Start = 0x2700, End = 0x27BF },   // Dingbats
            new { Start = 0xFE00, End = 0xFE0F },   // Variation Selectors
            new { Start = 0x1F900, End = 0x1F9FF }, // Supplemental Symbols and Pictographs
            new { Start = 0x1F1E0, End = 0x1F1FF }, // Regional Indicator Symbols
        };
        
        var result = new System.Text.StringBuilder();
        foreach (var c in text)
        {
            var codePoint = (int)c;
            var isEmoji = false;
            
            foreach (var range in emojiRanges)
            {
                if (codePoint >= range.Start && codePoint <= range.End)
                {
                    isEmoji = true;
                    break;
                }
            }
            
            // Yaygın emoji karakterlerini de kontrol et
            if (!isEmoji && (codePoint == 0x2714 || codePoint == 0x2716 || codePoint == 0x274C || codePoint == 0x2705))
            {
                isEmoji = true;
            }
            
            if (!isEmoji)
            {
                result.Append(c);
            }
        }
        
        return result.ToString().Trim();
    }

    public async Task LogBackendActionAsync(string method, string path, int statusCode, string? userId = null, Dictionary<string, object?>? metadata = null)
    {
        if (!_config.Enabled || !_config.LogBackendActions) return;

        var actionMetadata = new Dictionary<string, object?>
        {
            ["Method"] = method,
            ["Path"] = path,
            ["StatusCode"] = statusCode.ToString(),
            ["UserId"] = userId ?? "Anonim"
        };

        if (metadata != null)
        {
            foreach (var item in metadata)
            {
                actionMetadata[item.Key] = item.Value;
            }
        }

        // Metadata'da "Aksiyon" varsa onu kullan, yoksa eski formatı kullan
        var actionDescription = actionMetadata.ContainsKey("Aksiyon") && actionMetadata["Aksiyon"] != null
            ? actionMetadata["Aksiyon"].ToString() ?? $"{method} {path}"
            : $"{method} {path}";
        
        await LogActionAsync(actionDescription, "Backend", actionMetadata);
    }

    public async Task LogFrontendActionAsync(string action, string? userId = null, Dictionary<string, object?>? metadata = null)
    {
        if (!_config.Enabled || !_config.LogFrontendActions) return;

        var actionMetadata = new Dictionary<string, object?>
        {
            ["UserId"] = userId ?? "Anonim"
        };

        if (metadata != null)
        {
            foreach (var item in metadata)
            {
                actionMetadata[item.Key] = item.Value;
            }
        }

        await LogActionAsync(action, "Frontend", actionMetadata);
    }

    private async Task WriteLogAsync(string logLine)
    {
        await _fileLock.WaitAsync();
        try
        {
            var fileName = _config.LogFileNameFormat.Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"));
            var filePath = Path.Combine(_logDirectory, fileName);

            await File.AppendAllTextAsync(filePath, logLine + Environment.NewLine);
        }
        finally
        {
            _fileLock.Release();
        }
    }
}

