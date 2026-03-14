# Kullanıcı Aksiyon Loglama Sistemi

Bu dokümantasyon, kullanıcı aksiyonlarının backend ve frontend'de loglanması için oluşturulan altyapıyı açıklar.

## Özellikler

- ✅ Backend API isteklerini otomatik loglama
- ✅ Frontend kullanıcı aksiyonlarını loglama
- ✅ Config üzerinden loglama kontrolü
- ✅ JSON formatında yapılandırılabilir log dosyaları
- ✅ Günlük log dosyaları (tarih bazlı)
- ✅ Thread-safe dosya yazma

## Konfigürasyon

### Backend (appsettings.json)

```json
{
  "ActionLog": {
    "Enabled": true,                    // Loglama aktif/pasif
    "LogDirectory": "logs/actions",     // Log dosyalarının yazılacağı klasör
    "LogFileNameFormat": "actions-{date}.log",  // Log dosya adı formatı
    "LogBackendActions": true,          // Backend aksiyonlarını logla
    "LogFrontendActions": true,         // Frontend aksiyonlarını logla
    "LogLevel": "Information",         // Log seviyesi
    "IncludeRequestHeaders": false,     // Request header'ları dahil et
    "IncludeRequestBody": false,       // Request body'yi dahil et
    "IncludeResponseBody": false,       // Response body'yi dahil et
    "MaxLogFileSizeMB": 10,            // Maksimum log dosya boyutu (MB)
    "MaxLogFiles": 30                  // Maksimum log dosya sayısı
  }
}
```

### Log Klasörü

Log dosyaları varsayılan olarak `logs/actions/` klasörüne yazılır. Bu klasör otomatik olarak oluşturulur.

## Log Formatı

Log dosyaları artık **kullanıcı dostu, okunabilir bir format** kullanmaktadır. Her log girişi ayrı bir blok olarak gösterilir.

### Backend Log Formatı Örneği

```
═══════════════════════════════════════════════════════════════
⏰ Zaman: 2025-12-27 22:00:00.123
📍 Kaynak: Backend
🎯 Aksiyon: GET /api/tables
📋 Detaylar:
   👤 Kullanıcı: hakanselvi
   🔧 HTTP Metodu: GET
   🛤️ Endpoint: /api/tables
   📊 Durum Kodu: ✅ 200
   ⏱️ Süre: 45ms
   🌐 IP Adresi: 127.0.0.1
   🔧 Teknik Detaylar:
      • UserAgent: Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)
═══════════════════════════════════════════════════════════════
```

### Frontend Log Formatı Örneği

```
═══════════════════════════════════════════════════════════════
⏰ Zaman: 2025-12-27 22:00:15.456
📍 Kaynak: Frontend
🎯 Aksiyon: ➕ CREATE işlemi - Tablo: VpLabel (ID: 123)
📋 Detaylar:
   👤 Kullanıcı: hakanselvi
   ⚙️ İşlem Tipi: CREATE
   📊 Tablo Adı: VpLabel
   🆔 Kayıt ID: 123
   ✅ İşlem Durumu: Başarılı
   🏷️ Label ID: 456
   📝 Label Adı: Test Label
═══════════════════════════════════════════════════════════════
```

### Hata Log Formatı Örneği

```
═══════════════════════════════════════════════════════════════
⏰ Zaman: 2025-12-27 22:00:30.789
📍 Kaynak: Frontend
🎯 Aksiyon: ❌ Hata: Kayıt oluşturulamadı
📋 Detaylar:
   👤 Kullanıcı: hakanselvi
   ⚙️ İşlem Tipi: CREATE
   📊 Tablo Adı: VpTransactionAttributes
   ❌ İşlem Durumu: Başarısız
   ❌ Hata Mesajı: TransactionID ve ChannelID kombinasyonu zaten mevcut
═══════════════════════════════════════════════════════════════
```

## Kullanım

### Backend

Backend loglama otomatik olarak `ActionLoggingMiddleware` tarafından yapılır. Her HTTP isteği otomatik olarak loglanır.

### Frontend

Frontend'de loglama için `actionLogger.js` utility'si kullanılır:

```javascript
import { logAction, logCRUDOperation, logApiCall, logUIAction } from './utils/actionLogger.js';

// Genel action loglama
logAction('User clicked button', { buttonId: 'submitBtn' });

// CRUD işlemi loglama
logCRUDOperation('CREATE', 'VpLabel', 123, true, { labelName: 'Test Label' });

// API çağrısı loglama
logApiCall('/api/tables', 'GET');

// UI action loglama
logUIAction('Button Click', document.getElementById('btnSubmit'));
```

## Loglanan Aksiyonlar

### Backend
- Tüm HTTP istekleri (GET, POST, PUT, DELETE)
- Request/Response detayları (config'e göre)
- İstek süresi (duration)
- IP adresi ve User-Agent

### Frontend
- CRUD işlemleri (CREATE, READ, UPDATE, DELETE)
- API çağrıları
- Form submit işlemleri
- UI aksiyonları (button click, navigation vb.)
- Hata durumları

## Log Dosyaları

Log dosyaları günlük olarak oluşturulur:
- Format: `actions-YYYY-MM-DD.log`
- Örnek: `actions-2025-12-27.log`

Her satır bir JSON objesi içerir, bu sayede kolayca parse edilebilir.

## Log Analizi

Log dosyalarını analiz etmek için:

```bash
# Belirli bir tarihin loglarını görüntüle
cat logs/actions/actions-2025-12-27.log

# JSON formatında parse et
cat logs/actions/actions-2025-12-27.log | jq '.'

# Sadece CREATE işlemlerini filtrele
cat logs/actions/actions-2025-12-27.log | jq 'select(.Action | contains("CREATE"))'

# Hata loglarını filtrele
cat logs/actions/actions-2025-12-27.log | jq 'select(.Metadata.success == false)'
```

## Performans

- Loglama asenkron yapılır, uygulama performansını etkilemez
- Thread-safe dosya yazma (SemaphoreSlim kullanılır)
- Büyük request/response body'ler loglanmaz (config ile kontrol edilir)

## Güvenlik

- Hassas bilgiler (şifreler, token'lar) loglanmamalı
- `IncludeRequestBody` ve `IncludeResponseBody` production'da `false` olmalı
- Log dosyaları güvenli bir yerde saklanmalı

## Örnek Log Çıktısı

Log dosyaları artık okunabilir bir format kullanmaktadır. Örnek log dosyası için `logs/actions/EXAMPLE.log` dosyasına bakabilirsiniz.

### Özellikler

- ✅ **Emoji'ler**: Her alan için anlamlı emoji'ler
- ✅ **Türkçe Etiketler**: Tüm alanlar Türkçe etiketlerle gösterilir
- ✅ **Kategorize Edilmiş**: Önemli bilgiler önce, teknik detaylar sonra
- ✅ **Başarı/Hata Durumu**: Görsel olarak net gösterim
- ✅ **Okunabilir Format**: Her log girişi ayrı bir blok
- ✅ **Ayırıcı Çizgiler**: Her log girişi net bir şekilde ayrılır

