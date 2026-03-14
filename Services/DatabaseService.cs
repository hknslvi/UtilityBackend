using Dapper;
using DatabaseCrudApi.Configuration;
using DatabaseCrudApi.Models;
using DatabaseCrudApi.Utilities;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

namespace DatabaseCrudApi.Services;

public class DatabaseService : IDatabaseService
{
    private readonly string _connectionString;
    private readonly DatabaseConfig _config;
    private readonly ILogger<DatabaseService> _logger;

    public DatabaseService(IConfiguration configuration, ILogger<DatabaseService> logger)
    {
        _config = configuration.GetSection("Database").Get<DatabaseConfig>() ?? new DatabaseConfig();
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        
        if (string.IsNullOrEmpty(connectionString))
        {
            connectionString = $"Server={_config.Server},{_config.Port};Database={_config.Database};User Id=sa;Password=Guv3nli_Sifre#2025;TrustServerCertificate=True;Encrypt=False;Connection Timeout={_config.ConnectionTimeout};";
        }
        
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            var result = await connection.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT DB_NAME() as CurrentDatabase, @@SERVERNAME as ServerName, GETDATE() as CurrentTime");
            return result != null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Veritabanı bağlantı testi başarısız");
            return false;
        }
    }

    public async Task<List<TableInfo>> GetTablesAsync(string? exclude = null)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var query = @"
            SELECT 
                TABLE_NAME as Name,
                (SELECT COUNT(*) 
                 FROM INFORMATION_SCHEMA.COLUMNS 
                 WHERE TABLE_NAME = T.TABLE_NAME
                   AND TABLE_CATALOG = DB_NAME()) as ColumnCount
            FROM INFORMATION_SCHEMA.TABLES T
            WHERE TABLE_TYPE = 'BASE TABLE'
              AND TABLE_CATALOG = DB_NAME()";

        if (!string.IsNullOrEmpty(exclude))
        {
            var excludeList = exclude.Split(',').Select(t => t.Trim()).ToList();
            var excludeConditions = string.Join(" AND ", excludeList.Select((_, i) => $"TABLE_NAME <> @exclude{i}"));
            query += $" AND {excludeConditions}";
        }

        query += " ORDER BY TABLE_NAME";

        var parameters = new DynamicParameters();
        if (!string.IsNullOrEmpty(exclude))
        {
            var excludeList = exclude.Split(',').Select(t => t.Trim()).ToList();
            for (int i = 0; i < excludeList.Count; i++)
            {
                parameters.Add($"exclude{i}", excludeList[i]);
            }
        }

        var result = await connection.QueryAsync<dynamic>(query, parameters);
        
        return result.Select(r => new TableInfo
        {
            Name = r.Name,
            Description = $"{r.Name} tablosu ({r.ColumnCount} kolon)"
        }).ToList();
    }

    public async Task<SchemaResponse> GetTableSchemaAsync(string tableName)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Kolon bilgilerini al
        var columnsQuery = @"
            SELECT 
                c.COLUMN_NAME as Name,
                c.DATA_TYPE as Type,
                c.IS_NULLABLE as Nullable,
                c.COLUMN_DEFAULT as DefaultValue,
                c.CHARACTER_MAXIMUM_LENGTH as MaxLength,
                c.ORDINAL_POSITION as Position
            FROM INFORMATION_SCHEMA.COLUMNS c
            WHERE c.TABLE_NAME = @tableName
              AND c.TABLE_CATALOG = DB_NAME()
            ORDER BY c.ORDINAL_POSITION";

        var columns = await connection.QueryAsync<dynamic>(columnsQuery, new { tableName });

        // IDENTITY kolonlarını al
        var identityQuery = @"
            SELECT ic.name as Name
            FROM sys.identity_columns ic
            INNER JOIN sys.tables t ON ic.object_id = t.object_id
            WHERE t.name = @tableName";

        var identityColumns = await connection.QueryAsync<dynamic>(identityQuery, new { tableName });
        var identitySet = new HashSet<string>(identityColumns.Select(c => ((string)c.Name).ToLower()));

        // PRIMARY KEY kolonlarını al
        var primaryKeyQuery = @"
            SELECT COLUMN_NAME as Name
            FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
            WHERE TABLE_NAME = @tableName
              AND TABLE_CATALOG = DB_NAME()
              AND CONSTRAINT_NAME IN (
                SELECT CONSTRAINT_NAME
                FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS
                WHERE TABLE_NAME = @tableName
                  AND TABLE_CATALOG = DB_NAME()
                  AND CONSTRAINT_TYPE = 'PRIMARY KEY'
              )";

        var primaryKeys = await connection.QueryAsync<dynamic>(primaryKeyQuery, new { tableName });
        var primaryKeySet = new HashSet<string>(primaryKeys.Select(c => ((string)c.Name).ToLower()));

        var columnInfos = columns.Select(col => new ColumnInfo
        {
            Name = col.Name,
            Type = col.Type,
            Required = col.Nullable == "NO",
            DefaultValue = col.DefaultValue,
            MaxLength = col.MaxLength,
            IsIdentity = identitySet.Contains(((string)col.Name).ToLower()),
            IsPrimaryKey = primaryKeySet.Contains(((string)col.Name).ToLower())
        }).ToList();

        return new SchemaResponse
        {
            TableName = tableName,
            Columns = columnInfos
        };
    }

    public async Task<RecordsResponse> GetRecordsAsync(string tableName, int page = 1, int limit = 10, string? createBy = null)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var offset = (page - 1) * limit;
        var whereClause = "";
        var parameters = new DynamicParameters();

        // VpLabel tablosu için CreateBy filtresi
        if (tableName == "VpLabel" && !string.IsNullOrEmpty(createBy))
        {
            var createByCheck = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT COLUMN_NAME 
                  FROM INFORMATION_SCHEMA.COLUMNS 
                  WHERE TABLE_NAME = 'VpLabel' 
                    AND (COLUMN_NAME = 'CreateBy' OR COLUMN_NAME = 'createBy' OR COLUMN_NAME = 'create_by' OR COLUMN_NAME = 'CreatedBy' OR COLUMN_NAME = 'created_by')");

            if (createByCheck != null)
            {
                var createByColumn = (string)createByCheck.COLUMN_NAME;
                whereClause = $"WHERE [{createByColumn}] = @createBy";
                parameters.Add("createBy", createBy);
            }
        }

        // Toplam kayıt sayısı
        var countQuery = $"SELECT COUNT(*) as Total FROM [{tableName}] {whereClause}";
        var total = await connection.QueryFirstOrDefaultAsync<int>(countQuery, parameters);

        // Sayfalı kayıtlar
        var query = $@"
            SELECT * FROM [{tableName}]
            {whereClause}
            ORDER BY ID DESC
            OFFSET {offset} ROWS
            FETCH NEXT {limit} ROWS ONLY";

        var records = await connection.QueryAsync(query, parameters);
        
        var recordsList = records.Select(r => 
        {
            var dict = new Dictionary<string, object?>();
            foreach (var prop in ((IDictionary<string, object>)r).Keys)
            {
                dict[prop] = ((IDictionary<string, object>)r)[prop];
            }
            return dict;
        }).ToList();

        return new RecordsResponse
        {
            Records = recordsList,
            TotalRecords = total,
            CurrentPage = page,
            TotalPages = (int)Math.Ceiling(total / (double)limit),
            TableName = tableName
        };
    }

    public async Task<List<Dictionary<string, object?>>> GetFilteredRecordsAsync(string tableName, Dictionary<string, string> filters)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var whereConditions = new List<string>();
        var parameters = new DynamicParameters();

        foreach (var filter in filters)
        {
            if (string.IsNullOrWhiteSpace(filter.Value) || filter.Value == "null" || filter.Value == "undefined")
                continue;

            if (!ValidationHelper.ValidateColumnName(filter.Key))
                continue;

            if (double.TryParse(filter.Value, out var numericValue))
            {
                whereConditions.Add($"[{filter.Key}] = @{filter.Key}");
                parameters.Add(filter.Key, (int)numericValue);
            }
            else
            {
                whereConditions.Add($"[{filter.Key}] LIKE @{filter.Key}");
                parameters.Add(filter.Key, $"%{filter.Value}%");
            }
        }

        var query = $"SELECT * FROM [{tableName}]";
        if (whereConditions.Count > 0)
        {
            query += $" WHERE {string.Join(" AND ", whereConditions)}";
        }
        query += " ORDER BY ID DESC";

        var records = await connection.QueryAsync(query, parameters);
        
        return records.Select(r =>
        {
            var dict = new Dictionary<string, object?>();
            foreach (var prop in ((IDictionary<string, object>)r).Keys)
            {
                dict[prop] = ((IDictionary<string, object>)r)[prop];
            }
            return dict;
        }).ToList();
    }

    public async Task<int> CreateRecordAsync(string tableName, Dictionary<string, object?> data)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Tablo şemasını al
        var schema = await GetTableSchemaAsync(tableName);
        var schemaDict = schema.Columns.ToDictionary(c => c.Name.ToLower(), c => c);

        // Geçerli kolonları filtrele
        var validColumns = data.Keys.Where(k => ValidationHelper.ValidateColumnName(k)).ToList();

        // Frontend'den gelmeyen zorunlu alanları ekle (default değerlerle)
        foreach (var col in schema.Columns)
        {
            var colNameLower = col.Name.ToLower();
            // IDENTITY kolonlarını atla
            if (colNameLower == "id" || col.IsIdentity)
                continue;
            
            // Zorunlu alan ve frontend'den gelmemişse ekle
            if (col.Required && !validColumns.Contains(col.Name))
            {
                // Default değer varsa onu kullan, yoksa tipine göre default değer
                if (!string.IsNullOrEmpty(col.DefaultValue))
                {
                    // SQL Server default değer formatını parse et (örn: "((0))" -> 0)
                    var defaultValue = ParseDefaultValue(col.DefaultValue, col.Type);
                    data[col.Name] = defaultValue;
                    validColumns.Add(col.Name);
                }
                else
                {
                    // Tipine göre default değer
                    var dbType = SqlTypeHelper.GetDbType(col.Type, null);
                    var defaultValue = SqlTypeHelper.GetDefaultValue(dbType);
                    data[col.Name] = defaultValue;
                    validColumns.Add(col.Name);
                }
            }
        }

        var columnNames = new List<string>();
        var paramNames = new List<string>();
        var parameters = new DynamicParameters();

        for (int i = 0; i < validColumns.Count; i++)
        {
            var col = validColumns[i];
            var paramName = $"param{i}";
            var colInfo = schemaDict.GetValueOrDefault(col.ToLower());
            var value = data[col];

            columnNames.Add($"[{col}]");

            if (value == null || (value is string str && string.IsNullOrWhiteSpace(str)))
            {
                if (colInfo != null && !colInfo.Required)
                {
                    parameters.Add(paramName, null);
                }
                else
                {
                    // Zorunlu alan için varsayılan değer
                    var dbType = SqlTypeHelper.GetDbType(colInfo?.Type ?? "varchar", value);
                    var defaultValue = SqlTypeHelper.GetDefaultValue(dbType);
                    parameters.Add(paramName, defaultValue);
                }
            }
            else
            {
                // JsonElement tipindeki değerleri uygun C# tiplerine çevir
                var convertedValue = ConvertJsonElement(value, colInfo?.Type);
                var dbType = SqlTypeHelper.GetDbType(colInfo?.Type ?? "varchar", convertedValue);
                parameters.Add(paramName, convertedValue, dbType);
            }

            paramNames.Add($"@{paramName}");
        }

        var query = $@"
            INSERT INTO [{tableName}] ({string.Join(", ", columnNames)}) 
            VALUES ({string.Join(", ", paramNames)}); 
            SELECT CAST(SCOPE_IDENTITY() AS INT)";

        var id = await connection.QueryFirstOrDefaultAsync<int>(query, parameters);
        return id;
    }

    private static object? ParseDefaultValue(string defaultValue, string columnType)
    {
        if (string.IsNullOrEmpty(defaultValue))
            return null;

        // SQL Server default değer formatlarını parse et
        // Örnekler: "((0))", "((1))", "('text')", "(getdate())", "((0.0))"
        var cleaned = defaultValue.Trim();
        
        // Parantezleri temizle
        while (cleaned.StartsWith("(") && cleaned.EndsWith(")"))
        {
            cleaned = cleaned.Substring(1, cleaned.Length - 2).Trim();
        }

        // Bit (boolean) için
        if (columnType.ToLower().Contains("bit"))
        {
            if (int.TryParse(cleaned, out var intVal))
                return intVal != 0;
            if (bool.TryParse(cleaned, out var boolVal))
                return boolVal;
            return false;
        }

        // Int için
        if (columnType.ToLower().Contains("int") || columnType.ToLower() == "bigint")
        {
            if (int.TryParse(cleaned, out var intVal))
                return intVal;
            return 0;
        }

        // Decimal için
        if (columnType.ToLower().Contains("decimal") || columnType.ToLower().Contains("numeric") || columnType.ToLower().Contains("float"))
        {
            if (decimal.TryParse(cleaned, out var decVal))
                return decVal;
            return 0m;
        }

        // String için (tırnak işaretlerini kaldır)
        if (cleaned.StartsWith("'") && cleaned.EndsWith("'"))
        {
            return cleaned.Substring(1, cleaned.Length - 2);
        }

        // DateTime fonksiyonları için
        if (cleaned.ToLower().Contains("getdate") || cleaned.ToLower().Contains("getutcdate"))
        {
            return DateTime.Now;
        }

        return cleaned;
    }

    public async Task<bool> UpdateRecordAsync(string tableName, int id, Dictionary<string, object?> data)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var schema = await GetTableSchemaAsync(tableName);
        var schemaDict = schema.Columns.ToDictionary(c => c.Name.ToLower(), c => c);

        var validColumns = data.Keys.Where(k => ValidationHelper.ValidateColumnName(k)).ToList();
        var setClauses = new List<string>();
        var parameters = new DynamicParameters();
        parameters.Add("id", id);

        for (int i = 0; i < validColumns.Count; i++)
        {
            var col = validColumns[i];
            var paramName = $"param{i}";
            var colInfo = schemaDict.GetValueOrDefault(col.ToLower());
            var value = data[col];

            if (value == null || (value is string str && string.IsNullOrWhiteSpace(str)))
            {
                if (colInfo != null && !colInfo.Required)
                {
                    parameters.Add(paramName, null);
                }
                else
                {
                    var dbType = SqlTypeHelper.GetDbType(colInfo?.Type ?? "varchar", value);
                    var defaultValue = SqlTypeHelper.GetDefaultValue(dbType);
                    parameters.Add(paramName, defaultValue, dbType);
                }
            }
            else
            {
                // JsonElement tipindeki değerleri uygun C# tiplerine çevir
                var convertedValue = ConvertJsonElement(value, colInfo?.Type);
                var dbType = SqlTypeHelper.GetDbType(colInfo?.Type ?? "varchar", convertedValue);
                parameters.Add(paramName, convertedValue, dbType);
            }

            setClauses.Add($"[{col}] = @{paramName}");
        }

        var query = $"UPDATE [{tableName}] SET {string.Join(", ", setClauses)} WHERE id = @id";
        var rowsAffected = await connection.ExecuteAsync(query, parameters);
        return rowsAffected > 0;
    }

    public async Task<bool> DeleteRecordAsync(string tableName, int id)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var query = $"DELETE FROM [{tableName}] WHERE id = @id";
        var rowsAffected = await connection.ExecuteAsync(query, new { id });
        return rowsAffected > 0;
    }

    public async Task<bool> CheckRecordExistsAsync(string tableName, string? transactionId, string? channelId, int? excludeId = null)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Bu metod VpTransactionAttributes, VpTransactionConfig, VpTransactionLoggingConfig ve VpDefaultLogConfig için
        var validTables = new[] { "VpTransactionAttributes", "VpTransactionConfig", "VpTransactionLoggingConfig", "VpDefaultLogConfig" };
        if (!validTables.Contains(tableName))
            return false;

        var schemaResult = await connection.QueryAsync<dynamic>(
            $@"SELECT COLUMN_NAME, DATA_TYPE
               FROM INFORMATION_SCHEMA.COLUMNS
               WHERE TABLE_NAME = '{tableName}'
                 AND (COLUMN_NAME LIKE '%TransactionID%' {(tableName != "VpTransactionLoggingConfig" ? "OR COLUMN_NAME LIKE '%ChannelID%'" : "")})");

        var transactionIdCol = schemaResult.FirstOrDefault(c => 
            ((string)c.COLUMN_NAME).ToLower().Contains("transactionid"))?.COLUMN_NAME?.ToString();
        
        var channelIdCol = tableName != "VpTransactionLoggingConfig" 
            ? schemaResult.FirstOrDefault(c => ((string)c.COLUMN_NAME).ToLower().Contains("channelid"))?.COLUMN_NAME?.ToString()
            : null;

        if (string.IsNullOrEmpty(transactionIdCol))
            return false;

        if (tableName != "VpTransactionLoggingConfig" && string.IsNullOrEmpty(channelIdCol))
            return false;

        var query = $"SELECT COUNT(*) as Count FROM [{tableName}] WHERE [{transactionIdCol}] = @transactionId";
        var parameters = new DynamicParameters();
        parameters.Add("transactionId", int.Parse(transactionId!));

        if (tableName != "VpTransactionLoggingConfig" && !string.IsNullOrEmpty(channelId))
        {
            query += $" AND [{channelIdCol}] = @channelId";
            parameters.Add("channelId", int.Parse(channelId));
        }

        if (excludeId.HasValue)
        {
            query += " AND (ID != @excludeId AND Id != @excludeId AND id != @excludeId)";
            parameters.Add("excludeId", excludeId.Value);
        }

        var result = await connection.QueryFirstOrDefaultAsync<dynamic>(query, parameters);
        if (result == null) return false;
        var count = result.Count;
        return count != null && (int)count > 0;
    }

    public async Task<bool> CheckLabelObjectsAsync(int labelId)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var schemaCheck = await connection.QueryAsync<dynamic>(
            "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'VpLabelObject'");

        if (!schemaCheck.Any())
            return false;

        var columns = schemaCheck.Select(r => (string)r.COLUMN_NAME).ToList();
        var labelIdCol = columns.FirstOrDefault(c => c.ToLower() == "labelid" || c.ToLower() == "label_id");
        var isDeletedCol = columns.FirstOrDefault(c => 
            c.ToLower() == "isdeleted" || c.ToLower() == "is_deleted" || c.ToLower() == "deleted");

        if (string.IsNullOrEmpty(labelIdCol))
            return false;

        var query = $"SELECT COUNT(*) as Count FROM [VpLabelObject] WHERE [{labelIdCol}] = @labelId";
        if (!string.IsNullOrEmpty(isDeletedCol))
        {
            query += $" AND ([{isDeletedCol}] = 0 OR [{isDeletedCol}] IS NULL)";
        }

        var result = await connection.QueryFirstOrDefaultAsync<dynamic>(query, new { labelId });
        if (result == null) return false;
        var count = result.Count;
        return count != null && (int)count > 0;
    }

    public async Task<List<Dictionary<string, object?>>> GetLabelObjectsAsync(int labelId, int enumValue)
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        var enumToTableName = new Dictionary<int, string>
        {
            { 0, "VpStringResource" },
            { 1, "VpTransaction" },
            { 2, "VpTransactionAttributes" },
            { 3, "VpTransactionConfig" },
            { 4, "VpTransactionLoggingConfig" },
            { 5, "VpDefaultLogConfig" },
            { 6, "VpFraudMapConfig" },
            { 7, "VpCMSContentParameters" }
        };

        if (!enumToTableName.TryGetValue(enumValue, out var actualTableName))
            return new List<Dictionary<string, object?>>();

        var schemaCheck = await connection.QueryAsync<dynamic>(
            "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'VpLabelObject'");

        if (!schemaCheck.Any())
            return new List<Dictionary<string, object?>>();

        var columns = schemaCheck.Select(r => (string)r.COLUMN_NAME).ToList();
        _logger.LogInformation("GetLabelObjectsAsync: Available columns: {Columns}", string.Join(", ", columns));
        
        var labelIdCol = columns.FirstOrDefault(c => 
            c.Equals("LabelID", StringComparison.OrdinalIgnoreCase) || 
            c.Equals("Label_Id", StringComparison.OrdinalIgnoreCase) ||
            c.Equals("LabelId", StringComparison.OrdinalIgnoreCase));
        var objectTypeCol = columns.FirstOrDefault(c => 
            c.Equals("ObjectType", StringComparison.OrdinalIgnoreCase) || 
            c.Equals("Object_Type", StringComparison.OrdinalIgnoreCase));
        var recordIdCol = columns.FirstOrDefault(c => 
            c.Equals("ObjectID", StringComparison.OrdinalIgnoreCase) ||
            c.Equals("Object_Id", StringComparison.OrdinalIgnoreCase) ||
            c.Equals("RecordID", StringComparison.OrdinalIgnoreCase) || 
            c.Equals("Record_Id", StringComparison.OrdinalIgnoreCase) ||
            c.Equals("RecordId", StringComparison.OrdinalIgnoreCase));

        _logger.LogInformation("GetLabelObjectsAsync columns: LabelID={LabelIdCol}, ObjectType={ObjectTypeCol}, RecordID={RecordIdCol}", 
            labelIdCol, objectTypeCol, recordIdCol);

        if (string.IsNullOrEmpty(labelIdCol) || string.IsNullOrEmpty(objectTypeCol) || string.IsNullOrEmpty(recordIdCol))
        {
            _logger.LogWarning("GetLabelObjectsAsync: Missing required columns");
            return new List<Dictionary<string, object?>>();
        }

        var query = $@"
            SELECT * 
            FROM [VpLabelObject]
            WHERE [{labelIdCol}] = @labelId 
              AND [{objectTypeCol}] = @enumValue";

        _logger.LogInformation("GetLabelObjectsAsync query: LabelID={LabelId}, ObjectType={EnumValue}, Query={Query}", labelId, enumValue, query);
        
        var labelObjects = await connection.QueryAsync(query, new { labelId, enumValue });
        
        _logger.LogInformation("GetLabelObjectsAsync found {Count} label objects", labelObjects.Count());

        var records = new List<Dictionary<string, object?>>();
        foreach (var labelObj in labelObjects)
        {
            var labelObjDict = (IDictionary<string, object>)labelObj;
            var recordId = labelObjDict.ContainsKey(recordIdCol) ? labelObjDict[recordIdCol] : null;
            
            _logger.LogInformation("GetLabelObjectsAsync processing: RecordID={RecordId}, Table={TableName}", recordId, actualTableName);
            
            if (recordId == null)
            {
                _logger.LogWarning("GetLabelObjectsAsync: RecordID is null for label object");
                continue;
            }
            
            try
            {
                var recordQuery = $"SELECT * FROM [{actualTableName}] WHERE ID = @recordId OR Id = @recordId OR id = @recordId";
                var record = await connection.QueryFirstOrDefaultAsync(recordQuery, new { recordId });
                
                if (record != null)
                {
                    var dict = new Dictionary<string, object?>();
                    foreach (var prop in ((IDictionary<string, object>)record).Keys)
                    {
                        dict[prop] = ((IDictionary<string, object>)record)[prop];
                    }
                    var labelObjId = labelObjDict.ContainsKey("ID") ? labelObjDict["ID"] : 
                                    labelObjDict.ContainsKey("Id") ? labelObjDict["Id"] : 
                                    labelObjDict.ContainsKey("id") ? labelObjDict["id"] : null;
                    dict["labelObjectId"] = labelObjId;
                    records.Add(dict);
                    _logger.LogInformation("GetLabelObjectsAsync: Successfully added record ID={RecordId}", recordId);
                }
                else
                {
                    _logger.LogWarning("GetLabelObjectsAsync: Record not found in table {TableName} with ID={RecordId}", actualTableName, recordId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kayıt alınamadı: {RecordId}, Tablo: {TableName}", recordId, actualTableName);
            }
        }
        
        _logger.LogInformation("GetLabelObjectsAsync: Returning {Count} records", records.Count);

        return records;
    }

    private static object? ConvertJsonElement(object? value, string? columnType)
    {
        if (value == null)
            return null;

        // JsonElement ise uygun tipe çevir
        if (value is JsonElement jsonElement)
        {
            switch (jsonElement.ValueKind)
            {
                case JsonValueKind.String:
                    var strValue = jsonElement.GetString();
                    // Eğer column type numeric ise parse et
                    if (!string.IsNullOrEmpty(columnType) && 
                        (columnType.ToLower().Contains("int") || 
                         columnType.ToLower().Contains("bigint") || 
                         columnType.ToLower().Contains("decimal") || 
                         columnType.ToLower().Contains("numeric") ||
                         columnType.ToLower().Contains("float")))
                    {
                        if (int.TryParse(strValue, out var intVal))
                            return intVal;
                        if (long.TryParse(strValue, out var longVal))
                            return longVal;
                        if (decimal.TryParse(strValue, out var decVal))
                            return decVal;
                    }
                    // Bit tipi için
                    if (!string.IsNullOrEmpty(columnType) && columnType.ToLower().Contains("bit"))
                    {
                        if (bool.TryParse(strValue, out var boolVal))
                            return boolVal ? 1 : 0;
                        if (int.TryParse(strValue, out var bitIntVal))
                            return bitIntVal;
                    }
                    return strValue;

                case JsonValueKind.Number:
                    if (jsonElement.TryGetInt32(out var intNum))
                        return intNum;
                    if (jsonElement.TryGetInt64(out var longNum))
                        return longNum;
                    if (jsonElement.TryGetDecimal(out var decNum))
                        return decNum;
                    return jsonElement.GetDouble();

                case JsonValueKind.True:
                    return 1;

                case JsonValueKind.False:
                    return 0;

                case JsonValueKind.Null:
                    return null;

                default:
                    return jsonElement.ToString();
            }
        }

        // JsonElement değilse olduğu gibi döndür
        return value;
    }
}

