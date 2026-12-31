# RegLink — DomainIndia Windows Plesk Deployment Pack

> **Isolation Rule:** Always host RegLink on its **own subdomain**, **own IIS Application Pool**, **own SQL Server database + DB login**, and **own data folders**. Never modify or share resources with the other live website/database on the hosting account.

---

## 1. Pre-Deployment Checks in Plesk

- Confirm ASP.NET Core Hosting Bundle installed (`net8.0` default; if Plesk supports `.NET 10` only, update `<TargetFramework>` in `Directory.Build.props` to `net10.0`).
- Create subdomain (e.g., `reg.yourdomain.com`) with **dedicated Application Pool** and **InProcess** hosting enabled.
- Enable **Let's Encrypt SSL** and turn on **Permanent SEO-safe 301 redirect from HTTP to HTTPS**.

## 2. Database Setup (SQL Server 2019)

1. In Plesk → **Databases** → create a **new** database (e.g., `reglink_db`) and **new** DB user (`reglink_user`).
2. Verify database compatibility level is `150` (SQL Server 2019 default).
3. Run the idempotent SQL script [`docs/sql/schema-idempotent.sql`](sql/schema-idempotent.sql) against `reglink_db` using Plesk SQL manager / SSMS / myLittleAdmin. Safe to re-run on future upgrades.

## 3. Data Folders OUTSIDE `wwwroot`

Create these directories outside the public web root (e.g., alongside `httpdocs`):

- `C:\Inetpub\vhosts\<domain>\reglink_data\uploads` (`UPLOAD_DIR`)
- `C:\Inetpub\vhosts\<domain>\reglink_data\dpkeys` (`DP_KEYS_DIR`)
- `C:\Inetpub\vhosts\<domain>\reglink_data\logs` (`LOG_DIR`)

**Permissions checklist:** Grant **Modify / Read & Write** ONLY to this subdomain's IIS App Pool identity (e.g., `IIS APPPOOL\reg.yourdomain.com` or Plesk `IWPD_*` user). Never grant write access inside `httpdocs\wwwroot`.

## 4. Publish Command (PowerShell on Dev Machine)

```powershell
cd D:\reglink
dotnet publish src\RegLink.Web\RegLink.Web.csproj -c Release -o publish\reglink-win --no-self-contained
```

Copy the contents of `publish\reglink-win` into your subdomain's document root (keeping `Fonts\*.ttf` intact alongside the DLLs).

## 5. Production Configuration (`appsettings.Production.json`)

Copy `appsettings.Production.template.json` to `appsettings.Production.json` **on the server only** (never commit it to Git) and fill in:
- `ConnectionStrings:DefaultConnection` (new `reglink_db` & `reglink_user`)
- `Storage:UploadDir`, `Storage:DataProtectionKeysDir`, `Logging:LogDir`
- `Security:IpHashSalt` — generate 64 random hex chars:
  ```powershell
  [Convert]::ToHexString((1..32 | ForEach-Object { Get-Random -Maximum 256 }))
  ```
- `Registration:BaseUrl` — `https://reg.yourdomain.com`
- `AllowedHosts` — `reg.yourdomain.com`
- `SeedAdmin:Username` / `SeedAdmin:InitialPassword` — **remove `InitialPassword` after first login and password change!**

> **Startup Safety Guard:** In Production, the app will **refuse to start** if `UPLOAD_DIR` resolves inside `wwwroot` or if `IpHashSalt` is shorter than 16 characters.

## 6. Post-Deploy Smoke Test Checklist

1. `https://reg.yourdomain.com/health` → `"status":"Healthy"`, `"database":"Healthy"`.
2. Sign in at `/Admin/Account/Login` with seeded admin → verify forced password change.
3. Create a test tournament & link → download QR PNG → open `/r/{slug}` on phone.
4. Submit a test player with Marathi name + photo + PDF ID → verify `REG-0001`.
5. Admin → View Registrations → verify photo preview + Admin-only ID download.
6. Export **Excel** (verify 3 sheets, Marathi intact) and **PDF** (verify Noto Devanagari shaping & thumbnails work on the host — if QuestPDF native DLLs ever fail on shared hosting, switch to PDFsharp/MigraDoc fallback and re-verify Marathi text).
7. Verify `UPLOAD_DIR` has zero public URL access and logs appear in `LOG_DIR`.
8. Verify `AuditLogs` recorded every action.

## 7. Backup & Rollback Checklist

- **Daily backup:** Both `reglink_db` (SQL `.bak`) **and** `reglink_data\uploads` + `reglink_data\dpkeys`.
- **Rollback plan:**
  1. Take `reglink_db` backup before uploading any new release.
  2. Keep previous published folder zip as `release-prev.zip`.
  3. Put `app_offline.htm` in site root during file swap so IIS releases DLL locks cleanly.
  4. Never drop columns or tables in migrations; new migrations must remain backward-compatible with the previous app version.
  5. If an update fails, restore `release-prev.zip`, remove `app_offline.htm`, and verify `/health`.
