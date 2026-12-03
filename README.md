# FinTransfer

Finansal işlem ve para transferi simülasyonudur. Müşteri hesap açar, bakiye görür, para yatırır, çeker ve başka bir müşteri hesabına transfer eder. Çift taraflı defter tutulur. Gerçek banka, gerçek IBAN ve gerçek ödeme yoktur.

Ödev: YUI Teknoloji, Ödev 1. Teslim: 2 Aralık 2026.

## Proje açıklaması

Müşteri kendi hesaplarını yönetir ve parayı kendisi hareket ettirir. Operasyon (`BackOffice`) müşteri açar, adı günceller ve hesabı pasifleştirir. Operasyon müşteri parasını yatırmaz, çekmez ve transfer etmez. Sistem kasası giriş yapamaz. Liste ve raporlarda görünmez.

Her başarılı işlemde borç ile alacak aynı tutardadır. Yetersiz bakiye ve pasif hesap `Failed` satırı bırakır, bakiye değişmez. Commit'ten önceki teknik hata ise hiçbir satır bırakmaz.

## Kullanılan teknolojiler

- Backend: C#, ASP.NET Core (.NET 8), EF Core 8, PostgreSQL 16, JWT, Swagger, FluentValidation, xUnit
- Frontend: React, TypeScript, Vite, Tailwind CSS, Axios, React Router, Recharts
- Çalıştırma: Docker, Docker Compose, nginx

## Mimari yapı

Dört katman vardır. Bağımlılık yalnız içeri doğrudur.

| Katman | Proje | Sorumluluk |
| --- | --- | --- |
| Domain | `backend/src/FinTransfer.Domain` | Hesap, işlem, para ölçeği. HTTP ve veritabanı bilmez |
| Application | `backend/src/FinTransfer.Application` | DTO, doğrulama, kullanım sözleşmeleri |
| Infrastructure | `backend/src/FinTransfer.Infrastructure` | EF Core, PostgreSQL, parola, JWT üretimi, defter |
| Api | `backend/src/FinTransfer.Api` | HTTP, ProblemDetails, Swagger |

Arayüz `frontend/` içindedir.

## Gereksinimler

Yerel çalıştırma:

- .NET 8 SDK
- Node.js 22
- PostgreSQL 16

Docker ile çalıştırma:

- Docker Engine
- Docker Compose v2

## Kurulum

```bash
git clone <depo-adresi>
cd FinTransfer
```

Backend paketleri çözümün içindedir. Frontend:

```bash
cd frontend
npm install
```

EF aracı depo kökündeki `.config/dotnet-tools.json` dosyasındadır. Global kurulum aranmaz.

```bash
dotnet tool restore
```

## Veritabanı bağlantısı

Geliştirme bağlantısı `backend/src/FinTransfer.Api/appsettings.Development.json` içindedir:

```text
Host=localhost;Port=5432;Database=fintransfer;Username=fintransfer;Password=fintransfer
```

Başka bir sunucu için ortam değişkeni yeterlidir. Bu değer dosyaya yazılmaz:

```bash
export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=fintransfer;Username=fintransfer;Password=fintransfer"
```

Üretim imza anahtarı da ortam değişkenidir. En az 32 karakter olmalıdır. `appsettings.json` içine konmaz.

```bash
export Jwt__SigningKey="buraya-en-az-32-karakterlik-anahtar"
```

Development ortamında anahtar boşsa kodun içindeki geliştirme yedeği kullanılır. Bu yedek üretimde kullanılmaz.

## Migration işlemleri

API açılışta şemayı kendisi uygulamaz. Test süreci (`Testing`) hariç. Böylece üretimde süreç, haberiniz olmadan tablo değiştirmez.

Yerel PostgreSQL için, depo kökünden:

```bash
dotnet tool restore
dotnet ef database update \
  --project backend/src/FinTransfer.Infrastructure \
  --startup-project backend/src/FinTransfer.Api
```

Docker için ayrı migrator servisi vardır. O da aynı `--migrate` komutunu çalıştırır ve çıkar. Ayrıntı aşağıdaki Docker bölümündedir.

## Backend çalıştırma

Önce migration uygulanmış olmalıdır.

```bash
dotnet run --project backend/src/FinTransfer.Api --launch-profile http
```

- Sağlık kontrolü: [http://127.0.0.1:5088/health](http://127.0.0.1:5088/health)
- Swagger: [http://127.0.0.1:5088/swagger](http://127.0.0.1:5088/swagger)

Swagger beş gruptadır: Auth, Customers, Accounts, Transactions, Reports.

## Frontend çalıştırma

```bash
cd frontend
npm install
npm run dev
```

Arayüz: [http://127.0.0.1:43123](http://127.0.0.1:43123)

Vite, `/api` ile başlayan çağrıları `http://127.0.0.1:5088` adresine iletir. Refresh çerezinin yolu `/api/auth` olduğu için proxy bu önekle çalışır. `frontend/.env.example` içinde `VITE_API_BASE_URL` boş bırakılır.

Üretim derlemesi:

```bash
cd frontend
npm run build
```

## Docker ile çalıştırma

Kökte `.env.example` dosyasını `.env` yapın. Parolayı ve imza anahtarını yerelde değiştirin. Örnek değerler üretimde kullanılmamalıdır.

```bash
cp .env.example .env
docker compose up -d postgres
docker compose --profile migrate run --rm migrator
docker compose up -d api web
```

- Arayüz: [http://localhost:8080](http://localhost:8080)
- Swagger: [http://localhost:5088/swagger](http://localhost:5088/swagger)
- Postgres konteyneri: `localhost:5432`

`migrator` yalnız `--migrate` ile şemayı uygular ve durur. `api` açılışta migrate etmez. Development ortamında örnek kullanıcıları otomatik ekler. `web`, nginx ile tek sayfalık uygulamayı sunar ve `/api` isteklerini `api` servisine iletir.

Yerel PostgreSQL 5432 portunu kullanıyorsa Compose dosyasındaki sol tarafı değiştirin. Örneğin `"5433:5432"`.

Üretimde `ASPNETCORE_ENVIRONMENT=Production` yapın, güçlü bir `Jwt__SigningKey` verin ve örnek kullanıcıları beklemeyin. Onlar yalnız Development ortamının başlangıç verileridir.

## Testleri çalıştırma

```bash
dotnet test backend/FinTransfer.sln
cd frontend
npm run lint
npm run build
```

Para testleri EF InMemory kullanmaz. Entegrasyon testleri yerel PostgreSQL üzerinde `fintransfer_test` veritabanına gider.

## Swagger adresi

Yerel ve Docker API:

[http://127.0.0.1:5088/swagger](http://127.0.0.1:5088/swagger)

Gruplar ayrıca `/swagger/auth/swagger.json`, `/swagger/customers/swagger.json`, `/swagger/accounts/swagger.json`, `/swagger/transactions/swagger.json` ve `/swagger/reports/swagger.json` adreslerindedir.

## Örnek test kullanıcıları

Yalnızca `ASPNETCORE_ENVIRONMENT=Development` iken otomatik eklenir. Üretimde oluşmazlar. Parolalar düz metin olarak veritabanına yazılmaz.

| Rol | E-posta | Parola |
| --- | --- | --- |
| Müşteri | `dev.customer@fintransfer.local` | `Dev-Customer-12345` |
| Operasyon | `dev.backoffice@fintransfer.local` | `Dev-BackOffice-12345` |

Kayıt ekranından yeni bir müşteri de açılabilir. Parola en az 10 karakter olmalı, en az bir harf ve bir rakam içermelidir.
