using DatabaseCrudApi.Middleware;
using DatabaseCrudApi.Services;
using Serilog;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Serilog yapılandırması (İstanbul saat dilimi için)
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff}] {Message:lj}{NewLine}{Exception}")
    .Enrich.FromLogContext()
    .CreateLogger();

builder.Host.UseSerilog();

// CORS yapılandırması
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Services
builder.Services.AddScoped<IDatabaseService, DatabaseService>();
builder.Services.AddSingleton<IActionLogService, ActionLogService>();

// Controllers
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Middleware pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseMiddleware<ActionLoggingMiddleware>();
// app.UseMiddleware<ErrorHandlingMiddleware>(); // Geçici olarak devre dışı
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

// 404 handler
app.Use(async (context, next) =>
{
    await next();
    if (context.Response.StatusCode == 404 && !context.Response.HasStarted)
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            success = false,
            message = "Endpoint bulunamadı",
            path = context.Request.Path
        };
        await context.Response.WriteAsJsonAsync(response);
    }
});

// Başlangıç logları
var config = builder.Configuration.GetSection("Database").Get<DatabaseCrudApi.Configuration.DatabaseConfig>();
Log.Information("=".PadRight(50, '='));
Log.Information("🚀 Real Backend Servisi 3001 portunda çalışıyor");
Log.Information("📊 API Base URL: http://localhost:3001/api");
Log.Information("🔗 Test URL: http://localhost:3001/api/test");
Log.Information("📋 Tablolar: http://localhost:3001/api/tables");
Log.Information("🔗 VpLabelObject: http://localhost:3001/api/labelobjects/:labelId/:tableName");
Log.Information("🔍 VpLabelObject Check: http://localhost:3001/api/labelobjects/check/:labelId");
if (config != null)
{
    Log.Information("🗄️  Veritabanı: {Database}", config.Database);
    Log.Information("🖥️  Server: {Server}:{Port}", config.Server, config.Port);
}
Log.Information("=".PadRight(50, '='));

// Veritabanı bağlantı testi
try
{
    using var scope = app.Services.CreateScope();
    var dbService = scope.ServiceProvider.GetRequiredService<IDatabaseService>();
    var isConnected = await dbService.TestConnectionAsync();
    if (isConnected)
    {
        Log.Information("✅ SQL Server bağlantısı başarılı!");
        if (config != null)
        {
            Log.Information("📊 Server: {Server}", config.Server);
            Log.Information("🗄️  Veritabanı: {Database}", config.Database);
        }
    }
    else
    {
        Log.Warning("⚠️  Bağlantı kurulamadı. İstek geldiğinde tekrar denenecek.");
    }
}
catch (Exception ex)
{
    Log.Warning(ex, "⚠️  Bağlantı kurulamadı. İstek geldiğinde tekrar denenecek.");
}

app.Run("http://localhost:3001");
