# Azure deployment guide (App Service, free tier)

## 1. Create the App Service (Azure Portal)
1. **Create a resource → Web App**.
2. Resource group: new → `rg-eventhub`. Name: something unique, e.g. `eventhub-<yourname>`.
3. Publish: **Code** · Runtime stack: **.NET 8 (LTS)** · OS: **Linux** · Region: any (try *Central India* / *South India*; if F1 is unavailable pick another region).
4. Pricing plan: **Free F1**.
5. Review + create.

## 2. Application settings  (Web App → Settings → Environment variables → App settings)
| Name | Value |
|---|---|
| `Jwt__Key` | a long random string, 32+ chars (e.g. generate with `openssl rand -hex 32`) |
| `DatabaseProvider` | `Sqlite` (quick path) or `SqlServer` (Azure SQL) |
| `ConnectionStrings__Default` | Sqlite: `Data Source=/home/eventhub.db` · Azure SQL: see below |
| `SeedDemoData` | `true` (creates the demo admin/organiser/participant + sample events) |

> `/home` is persistent storage on App Service Linux, so the SQLite file survives restarts.

### Optional: Azure SQL instead of SQLite (better for marks – "Azure SQL / Database")
1. Create resource → **SQL Database** (use the *free offer* if shown, else Basic/serverless). Create a new SQL server with SQL authentication.
2. SQL server → **Networking** → enable **Allow Azure services and resources to access this server**; add your own client IP if you want to connect with SSMS.
3. Set `DatabaseProvider=SqlServer` and `ConnectionStrings__Default=Server=tcp:<server>.database.windows.net,1433;Initial Catalog=<db>;User ID=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;`
4. Tables are created automatically on first start (`EnsureCreated`).

## 3. Connect GitHub Actions
1. Web App → Settings → Configuration → General settings → **SCM Basic Auth Publishing Credentials = On** → Save.
2. Web App → **Overview → Download publish profile** (a `.PublishSettings` file).
3. GitHub repo → Settings → Secrets and variables → Actions → **New repository secret** → name `AZURE_WEBAPP_PUBLISH_PROFILE`, paste the whole file contents.
4. Edit `.github/workflows/deploy-azure.yml` → set `AZURE_WEBAPP_NAME` to your Web App name.
5. Push to `main` → the **Deploy to Azure App Service** workflow builds, tests and deploys.

## 4. Verify
* `https://<app>.azurewebsites.net/` – the UI
* `https://<app>.azurewebsites.net/swagger` – API docs
* `https://<app>.azurewebsites.net/health` – health endpoint → `Healthy`
* Web App → **Log stream** if something fails (missing `Jwt__Key` is the most common cause).

## 5. Screenshots to capture for submission
1. Azure resource group with the Web App (and SQL DB if used)
2. Web App Overview page showing the URL and *Running* status
3. Application settings page (hide the values!)
4. GitHub Actions run – green CI and green deploy
5. Live site: login, event list, booking, dashboard
6. `/swagger` and `/health` pages
