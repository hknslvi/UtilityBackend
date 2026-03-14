using DatabaseCrudApi.Models;
using DatabaseCrudApi.Services;
using DatabaseCrudApi.Utilities;
using Microsoft.AspNetCore.Mvc;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("api")]
public class TablesController : ControllerBase
{
    private readonly IDatabaseService _databaseService;

    public TablesController(IDatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    [HttpGet("tables")]
    public async Task<IActionResult> GetTables([FromQuery] string? exclude)
    {
        try
        {
            var tables = await _databaseService.GetTablesAsync(exclude);
            return Ok(new { success = true, tables, count = tables.Count });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse<object>.ErrorResponse(
                ex.Message,
                "Tablolar alınamadı!"
            ));
        }
    }

    [HttpGet("schema/{tableName}")]
    public async Task<IActionResult> GetSchema(string tableName)
    {
        if (!ValidationHelper.ValidateTableName(tableName))
        {
            return BadRequest(ApiResponse<object>.ErrorResponse(
                "Geçersiz tablo adı!",
                null
            ));
        }

        try
        {
            var schema = await _databaseService.GetTableSchemaAsync(tableName);
            return Ok(new { success = true, tableName = schema.TableName, columns = schema.Columns });
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse<object>.ErrorResponse(
                ex.Message,
                "Tablo şeması alınamadı!"
            ));
        }
    }
}

