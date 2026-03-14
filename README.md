# Database CRUD API - ASP.NET Core

Backend API servisi - SQL Server CRUD işlemleri için ASP.NET Core Web API.

## Özellikler

- ✅ SQL Server veritabanı bağlantısı (Microsoft.Data.SqlClient)
- ✅ RESTful API endpoints
- ✅ CORS desteği
- ✅ SQL Injection koruması
- ✅ Otomatik bağlantı yönetimi
- ✅ Serilog ile logging
- ✅ Dependency Injection
- ✅ Modüler mimari

## Teknoloji Stack

- **.NET 7.0**
- **ASP.NET Core Web API**
- **Dapper** - Veritabanı ORM
- **Microsoft.Data.SqlClient** - SQL Server bağlantısı
- **Serilog** - Logging

## Kurulum

```bash
cd backend/DatabaseCrudApi
dotnet restore
dotnet build
dotnet run
```

## Yapılandırma

Veritabanı bağlantı bilgileri `appsettings.json` dosyasında yapılandırılmıştır:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=VeriBranchFinansbank_Common;User Id=sa;Password=Guv3nli_Sifre#2025;TrustServerCertificate=True;Encrypt=False;Connection Timeout=30;"
  },
  "Database": {
    "Server": "localhost",
    "Port": 1433,
    "Database": "VeriBranchFinansbank_Common",
    "MaxPoolSize": 10,
    "MinPoolSize": 0,
    "ConnectionTimeout": 30,
    "RequestTimeout": 30
  }
}
```

## API Endpoints

### Health & Test
- `GET /` - Health check ve endpoint listesi
- `GET /api/test` - Veritabanı bağlantı testi

### User
- `GET /api/user` - Sistem kullanıcı bilgisi

### Tables
- `GET /api/tables` - Tüm tabloları listele (exclude parametresi ile filtreleme)
- `GET /api/schema/{tableName}` - Tablo şemasını getir

### Records (CRUD)
- `GET /api/records/{tableName}` - Kayıtları listele (pagination, CreateBy filtresi)
- `GET /api/records/{tableName}/filter` - Dinamik filtreleme
- `POST /api/create/{tableName}` - Yeni kayıt oluştur
- `PUT /api/update/{tableName}/{id}` - Kayıt güncelle
- `DELETE /api/delete/{tableName}/{id}` - Kayıt sil
- `GET /api/records/{tableName}/check` - TransactionID/ChannelID kombinasyon kontrolü

### Label Objects
- `GET /api/labelobjects/check/{labelId}` - VpLabelObject aktif kayıt kontrolü
- `GET /api/labelobjects/{labelId}/{tableName}` - Enum değerine göre VpLabelObject filtreleme

## Proje Yapısı

```
DatabaseCrudApi/
├── Controllers/          # API Controller'ları
│   ├── HealthController.cs
│   ├── UserController.cs
│   ├── TablesController.cs
│   ├── RecordsController.cs
│   └── LabelObjectsController.cs
├── Services/             # İş mantığı servisleri
│   ├── IDatabaseService.cs
│   └── DatabaseService.cs
├── Models/               # Veri modelleri
│   ├── ApiResponse.cs
│   ├── TableInfo.cs
│   ├── ColumnInfo.cs
│   └── RecordsResponse.cs
├── Middleware/           # Middleware'ler
│   └── ErrorHandlingMiddleware.cs
├── Utilities/            # Yardımcı sınıflar
│   ├── ValidationHelper.cs
│   └── SqlTypeHelper.cs
├── Configuration/        # Konfigürasyon sınıfları
│   └── DatabaseConfig.cs
├── Program.cs            # Ana uygulama giriş noktası
└── appsettings.json      # Yapılandırma dosyası
```

## Port

Backend servisi varsayılan olarak **3001** portunda çalışır. Portu değiştirmek için `Program.cs` dosyasındaki `app.Run("http://localhost:3001")` satırını düzenleyin.

## Güvenlik

- SQL Injection koruması (parametreli sorgular)
- Input validasyonu (tablo adı, kolon adı, label ID)
- CORS yapılandırması
- Error handling middleware

## Logging

Serilog kullanılarak logging yapılmaktadır. Loglar console'a yazılır ve timestamp içerir.

## Node.js Backend'den Farklar

- **Dependency Injection**: ASP.NET Core'un built-in DI container'ı kullanılıyor
- **Middleware Pipeline**: ASP.NET Core middleware pipeline'ı kullanılıyor
- **Strong Typing**: C# tip güvenliği
- **Dapper**: mssql yerine Dapper ORM kullanılıyor
- **Configuration**: appsettings.json ile yapılandırma yönetimi

