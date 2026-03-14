using DatabaseCrudApi.Configuration;
using DatabaseCrudApi.Models;
using DatabaseCrudApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("/")]
public class HealthController : ControllerBase
{
    private readonly IDatabaseService _databaseService;
    private readonly DatabaseConfig _config;

    public HealthController(IDatabaseService databaseService, IConfiguration configuration)
    {
        _databaseService = databaseService;
        _config = configuration.GetSection("Database").Get<DatabaseConfig>() ?? new DatabaseConfig();
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(ApiResponse<object>.SuccessResponse(new
        {
            message = "Backend servisi çalışıyor",
            version = "1.0.0",
            endpoints = new
            {
                test = "/api/test",
                tables = "/api/tables",
                user = "/api/user",
                records = "/api/records/{tableName}",
                create = "/api/create/{tableName}",
                update = "/api/update/{tableName}/{id}",
                delete = "/api/delete/{tableName}/{id}",
                labelObjects = "/api/labelobjects/{labelId}/{tableName}",
                labelObjectsCheck = "/api/labelobjects/check/{labelId}"
            }
        }));
    }

    [HttpGet("api/test")]
    public async Task<IActionResult> TestConnection()
    {
        try
        {
            var isConnected = await _databaseService.TestConnectionAsync();
            
            if (isConnected)
            {
                return Ok(ApiResponse<object>.SuccessResponse(new
                {
                    message = "Veritabanı bağlantısı başarılı!",
                    timestamp = DateTime.UtcNow,
                    database = new
                    {
                        server = _config.Server,
                        name = _config.Database,
                        status = "connected"
                    }
                }));
            }
            else
            {
                return StatusCode(500, ApiResponse<object>.ErrorResponse(
                    "Veritabanı bağlantısı başarısız!",
                    null
                ));
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, ApiResponse<object>.ErrorResponse(
                ex.Message,
                "Veritabanı bağlantısı başarısız!"
            ));
        }
    }
}

