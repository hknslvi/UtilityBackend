using DatabaseCrudApi.Models;
using System.Collections.Generic;
using System.Data;

namespace DatabaseCrudApi.Services;

public interface IDatabaseService
{
    Task<bool> TestConnectionAsync();
    Task<List<TableInfo>> GetTablesAsync(string? exclude = null);
    Task<SchemaResponse> GetTableSchemaAsync(string tableName);
    Task<RecordsResponse> GetRecordsAsync(string tableName, int page = 1, int limit = 10, string? createBy = null);
    Task<List<Dictionary<string, object?>>> GetFilteredRecordsAsync(string tableName, Dictionary<string, string> filters);
    Task<int> CreateRecordAsync(string tableName, Dictionary<string, object?> data);
    Task<bool> UpdateRecordAsync(string tableName, int id, Dictionary<string, object?> data);
    Task<bool> DeleteRecordAsync(string tableName, int id);
    Task<bool> CheckRecordExistsAsync(string tableName, string? transactionId, string? channelId, int? excludeId = null);
    Task<bool> CheckLabelObjectsAsync(int labelId);
    Task<List<Dictionary<string, object?>>> GetLabelObjectsAsync(int labelId, int enumValue);
}

