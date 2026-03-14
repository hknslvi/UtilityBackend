using DatabaseCrudApi.Models;
using DatabaseCrudApi.Services;
using DatabaseCrudApi.Utilities;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("api")]
public class RecordsController : ControllerBase
{
    private readonly IDatabaseService _databaseService;
    private readonly ILogger<RecordsController> _logger;

    public RecordsController(IDatabaseService databaseService, ILogger<RecordsController> logger)
    {
        _databaseService = databaseService;
        _logger = logger;
    }

    [HttpGet("records/{tableName}")]
    public async Task<IActionResult> GetRecords(string tableName, [FromQuery] int page = 1, [FromQuery] int limit = 10, [FromQuery] string? createBy = null)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        var paginationValidation = ValidationHelper.ValidatePagination(page, limit);
        if (!paginationValidation.Valid)
        {
            return BadRequest(ApiResponse<object>.ErrorResponse(paginationValidation.Message ?? "Geçersiz sayfalama parametreleri!", null));
        }

        try
        {
            var result = await _databaseService.GetRecordsAsync(tableName, page, limit, createBy);
            return Ok(ApiResponse<RecordsResponse>.SuccessResponse(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kayıtlar alınamadı: {TableName}", tableName);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Kayıtlar alınamadı!"));
        }
    }

    [HttpGet("records/{tableName}/filter")]
    public async Task<IActionResult> GetFilteredRecords(string tableName, [FromQuery] Dictionary<string, string> filters)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        try
        {
            var records = await _databaseService.GetFilteredRecordsAsync(tableName, filters);
            return Ok(new
            {
                success = true,
                records,
                totalRecords = records.Count,
                tableName,
                filters
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Filtrelenmiş kayıtlar alınamadı: {TableName}", tableName);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Filtrelenmiş kayıtlar alınamadı!"));
        }
    }

    [HttpPost("create/{tableName}")]
    public async Task<IActionResult> CreateRecord(string tableName, [FromBody] Dictionary<string, object?> data)
    {
        _logger.LogInformation("[CREATE] {TableName} için kayıt oluşturma isteği alındı", tableName);
        _logger.LogInformation("[CREATE] Gönderilen veri: {Data}", JsonSerializer.Serialize(data));

        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        if (data == null || data.Count == 0)
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Kayıt verisi boş olamaz!", null));
        }

        try
        {
            var id = await _databaseService.CreateRecordAsync(tableName, data);
            var record = new Dictionary<string, object?>(data) { ["id"] = id };
            return Ok(new
            {
                success = true,
                message = "Kayıt başarıyla oluşturuldu!",
                record
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kayıt oluşturulamadı: {TableName}", tableName);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Kayıt oluşturulamadı!"));
        }
    }

    [HttpPut("update/{tableName}/{id}")]
    public async Task<IActionResult> UpdateRecord(string tableName, int id, [FromBody] Dictionary<string, object?> data)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        if (data == null || data.Count == 0)
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Güncellenecek veri boş olamaz!", null));
        }

        try
        {
            var success = await _databaseService.UpdateRecordAsync(tableName, id, data);
            if (!success)
            {
                return NotFound(ApiResponse<object>.ErrorResponse("Kayıt bulunamadı!", null));
            }

            var record = new Dictionary<string, object?>(data) { ["id"] = id };
            return Ok(new
            {
                success = true,
                message = "Kayıt başarıyla güncellendi!",
                record
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kayıt güncellenemedi: {TableName}, {Id}", tableName, id);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Kayıt güncellenemedi!"));
        }
    }

    [HttpDelete("delete/{tableName}/{id}")]
    public async Task<IActionResult> DeleteRecord(string tableName, int id)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        try
        {
            var success = await _databaseService.DeleteRecordAsync(tableName, id);
            if (!success)
            {
                return NotFound(ApiResponse<object>.ErrorResponse("Kayıt bulunamadı!", null));
            }

            return Ok(new
            {
                success = true,
                message = "Kayıt başarıyla silindi!",
                deletedId = id
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kayıt silinemedi: {TableName}, {Id}", tableName, id);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Kayıt silinemedi!"));
        }
    }

    [HttpGet("records/{tableName}/check")]
    public async Task<IActionResult> CheckRecord(string tableName, [FromQuery] string? transactionId, [FromQuery] string? channelId, [FromQuery] int? excludeId = null)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz tablo adı!", null));
        }

        var validTables = new[] { "VpTransactionAttributes", "VpTransactionConfig", "VpTransactionLoggingConfig", "VpDefaultLogConfig" };
        if (!validTables.Contains(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse(
                "Bu kontrol sadece VpTransactionAttributes, VpTransactionConfig, VpTransactionLoggingConfig ve VpDefaultLogConfig tabloları için geçerlidir!",
                null
            ));
        }

        if (tableName == "VpTransactionLoggingConfig")
        {
            if (string.IsNullOrEmpty(transactionId))
            {
                return BadRequest(ApiResponse<object>.ErrorResponse("TransactionID parametresi gerekli!", null));
            }
        }
        else
        {
            if (string.IsNullOrEmpty(transactionId) || string.IsNullOrEmpty(channelId))
            {
                return BadRequest(ApiResponse<object>.ErrorResponse("TransactionID ve ChannelID parametreleri gerekli!", null));
            }
        }

        try
        {
            var exists = await _databaseService.CheckRecordExistsAsync(tableName, transactionId, channelId, excludeId);
            return Ok(new { success = true, exists });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kayıt kontrolü yapılamadı: {TableName}", tableName);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "Kayıt kontrolü yapılamadı!"));
        }
    }
}

