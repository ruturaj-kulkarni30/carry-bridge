targetScope = 'resourceGroup'
param sqlAdminId string
param sqlAdminLogin string
var region = resourceGroup().location
var suffix = uniqueString(resourceGroup().id)
resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: 'asp-carrybridge-dev'
  location: region
  kind: 'linux'
  sku: {
    name: 'F1'
    tier: 'Free'
  }
  properties: {
    reserved: true
  }
}
resource web 'Microsoft.Web/sites@2023-12-01' = {
  name: 'cb-dev-${suffix}'
  location: region
  kind: 'app,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: false
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
    }
  }
}
resource sql 'Microsoft.Sql/servers@2023-08-01' = {
  name: 'cb-sql-${suffix}'
  location: region
  properties: {
    version: '12.0'
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      principalType: 'User'
      login: sqlAdminLogin
      sid: sqlAdminId
      tenantId: tenant().tenantId
      azureADOnlyAuthentication: true
    }
  }
}
resource db 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sql
  name: 'CarryBridgeDev'
  location: region
  sku: {
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    capacity: 2
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    autoPauseDelay: 60
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368
    requestedBackupStorageRedundancy: 'Local'
  }
}
output appHost string = web.properties.defaultHostName
output appPrincipal string = web.identity.principalId
output sqlHost string = sql.properties.fullyQualifiedDomainName
output database string = db.name
