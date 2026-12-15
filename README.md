# CarryBridge — local Windows SQL Server edition

React + TypeScript / ASP.NET Core 10 API / EF Core / local SQL Server Express / Google OpenID Connect.

This version uses SQL Server installed directly on Windows, not Docker. No Docker, WSL or Virtual Machine Platform is required for this project. Google sign-in and the API contract are unchanged. Only development configuration and setup changed.

## 1. Install prerequisites

Assumes a supported Windows x64 PC. Install:
- VS Code: https://code.visualstudio.com/download
- .NET 10 SDK (not just Runtime): https://dotnet.microsoft.com/download/dotnet/10.0
- Node.js 24 LTS: https://nodejs.org/en/download
- Git (optional for running): https://git-scm.com/downloads/win
- SQL Server Express and SSMS, as described below.

Install the C# Dev Kit extension in VS Code; the SQL Server (mssql) extension is optional. Reopen VS Code after installing tools. Check in a PowerShell terminal:

```powershell
dotnet --list-sdks
node --version
npm.cmd --version
```

Keep any existing working installation of these tools. Use npm.cmd if PowerShell blocks npm.ps1; do not weaken global execution policies.

## 2. Install SQL Server Express locally

1. Open https://www.microsoft.com/en-us/sql-server/sql-server-downloads
2. Download **SQL Server 2025 Express**. A supported existing SQL Server 2022 Express/Developer installation also works; there is no need to install a second instance if you already have one.
3. Run the installer as administrator. Choose **Custom** so you can explicitly select the instance and authentication settings. Download/extract installation media when prompted.
4. In SQL Server Installation Center, choose **New SQL Server standalone installation**.
5. Accept the licence if you agree; apply offered updates and resolve prerequisite failures.
6. Select **Database Engine Services**. Extra features such as Analysis Services, Machine Learning and optional Azure extensions are not needed for this app.
7. Choose **Named instance: SQLEXPRESS**. If it already exists, use it or choose another name and adjust the connection string. Do not overwrite or uninstall an existing instance.
8. Keep the default SQL Server service account. Set the Database Engine service startup type to **Automatic** if desired.
9. On Database Engine Configuration, choose **Windows authentication mode**.
10. Click **Add Current User** under SQL Server administrators. If setup runs under a different administrator account, also add the Windows account you normally use to run VS Code. You can see that account with `whoami`.
11. Complete installation. Restart Windows if requested.
12. Open Windows **Services** (`services.msc`) and verify **SQL Server (SQLEXPRESS)** is Running. Start it there if required; administrator permission may be needed.

You do not need Mixed Mode, an sa password, a cloud account or a firewall port opening. Keep this local development server private. A local connection normally uses Shared Memory; leave SQL Server Browser/network access disabled unless there is a separately justified need.

## 3. Install SSMS and test the instance

SSMS is a database management client, not the SQL Server engine itself:
https://learn.microsoft.com/en-us/ssms/install/install

Download/run its installer and install SQL Server Management Studio. The current installer uses Visual Studio Installer; installing SSMS does not require installing the full Visual Studio IDE.

Open SSMS and connect using:
- Server type: Database Engine
- Server name: `.\SQLEXPRESS`
- Authentication: Windows Authentication
- Encryption: Mandatory (or enabled)
- Trust server certificate: checked **for this local development instance only**

Use the same Windows user you added in SQL Server setup. Run:

```sql
SELECT @@SERVERNAME AS ServerName, SUSER_SNAME() AS WindowsLogin;
```

No password is required. Do not share screenshots containing personal account details.

## 4. Open the new project and set the connection

Extract this ZIP to a **new folder**, e.g. C:\Projects\carrybridge-local-sql, and open its contained carrybridge folder in VS Code.

Do not overwrite your own code changes. If applying the update to an existing modified checkout, compare the files first. The relevant change is backend/CarryBridge.Api/appsettings.Development.json; remove old Docker tasks only if they are no longer needed.

The development default is:
```text
Server=.\SQLEXPRESS;Database=CarryBridge;Integrated Security=True;Encrypt=True;TrustServerCertificate=True
```

**Important when upgrading from the previous ZIP:** user-secrets override appsettings files and are shared by this project's UserSecretsId even in a new extracted folder. Replace the old Docker connection string explicitly:

```powershell
dotnet user-secrets set "ConnectionStrings:Default" 'Server=.\SQLEXPRESS;Database=CarryBridge;Integrated Security=True;Encrypt=True;TrustServerCertificate=True' --project backend/CarryBridge.Api
dotnet dev-certs https --trust
```

Also remove/update an existing environment override named `ConnectionStrings__Default` if you previously set one. Do not print all user-secrets to troubleshoot: they can contain your Google secret.

For a different SQL installation:
| Installation | Server part |
|---|---|
| Named Express instance | `Server=.\SQLEXPRESS` |
| Default instance / service MSSQLSERVER | `Server=localhost` |
| Custom named instance | `Server=.\YourInstanceName` |
| Already installed LocalDB (different product) | `Server=(localdb)\MSSQLLocalDB` |

Use the actual instance name. The configured app will create the fresh CarryBridge database and Accounts table on first startup; do not manually create an empty Accounts table. Windows Authentication uses the API process's Windows user, not the person signing in with Google.

No existing Docker database is migrated by changing a connection string. If you already stored records in Docker, retain the old database/volume and take a backup before planning a restore or migration. This package removes only Docker setup files; it does not uninstall Docker, change Windows features, delete containers or delete databases.

## 5. Create Google sign-in credentials

You can skip this step initially to view the page; the Google button will clearly say it is not configured. No fake accounts are created.

1. Visit https://console.cloud.google.com/ and create/select your development project.
2. Open **Google Auth Platform** (or APIs & Services → OAuth consent screen, depending on the console layout).
3. Configure Branding with app name CarryBridge Dev, your support email and developer contact email.
4. Select External audience if using personal Google accounts. Keep it in Testing for local work and add your own Google email as a test user wherever the console offers that setting.
5. Request only `openid`, `email`, `profile` (the console may display the latter as userinfo.email and userinfo.profile). Do not enable/request Gmail API scopes. The server code requests only these basic identity scopes.
6. Create an OAuth client of type **Web application**.
7. Add this **exact authorised redirect URI**:

   `https://localhost:7243/signin-oidc`

8. JavaScript authorised origins are not needed for this server-side redirect flow. Do not enter a Vite port as a callback.
9. Copy the Client ID and Client Secret into .NET user-secrets:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "YOUR_CLIENT_ID.apps.googleusercontent.com" --project backend/CarryBridge.Api
dotnet user-secrets set "Authentication:Google:ClientSecret" "YOUR_CLIENT_SECRET" --project backend/CarryBridge.Api
```

Keep the client secret on the backend only. Do not add it to a `VITE_` variable, screenshots, source control or chat. Google configuration changes may take a short time to apply. Restart the API after changing secrets.


## 6. Build and run from VS Code

Make sure SQL Server (SQLEXPRESS) is running. In the project-root PowerShell terminal:

```powershell
cd frontend
npm.cmd ci
npm.cmd run build
cd ..
dotnet restore backend/CarryBridge.Api/CarryBridge.Api.csproj
dotnet build backend/CarryBridge.Api/CarryBridge.Api.csproj
dotnet run --project backend/CarryBridge.Api --launch-profile https
```

Open **https://localhost:7243**. The API serves React on the same HTTPS origin. No Docker command is needed. If Google isn't configured yet, you can see the page but the sign-in button stays disabled.

After Google sign-in, refresh SSMS → Databases → CarryBridge → Tables and inspect:

```sql
USE CarryBridge;
SELECT Id, Name, Email, CreatedAt, LastLoginAt FROM dbo.Accounts;
```

Do not share the results publicly. No Gmail inbox access is requested.

## 7. Editing and debugging

Keep the API running. In a second terminal:

```powershell
cd frontend
npm.cmd run watch
```

Refresh the browser after changes. This is build-watch rather than a Vite development server.

Stop the API before pressing F5 in VS Code, then use **Debug CarryBridge API**. Alternatively use `dotnet watch --project backend/CarryBridge.Api run --launch-profile https`. Terminal → Run Task includes SQL service status, frontend build/watch and API run/build tasks.

## 8. Tests and stopping

```powershell
dotnet test tests/CarryBridge.Tests/CarryBridge.Tests.csproj
```

These tests use test-only in-memory storage, not your SQL Server. Run scripts/smoke.ps1 if your machine's script policy permits it, and complete docs/TEST-CHECKLIST.md for real Google/SQL testing.

Ctrl+C stops the API and watch tasks. SQL Server is a Windows service and can remain running. If you stop SQL in Services, start it before running the API again. Stopping the service preserves data. Do not delete the database, uninstall SQL, or delete old Docker volumes merely to stop development.

## Troubleshooting

| Problem | Check |
|---|---|
| Still connects to localhost,14333 | Replace old user-secrets connection above; check environment override; restart API |
| Server not found / error 26 or 40 | SQL Server (SQLEXPRESS) service running; exact instance name; Shared Memory enabled in SQL Server Configuration Manager |
| Login failed / CREATE DATABASE permission denied | Same Windows user as added during setup; ask SQL administrator to grant appropriate development access; do not run the entire app elevated as a workaround |
| Cannot open CarryBridge database | Existing database may belong to another account; verify access in SSMS; do not drop it |
| Local certificate chain error | Local SQL: TrustServerCertificate=True; SSMS equivalent checkbox. Browser HTTPS: dotnet dev-certs https --trust |
| Default instance instead of SQLEXPRESS | Use Server=localhost and the SQL Server (MSSQLSERVER) service |
| Google redirect mismatch | Exact https://localhost:7243/signin-oidc, no trailing slash; restart after changing secrets |
| Home page missing | Build frontend before API startup |
| Schema change not applied | EnsureCreated is for fresh databases, not upgrades; use reviewed EF migrations for schema evolution |

If name resolution fails locally while Shared Memory is enabled, an explicit local-only server value `Server=lpc:.\SQLEXPRESS` can select that protocol. Do not open firewall ports or enable remote SQL access simply to fix a same-PC connection.

## Security and limitations

Read docs/PRIVACY-AND-SECURITY.md and VALIDATION.md. This is a local-development starter, not a GDPR-certified or production-ready service. Startup still blocks non-Development environments. Windows Authentication removes database-password handling but does not automatically create least-privilege access or establish GDPR compliance.

Google credentials stay in .NET user-secrets, which is not an encrypted vault. The local SQL certificate trust bypass is not for production. Existing dependency-advisory notes remain applicable unless re-audited.

React UI, authentication, versioned API routes, export and deletion are unchanged. EF's SQL Server provider supports both the old container and the new native instance, so no schema/entity rewrite is necessary. Future mobile authentication remains separate; see docs/API.md.

Sources:
- https://www.microsoft.com/en-us/sql-server/sql-server-downloads
- https://learn.microsoft.com/en-us/sql/database-engine/install-windows/install-sql-server-from-the-installation-wizard-setup
- https://learn.microsoft.com/en-us/ssms/install/install
- https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/logging-in-to-sql-server
