# SportotoProMax API

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-5C2D91)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Data%20Store-CC2927?logo=microsoftsqlserver&logoColor=white)
![Status](https://img.shields.io/badge/status-feature%20branch-blue)

SportotoProMax API; Spor Toto hafta verilerini, olasilik matrislerini, kapsama uretimini, portfoy optimizasyonunu, abonelik/auth yetkilerini ve export akisini servis eden ASP.NET Core Web API projesidir.

> Bu API veri analizi ve karar destek amaclidir. Kazanc garantisi, bahis oynatma veya harici bahis sitesi yonlendirmesi uretmez.

## Genel Mimari

```mermaid
flowchart LR
    Web[SportotoProMax Web] -->|Bearer token / proxy| API[ASP.NET Core API]
    API --> Auth[AuthTokenService]
    API --> Sub[SubscriptionAccessService]
    API --> Coverage[CoverageGenerationService]
    API --> Portfolio[PortfolioOptimizationService]
    API --> Export[CouponExportService]
    API --> Repos[SQL Repositories]
    Repos --> Db[(SQL Server - SporTotoFormApp)]
    API --> Logos[Team Logo Cache]
    Logos --> AppData[(App_Data/team-logos)]
```

## Ana Yetenekler

| Alan | Aciklama |
| --- | --- |
| Guncel hafta | Aktif haftayi, maclari ve olasilik analizini servis eder. |
| Kapsama | 13/14 hedefli kolon kapsama uretimi yapar. |
| Portfoy | Kolon setlerini risk ve cesitlilik hedefleriyle optimize eder. |
| Export | Kupon kolonlarini TXT/Excel uyumlu cikti olarak dondurur. |
| Auth | E-posta/sifre ile kayit ve giris, HMAC imzali bearer token. |
| Abonelik | Free/Premium/Pro plan ozellikleri ve limitleri. |
| Gecmis analiz | Prediction run listesi, detaylari ve canli sonuc sinyalleri. |

## Endpoint Haritasi

### SportotoProMax Web API Sozlesmesi

| Metot | Endpoint | Amac |
| --- | --- | --- |
| GET | `/api/rounds/current` | Guncel haftayi dondurur. |
| GET | `/api/rounds/{roundId}/matches` | Haftanin mac listesini dondurur. |
| GET | `/api/rounds/{roundId}/probabilities` | Mac bazli olasilik matrisini dondurur. |
| POST | `/api/coverage/generate` | Abonelik yetkisine gore kapsama kolonlari uretir. |
| POST | `/api/portfolio/optimize` | Secili kolon portfoyunu optimize eder. |
| GET | `/api/subscription/me` | Kullanici/abonelik snapshot bilgisini dondurur. |
| POST | `/api/exports/coupons` | Kupon kolonlarini export eder. |

### Auth ve Abonelik

| Metot | Endpoint | Aciklama |
| --- | --- | --- |
| POST | `/api/auth/register` | Yeni kullanici olusturur. `IsAgeConfirmed` ve `HasAcceptedTerms` zorunludur. |
| POST | `/api/auth/login` | E-posta/sifre dogrular, bearer token dondurur. |
| GET | `/api/auth/me` | Header token veya anonim fallback ile kullanici snapshot dondurur. |
| POST | `/api/subscription/select` | Giris yapmis kullanicinin planini degistirir. |

### Prediction ve Analiz

| Metot | Endpoint | Aciklama |
| --- | --- | --- |
| GET | `/api/prediction-runs?take=500` | Tahmin run arxivini listeler. |
| GET | `/api/prediction-runs/{id}` | Run detayini ve kupon performansini dondurur. |
| POST | `/api/prediction-runs/evaluate` | Gecmis run degerlendirmesini tetikler. |
| GET | `/api/prediction-insight/current` | Guncel insight ozetini dondurur. |

## Auth Akisi

```mermaid
sequenceDiagram
    participant W as Web
    participant A as API
    participant U as Users Table
    participant S as Subscriptions Table

    W->>A: POST /api/auth/register
    A->>A: Email/sifre/yas/sozlesme validasyonu
    A->>U: PBKDF2 hash + kullanici kaydi
    A->>S: Free abonelik olustur
    A-->>W: AccessToken + SubscriptionMeResponse

    W->>A: POST /api/auth/login
    A->>U: Kullanici ve hash kontrolu
    A-->>W: AccessToken

    W->>A: GET /api/subscription/me Authorization: Bearer
    A->>A: HMAC token dogrulama
    A-->>W: Plan, features, limits
```

## Abonelik Yetki Matrisi

| Ozellik | Free | Premium | Pro |
| --- | :---: | :---: | :---: |
| 13 hedef kapsama | Kapali | Acik | Acik |
| 14 hedef kapsama | Kapali | Acik | Acik |
| Export | Kapali | Acik | Acik |
| Backtest | Kapali | Kapali | Acik |
| Audit raporlari | Kapali | Kapali | Acik |
| API erisimi | Kapali | Kapali | Acik |

## Proje Yapisi

```text
SporTotoFomApp.Api/
├─ Controllers/        HTTP endpointleri
├─ Data/               SQL repository katmani
├─ Database/           Connection factory
├─ Models/             DTO ve mapperlar
├─ Services/           Domain servisleri
├─ App_Data/           Team logo cache
├─ Program.cs          DI ve middleware kurulumu
└─ appsettings.json    SQL Server ve servis ayarlari
```

## Kurulum

### Gereksinimler

- .NET 8 SDK
- SQL Server
- `SporTotoFormApp` veritabani

### Ayarlar

`appsettings.json` icinde varsayilan SQL Server baglantisi:

```json
{
  "ConnectionStrings": {
    "SporTotoDb": "Server=DESKTOP-27OP6L7;Database=SporTotoFormApp;Integrated Security=True;Encrypt=False;TrustServerCertificate=True;"
  }
}
```

Gerekirse kendi makinen icin `ConnectionStrings:SporTotoDb` degerini degistir.

## Calistirma

```powershell
dotnet restore
dotnet build
dotnet run --urls http://localhost:5121
```

Saglikli baslangicta API su adreste dinler:

```text
http://localhost:5121
```

## Hizli Test

```powershell
Invoke-RestMethod http://localhost:5121/api/rounds/current
Invoke-RestMethod http://localhost:5121/api/subscription/me
```

Kayit ornegi:

```powershell
$body = @{
  email = "demo@sportotopromax.local"
  password = "TestPass123!"
  displayName = "Demo Kullanici"
  isAgeConfirmed = $true
  hasAcceptedTerms = $true
} | ConvertTo-Json

Invoke-RestMethod http://localhost:5121/api/auth/register `
  -Method Post `
  -ContentType "application/json" `
  -Body $body
```

## Guvenlik Notlari

- Sifreler PBKDF2 ile hashlenir.
- Token formatindan uygulama sorumludur: `spm.<payload>.<signature>`.
- `HasAcceptedTerms` ve `IsAgeConfirmed` olmadan kayit reddedilir.
- Abonelik kontrolleri `SubscriptionAccessService` uzerinden merkezi uygulanir.
- Response metinleri kazanc garantisi veya bahis yonlendirmesi icermez.

## Branch

Bu README, su feature branch icin hazirlandi:

```text
sportotopromax-auth-subscription-pages
```
