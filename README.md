# CricEntry (by SK Solutions) — Cricket Tournament Registration System

Standalone, production-grade ASP.NET Core web application for local cricket tournaments in India. Admins create shareable expiring registration links (usually shared via WhatsApp). Players register anonymously from mobile phones, upload photos and optional/required ID documents, and receive a race-safe registration number (`REG-0001`). Admins/Staff review entries and export clean per-link **PDF** (with embedded Devanagari fonts for Marathi/Hindi) and **Excel** (3 sheets, formula-injection guarded).

## Stack

- **ASP.NET Core MVC (`net8.0`)** + EF Core 8 (SQL Server 2019 compat level `150`)
- **ClosedXML** (MIT) — Excel exports (3 sheets, future-friendly cricket scoring columns)
- **QuestPDF Community** + **SkiaSharp** (MIT) — A4 PDF with static `Noto Sans` + `Noto Sans Devanagari` fonts & downscaled thumbnails
- **QRCoder** (MIT) — PNG QR codes (`PngByteQRCode`, no `System.Drawing.Common`)
- **FluentValidation** — business rule validation
- **Serilog** — rolling daily log files outside `wwwroot`
- Built-in **ASP.NET Core Rate Limiter**, **Data Protection** (persisted keys), custom `AdminUsers` cookie auth with `PasswordHasher`, salted HMAC-SHA256 IP hashing

## Local Setup (Windows PowerShell)

Prerequisites: .NET 8/10 SDK, SQL Server Express or LocalDB.

```powershell
cd D:\reglink

# 1. Restore & build
dotnet build RegLink.sln

# 2. Apply EF migrations to local .\SQLEXPRESS (RegLinkDb)
dotnet ef database update --project src\RegLink.Infrastructure --startup-project src\RegLink.Web

# 3. Set first admin seed credentials securely (never commit secrets!)
$env:SeedAdmin__Username = "admin"
$env:SeedAdmin__InitialPassword = "YourStrongTempPassword#1"

# 4. Run the web app
cd src\RegLink.Web
dotnet run --launch-profile https
```

Open:
- App: `https://localhost:7140/`
- Health check: `https://localhost:7140/health`
- Admin login: `https://localhost:7140/Admin/Account/Login`

## Configuration Keys & Env Overrides

| Config Key | Flat Env Override | Purpose |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | SQL Server 2019 connection string |
| `Storage:UploadDir` | `UPLOAD_DIR` | **MUST be outside `wwwroot`** |
| `Storage:DataProtectionKeysDir` | `DP_KEYS_DIR` | Persisted keys across IIS app pool recycles |
| `Logging:LogDir` | `LOG_DIR` | Serilog rolling log files |
| `Security:IpHashSalt` | `Security__IpHashSalt` | Random secret (min 16 chars in Production) |
| `Registration:BaseUrl` | `Registration__BaseUrl` | Public URL prefix for share links & QR PNGs |
| `Registration:ExpiryGraceSeconds` | `Registration__ExpiryGraceSeconds` | Default `120`s grace for forms loaded pre-expiry |
| `SeedAdmin:Username` / `InitialPassword` | `SeedAdmin__*` | Seeds first admin only when `AdminUsers` is empty |
| `Turnstile:Enabled` / `SiteKey` / `SecretKey` | `Turnstile__*` | Optional Cloudflare Turnstile (off by default) |

## Migrations & Sample Data

```powershell
# Regenerate idempotent SQL script for Plesk/shared hosting
dotnet ef migrations script --idempotent --project src\RegLink.Infrastructure --startup-project src\RegLink.Web --output docs\sql\schema-idempotent.sql

# Optional: load 2 tournaments, 2 links & 20 Marathi/English sample registrations (-f 65001 keeps UTF-8 Devanagari intact)
sqlcmd -S ".\SQLEXPRESS" -d "RegLinkDb" -E -C -f 65001 -i "docs\sql\seed-sample-data.sql"
```

## Run Tests

```powershell
dotnet test RegLink.sln
```

## Security & Privacy Highlights

- Zero public URLs to player photos or ID documents; files stored outside `wwwroot` with GUID names and magic-byte verification.
- Photos served only to authenticated Admin/Staff (`PHOTO_VIEWED` audit logged). ID documents served **only to Admin** (`ID_DOC_VIEWED` audit logged, never exported).
- Per-link **Purge ID Docs** button + optional lazy auto-purge `N` days after expiry.
- Strict CSP (`style-src 'self'; script-src 'self'`), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, HSTS, antiforgery on all POSTs, rate limits on `/Admin/Account/Login` and `POST /r/{slug}`, honeypot + min fill-time bot check.
- Salted HMAC-SHA256 IP hashes only; raw IPs and file paths are never stored or logged.

See [docs/deployment-plesk.md](docs/deployment-plesk.md) for the full DomainIndia Plesk deployment pack.
