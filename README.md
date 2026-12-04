# FinTransfer

FinTransfer; ASP.NET Core 8 Web API + PostgreSQL + React/TypeScript (Vite, Tailwind) ile yazılmış bir para transferi uygulamasıdır. Müşteriler hesap açar, para yatırır, çeker ve transfer yapar; işlem geçmişi (tarih, tür, durum ve min/max tutar filtresiyle) ve raporlar görüntülenir.

## Çalıştırma (Docker)

```bash
cp .env.example .env        # POSTGRES_PASSWORD ve JWT_KEY (>= 32 karakter) değerlerini doldurun
docker compose up --build
```

- Arayüz: http://localhost:3000
- API / Swagger: http://localhost:5080/swagger
- İlk yönetici için `.env` içinde `ADMIN_EMAIL` ve `ADMIN_PASSWORD` (>= 12 karakter) verin.

Migration'lar API açılırken otomatik uygulanır (`Database__MigrateOnStartup`).

Mülakata hazırlık notları için kökteki `MULAKAT_NOTLARI.md` dosyasına bakın. Çözüm dosyası: `FinTransfer.sln`. API projesi `FinTransfer.API`, test projesi `FinTransfer.Tests`. Migration kimliği ve sınıf adı (`20261130000000_InitialCreate`) aynı bırakıldı; mevcut `__EFMigrationsHistory` bozulmaz.

## Geliştirme

```bash
# PostgreSQL (yalnızca db servisi)
docker compose up db

# API
cd FinTransfer.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=FinTransferDb;Username=...;Password=..."
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)"
dotnet run                   # http://localhost:5080

# Frontend (/api isteklerini 5080'e yönlendirir)
cd frontend && npm install && npm run dev   # http://localhost:5173
```

Not: `docker-compose.yml` db servisinin portunu dışarı açmaz. Yerel geliştirme için `ports: ["5432:5432"]` ekleyin.

## Testler

```bash
export TEST_DB_CONNECTION="Host=localhost;Port=5432;Username=postgres;Password=..."
dotnet test
```

Integration testleri gerçek PostgreSQL ister (satır kilidi, trigger ve eşzamanlılık davranışı InMemory ile test edilemez); her test çalıştırması geçici bir veritabanı oluşturur.

## Tasarım kararları

| Konu | Çözüm |
|---|---|
| Para | C# `decimal`, PostgreSQL `numeric(18,2)`. float/double yok. |
| Atomik transfer | Tek DB transaction; bakiye, işlem ve muhasebe satırları birlikte commit edilir. |
| Eşzamanlılık | `SELECT … FOR UPDATE` ile hesap satırı kilidi; kontrol kilit altındaki güncel bakiyeyle yapılır. |
| Deadlock | Hesaplar her zaman `Id` sırasıyla kilitlenir (A→B ve B→A aynı sırayı izler). |
| Idempotency | `Idempotency-Key` başlığı zorunlu; (kullanıcı, anahtar) tekil. Aynı istek tekrarlanırsa ilk sonuç döner (`Idempotent-Replayed: true`), farklı içerikle aynı anahtar 409 verir. |
| Değiştirilemezlik | `Transactions` ve `TransactionEntries` üzerinde UPDATE/DELETE/TRUNCATE'i reddeden DB trigger'ları; ayrıca `SaveChanges` koruması; API'de PUT/DELETE yok. |
| Başarısız işlemler | Kural ihlalleri (yetersiz bakiye, farklı para birimi, pasif hesap…) `Failed` olarak nedenleriyle kaydedilir ve 422 döner. |
| Yetki | JWT; müşteri yalnızca kendi hesap/işlemlerini görür, başkasının hesabı için 404 döner. Admin müşteri ekler, hesap durumunu yönetir. |
| Raporlama | Her işlem tek satır sayılır; transfer çift taraflı etkisine rağmen iki kez toplanmaz. Kapsam içi transferler giriş/çıkışa değil "iç transfer hacmi"ne yazılır. Gün sınırları `Reports:TimeZone` (varsayılan Europe/Istanbul). |
| Şifre | ASP.NET Core `PasswordHasher` (PBKDF2). Gizli anahtarlar yalnızca ortam değişkeni / user-secrets. |

### Mimari

Proje katmanlı bir yapıdadır; her katmanın tek bir sorumluluğu vardır:

- **Controller katmanı** (`Controllers/`): HTTP isteklerini karşılar. İsteği alır, DTO ile doğrular, yetkiyi (JWT/rol) kontrol eder ve işi ilgili Service'e devreder. İş kuralı içermez. Örnek: `AccountsController`, `TransactionsController`, `ReportsController`.
- **Service katmanı** (`Services/`): İş kurallarının bulunduğu yerdir. Bakiye kontrolü, para yatırma/çekme/transfer, satır kilidi, idempotency, filtreleme ve raporlama burada yapılır. Örnek: `TransactionService` (para hareketleri), `TransactionQueryService` (işlem geçmişi ve filtreler), `ReportService` (raporlar).
- **Veritabanı katmanı** (`Data/`, `Models/`, `Migrations/`): Entity Framework Core ile PostgreSQL'e erişim. `AppDbContext` tabloları ve ilişkileri tanımlar, migration'lar şemayı oluşturur, trigger'lar işlem geçmişinin silinmesini/değiştirilmesini engeller.
- **Yardımcı parçalar:** `DTOs/` (istek/yanıt modelleri), `Middleware/` (merkezi hata yönetimi), `Helpers/`.
- **Arayüz** (`frontend/`): React + TypeScript + Tailwind; API'ye `/api` üzerinden REST istekleri atar.

Akış: İstemci → Controller → Service → AppDbContext → PostgreSQL.

**Neden .NET?** ASP.NET Core 8 hızlı, uzun süre destekli (LTS) ve tip güvenli bir platformdur. C# `decimal` tipi para hesaplarında hassasiyet kaybı yaşatmaz. Dahili dependency injection, validasyon, JWT kimlik doğrulama ve Swagger desteği sayesinde modüler ve test edilebilir bir API kolayca kurulur; Entity Framework Core transaction ve migration yönetimini sağlar.

**Neden PostgreSQL?** Açık kaynaklı, ACID uyumlu ve finansal veride güvenilir bir ilişkisel veritabanıdır. `numeric(18,2)` ile tutarları tam hassasiyetle saklar, `SELECT … FOR UPDATE` satır kilidiyle eşzamanlı işlemleri güvenle yönetir ve trigger desteğiyle işlem geçmişinin silinmesini veritabanı seviyesinde engeller.

## Endpoint'ler

`POST /api/auth/register|login` · `GET|POST /api/customers`, `GET|PUT /api/customers/{id}`, `GET /api/customers/{id}/accounts` · `GET|POST /api/accounts`, `GET /api/accounts/{id}`, `GET /api/accounts/{id}/balance`, `PATCH /api/accounts/{id}/status` (Admin) · `POST /api/transactions/deposit|withdraw|transfer`, `GET /api/transactions` (sorgu: `type`, `status`, `accountId`, `from`, `to`, `minAmount`, `maxAmount` — tutar aralığı dahildir), `GET /api/transactions/{id}` · `GET /api/reports/daily|weekly|month` (ve `monthly`), `GET /api/reports/accounts/{id}`.
