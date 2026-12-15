# CarryBridge dev infrastructure

Choose ONE runner, GitHub Actions or Azure Pipelines. Extract at the repo root, preserving .github. Existing CI stays unchanged. Use a dedicated empty resource group. Verify your Azure subscription, F1 Linux quota, .NET 10 runtime and SQL free offer in your chosen region first. The template does not retry on a paid SKU. Free offers have limits; set a budget and inspect billing after deployment. No deployment is atomic: inspect partial resources on failure.

## One-time bootstrap
In Azure Portal create rg-carrybridge-dev in the intended region (e.g. Poland Central). The template uses the group's location. Register Microsoft.Web and Microsoft.Sql under Subscription > Resource providers if missing. Identify an Entra user in the same tenant to administer the database: SQL_ADMIN_ID = user object ID, SQL_ADMIN_LOGIN = user principal name. Do not use a password or a client ID here.

## GitHub
1. Microsoft Entra ID > App registrations > New registration > CarryBridge Dev Infra, single tenant, no redirect. Record application/client ID and directory/tenant ID.
2. Certificates & secrets > Federated credentials > Add credential > GitHub Actions deploying Azure resources. Enter the actual repository owner and repo (ruturaj-kulkarni30 / carry-bridge if unchanged), Branch, main. Audience api://AzureADTokenExchange. No client secret.
3. Resource group > Access control (IAM) > Add role assignment > Contributor > User, group or service principal > select that application. Scope only this dedicated dev group. Protect main and restrict write access: workflows on this branch can use the identity. Never grant subscription Owner.
4. GitHub repo > Settings > Secrets and variables > Actions > Variables: add AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID, SQL_ADMIN_ID and SQL_ADMIN_LOGIN. The admin login may appear in Azure deployment history. Use a private repo.
5. Commit and push to main. Actions > CarryBridge Azure infrastructure > Run workflow > main > preview. Review the four resources and scope. On the same commit, rerun with apply and CREATE-DEV. The second what-if is informative, not an interactive pause. Only run trusted reviewed code.

## Azure DevOps alternative
Create a workload-identity-federated Azure Resource Manager service connection named sc-carrybridge-dev scoped to the same group, Contributor only there. Authorize only the selected pipeline. Pipelines > New pipeline > existing YAML > /azure-infra.yml. Set SQL_ADMIN_ID and SQL_ADMIN_LOGIN as pipeline variables. Run manually on main: preview, then apply with confirmation CREATE-DEV. Do not operate both pipelines against the same group.

## After apply
Inspect the outputs and check SQL free-limit settings in Azure. The logical server has a public endpoint but this template opens no firewall rules. Do not enable all Azure services. Before app release, allow the required app outbound addresses and approved migration source only, create a database user for the web identity with limited data permissions, and apply reviewed schema migrations separately. Register https://<appHost>/signin-oidc with Google. Configure Authentication__Google__ClientId, Authentication__Google__ClientSecret securely in App Service and ConnectionStrings__Default with managed identity. Do not commit credentials. Fix the local-only startup guard, review session key persistence and privacy controls before deploying app code. No application deployment, migration, monitoring, vault, budget or production resources are included.
