using DatabaseCrudApi.Models;
using DatabaseCrudApi.Services;
using DatabaseCrudApi.Utilities;
using Microsoft.AspNetCore.Mvc;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("api")]
public class LabelObjectsController : ControllerBase
{
    private readonly IDatabaseService _databaseService;
    private readonly ILogger<LabelObjectsController> _logger;

    public LabelObjectsController(IDatabaseService databaseService, ILogger<LabelObjectsController> logger)
    {
        _databaseService = databaseService;
        _logger = logger;
    }

    [HttpGet("labelobjects/check/{labelId}")]
    public async Task<IActionResult> CheckLabelObjects(string labelId)
    {
        if (!ValidationHelper.ValidateLabelId(labelId))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz Label ID!", null));
        }

        try
        {
            var hasActiveRecords = await _databaseService.CheckLabelObjectsAsync(int.Parse(labelId));
            return Ok(new { success = true, hasActiveRecords });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "VpLabelObject kontrolü yapılamadı: {LabelId}", labelId);
            return Ok(new { success = true, hasActiveRecords = false, error = ex.Message });
        }
    }

    [HttpGet("labelobjects/{labelId}/{tableName}")]
    public async Task<IActionResult> GetLabelObjects(string labelId, string tableName)
    {
        if (labelId == "check")
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                "Endpoint bulunamadı. Doğru endpoint: /api/labelobjects/check/{labelId}",
                null
            ));
        }

        if (!int.TryParse(tableName, out var enumValue) || !ValidationHelper.ValidateEnumValue(enumValue))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz enum değeri! (0-7 arası olmalı)", null));
        }

        if (!ValidationHelper.ValidateLabelId(labelId))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse("Geçersiz Label ID!", null));
        }

        try
        {
            var records = await _databaseService.GetLabelObjectsAsync(int.Parse(labelId), enumValue);
            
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

            return Ok(new
            {
                success = true,
                records,
                totalRecords = records.Count,
                tableName = enumToTableName.GetValueOrDefault(enumValue),
                enumValue,
                labelId = int.Parse(labelId)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "VpLabelObject kayıtları alınamadı: {LabelId}, {EnumValue}", labelId, enumValue);
            return StatusCode(500, ApiResponse<object>.ErrorResponse(ex.Message, "VpLabelObject kayıtları alınamadı!"));
        }
    }
}

