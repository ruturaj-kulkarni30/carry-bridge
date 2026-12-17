# CarryBridge | First Azure dev release

This patch targets the existing Linux F1 site cb-dev-jeaij7ywh7exw in rg-carrybridge-dev. It does not create resources, change tiers or deploy on push. Use test users and synthetic data only. Review PRIVACY-AND-SECURITY.md before any public launch. The original README describes local development.

1. Extract at the repo root, next to CarryBridge.sln. Merge folders including .github; review git diff and git status. No frontend or local settings changes are required.
2. Portal > App Service > Overview: copy Default domain (HOST, no scheme or slash). Check HTTPS Only is on, Linux .NET 10, and Identity > System assigned is On. This version supports only the Azure default domain. Keep App Service Authentication disabled; the app handles Google.
3. App Service > Properties: copy the current outbound IPv4 addresses (not inbound). SQL logical server cb-sql-jeaij7ywh7exw > Networking: selected networks, add one firewall rule per outbound IP, start=end, plus your current client IP for SSMS. Save. Do not allow all Azure services. Recheck if the plan or outbound addresses change. These addresses can be shared; SQL still requires Entra credentials.
4. SSMS > Microsoft Entra MFA as the configured SQL admin > cb-sql-jeaij7ywh7exw.database.windows.net > CarryBridgeDev. Review and execute infra/bootstrap-dev.sql on this new database. Expect Accounts, Trips, Bookings and BookingMessages. Compare the returned object ID with the app's managed identity principal ID. Stop if different. No SQL password, owner role or runtime DDL needed. Existing broad role memberships are not removed. Local data is not transferred. Remove the laptop firewall rule after setup. Future schema changes need separate reviewed migrations.
5. Google Cloud > Google Auth Platform > Clients > existing Web application > Authorized redirect URIs: add https://HOST/signin-oidc (replace HOST, no trailing slash). Leave local URIs intact. This is server-side OIDC, not a JavaScript origin. Keep the consent screen in Testing with approved testers for this dev site; use a separate client/project if the existing project is public.
6. App Service > Settings > Environment variables > App settings (NOT Connection strings). Add each name/value below individually. Replace placeholders with that Google client's values in the portal only. Do not commit credentials. Save/apply and restart. Remove any conflicting Development overrides. Leave build automation off: the ZIP is prebuilt.

| App setting | Value |
|---|---|
| ASPNETCORE_ENVIRONMENT | Production |
| DOTNET_ENVIRONMENT | Production |
| Authentication__Google__ClientId | <Google web client ID> |
| Authentication__Google__ClientSecret | <Google web client secret> |
| ConnectionStrings__Default | Server=tcp:cb-sql-jeaij7ywh7exw.database.windows.net,1433;Database=CarryBridgeDev;Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;Connect Timeout=90;ConnectRetryCount=3;ConnectRetryInterval=10; |

7. Commit the five changed/new files and merge to main. Existing GitHub Actions variables AZURE_CLIENT_ID, AZURE_TENANT_ID and AZURE_SUBSCRIPTION_ID are reused. The identity needs web deployment and configuration read rights on this target. No new secret or publish profile. GitHub Actions > CarryBridge Deploy Azure Dev > Run workflow > main. The workflow reuses CI to build/test the selected commit and deploys its artifact. Do not rerun infrastructure for application releases.
8. Check the URL in the job summary. The check verifies the revision, Google setting presence and React HTML, not SQL access or Google credentials. Sign in, create a test trip, refresh, then sign out. Verify persistence after sign-in. SQL can take time to resume; retry once. If blocked, check SQL firewall and database principal. For redirect_uri_mismatch compare the exact Google redirect URI. For startup failures see App Service Log stream; never share secrets or auth codes. If the check fails after publishing, code may already be live; stop the app if needed. To roll back, revert the problematic changes via a reviewed commit on main and run Deploy again. Database changes are separate.
