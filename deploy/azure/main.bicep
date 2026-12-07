// Testsystem auf Azure (ADR 0008, ADR 0013). Stufe 1: fast gratis, Stufe 2: ab Hintergrunddiensten.
// Bereitstellung in eine bestehende Ressourcengruppe in Switzerland North:
//   az deployment group create -g <gruppe> -f deploy/azure/main.bicep -p deploy/azure/test.bicepparam
targetScope = 'resourceGroup'

@description('Kurzname der Umgebung, Teil aller Ressourcennamen (z. B. «test»).')
@minLength(2)
@maxLength(8)
param umgebung string = 'test'

@description('Kostenstufe nach ADR 0013: 1 = F1 und SQL-Gratisangebot, 2 = B1 und SQL Basic.')
@allowed([1, 2])
param stufe int = 1

@description('Region der Ressourcen (Entscheid 14).')
param standort string = 'switzerlandnorth'

@description('Region der Static Web App; Static Web Apps gibt es nicht in Switzerland North.')
param standortWeb string = 'westeurope'

@description('Anmeldename der Entra-ID-Gruppe oder -Person, die Administrator der SQL-Datenbank ist.')
param sqlAdminName string

@description('Objekt-ID dieser Entra-ID-Gruppe bzw. -Person.')
param sqlAdminObjektId string

@description('E-Mail-Adressen für die Budget-Warnung; leer = keine Budget-Warnung anlegen.')
param budgetEmpfaenger array = []

@description('Erster Tag des Monats, ab dem das Budget gilt (yyyy-MM-01).')
param budgetStart string = utcNow('yyyy-MM-01')

var praefix = 'swr-${umgebung}'
var eindeutig = uniqueString(resourceGroup().id)
var istStufe2 = stufe == 2
var tags = {
  anwendung: 'swiftwater-rescue'
  umgebung: umgebung
  kostenstufe: string(stufe)
}

// ---------- Protokoll ----------
resource protokollArbeitsbereich 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${praefix}-log'
  location: standort
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: 1 }
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${praefix}-ai'
  location: standort
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: protokollArbeitsbereich.id
  }
}

// ---------- API (App Service, Linux) ----------
resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: '${praefix}-plan'
  location: standort
  tags: tags
  kind: 'linux'
  sku: { name: istStufe2 ? 'B1' : 'F1' }
  properties: { reserved: true }
}

resource api 'Microsoft.Web/sites@2024-04-01' = {
  name: '${praefix}-api-${eindeutig}'
  location: standort
  tags: tags
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: istStufe2 // F1 kennt kein «Always On»
      webSocketsEnabled: true // SignalR (ADR 0007)
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      healthCheckPath: '/api/health'
      cors: {
        allowedOrigins: [ 'https://${web.properties.defaultHostname}' ]
        supportCredentials: false
      }
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Test' }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
        { name: 'Cors__Urspruenge__0', value: 'https://${web.properties.defaultHostname}' }
        { name: 'Identitaet__WebAdresse', value: 'https://${web.properties.defaultHostname}' }
        // Client-Adresse aus X-Forwarded-For, sonst teilen sich alle die Bremse je IP-Adresse (ADR 0016).
        { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
        { name: 'Ablage__BlobEndpunkt', value: speicher.properties.primaryEndpoints.blob }
      ]
      connectionStrings: [
        {
          name: 'System'
          type: 'SQLAzure'
          // Anmeldung mit der verwalteten Identität der App, ohne Passwort
          connectionString: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${sqlDatenbank.name};Authentication=Active Directory Managed Identity;Encrypt=True;'
        }
      ]
    }
  }
}

// ---------- Weboberfläche (Static Web Apps) ----------
resource web 'Microsoft.Web/staticSites@2024-04-01' = {
  name: '${praefix}-web'
  location: standortWeb
  tags: tags
  sku: { name: 'Free', tier: 'Free' }
  properties: {
    // Bereitstellung aus GitHub Actions mit Token, nicht über die GitHub-Verknüpfung von Azure
    provider: 'None'
  }
}

// ---------- Datenbank (Azure SQL, nur Entra-ID-Anmeldung) ----------
resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${praefix}-sql-${eindeutig}'
  location: standort
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: sqlAdminName
      sid: sqlAdminObjektId
      tenantId: subscription().tenantId
      principalType: 'Group'
    }
  }
}

// Zugriff nur aus Azure-Diensten (App Service); eigene Adressen bei Bedarf im Portal ergänzen.
resource sqlFirewallAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource sqlDatenbank 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'swiftwater'
  location: standort
  tags: tags
  sku: istStufe2
    ? { name: 'Basic', tier: 'Basic', capacity: 5 }
    : { name: 'GP_S_Gen5_1', tier: 'GeneralPurpose', family: 'Gen5', capacity: 1 }
  properties: istStufe2
    ? {
        maxSizeBytes: 2147483648
      }
    : {
        // Gratisangebot: pausiert bis Monatsende statt kostenpflichtig weiterzulaufen (ADR 0013)
        useFreeLimit: true
        freeLimitExhaustionBehavior: 'AutoPause'
        autoPauseDelay: 60
        minCapacity: json('0.5')
        maxSizeBytes: 34359738368
      }
}

// ---------- Dateien (Blob Storage) ----------
resource speicher 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: take('swr${umgebung}${eindeutig}', 24)
  location: standort
  tags: tags
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    supportsHttpsTrafficOnly: true
    accessTier: 'Hot'
  }
}

resource blobDienst 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: speicher
  name: 'default'
}

resource dateienContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobDienst
  name: 'dateien'
  properties: { publicAccess: 'None' }
}

// Die API liest und schreibt Dateien mit ihrer verwalteten Identität (Rolle «Storage Blob Data Contributor»).
var rolleBlobDatenMitwirkender = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource apiDarfBlobs 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: speicher
  name: guid(speicher.id, api.id, rolleBlobDatenMitwirkender)
  properties: {
    principalId: api.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolleBlobDatenMitwirkender)
  }
}

// ---------- Budget-Warnung (ADR 0013: 10 CHF in Stufe 1, 30 CHF in Stufe 2) ----------
resource budget 'Microsoft.Consumption/budgets@2023-11-01' = if (!empty(budgetEmpfaenger)) {
  name: '${praefix}-budget'
  properties: {
    category: 'Cost'
    amount: istStufe2 ? 30 : 10
    timeGrain: 'Monthly'
    timePeriod: { startDate: budgetStart }
    notifications: {
      tatsaechlich80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: budgetEmpfaenger
      }
      prognose100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Forecasted'
        contactEmails: budgetEmpfaenger
      }
    }
  }
}

output apiName string = api.name
output apiAdresse string = 'https://${api.properties.defaultHostName}'
output webName string = web.name
output webAdresse string = 'https://${web.properties.defaultHostname}'
output sqlServer string = sqlServer.properties.fullyQualifiedDomainName
output sqlDatenbank string = sqlDatenbank.name
output apiIdentitaet string = api.identity.principalId
