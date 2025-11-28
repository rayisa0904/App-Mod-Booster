// Main Bicep Template
// Orchestrates deployment of all Azure resources for Expense Management System

@description('Location for resources')
param location string = 'uksouth'

@description('Azure AD Admin Object ID for SQL Server')
param adminObjectId string

@description('Azure AD Admin Login (User Principal Name) for SQL Server')
param adminLogin string

@description('Whether to deploy GenAI resources for Chat UI')
param deployGenAI bool = false

// Unique suffix for all resources
var nameSuffix = uniqueString(resourceGroup().id)

// Deploy App Service and Managed Identity
module appService 'app-service.bicep' = {
  name: 'appServiceDeployment'
  params: {
    location: location
    nameSuffix: nameSuffix
    deployGenAI: deployGenAI
  }
}

// Deploy Azure SQL Database
module azureSql 'azure-sql.bicep' = {
  name: 'azureSqlDeployment'
  params: {
    location: location
    nameSuffix: nameSuffix
    adminObjectId: adminObjectId
    adminLogin: adminLogin
    managedIdentityPrincipalId: appService.outputs.managedIdentityPrincipalId
  }
}

// Deploy GenAI resources conditionally
module genai 'genai.bicep' = if (deployGenAI) {
  name: 'genaiDeployment'
  params: {
    openAILocation: 'swedencentral'
    searchLocation: location
    nameSuffix: nameSuffix
    managedIdentityPrincipalId: appService.outputs.managedIdentityPrincipalId
  }
}

// Outputs
output appServiceName string = appService.outputs.appServiceName
output appServiceDefaultHostname string = appService.outputs.appServiceDefaultHostname
output managedIdentityName string = appService.outputs.managedIdentityName
output managedIdentityClientId string = appService.outputs.managedIdentityClientId
output managedIdentityPrincipalId string = appService.outputs.managedIdentityPrincipalId
output managedIdentityResourceId string = appService.outputs.managedIdentityResourceId
output sqlServerName string = azureSql.outputs.sqlServerName
output sqlServerFqdn string = azureSql.outputs.sqlServerFqdn
output databaseName string = azureSql.outputs.databaseName
output connectionString string = azureSql.outputs.connectionString

// GenAI outputs (conditional with null-safe operators)
output openAIEndpoint string = deployGenAI ? genai.outputs.openAIEndpoint : ''
output openAIModelName string = deployGenAI ? genai.outputs.openAIModelName : ''
output openAIName string = deployGenAI ? genai.outputs.openAIName : ''
output searchEndpoint string = deployGenAI ? genai.outputs.searchEndpoint : ''
output searchName string = deployGenAI ? genai.outputs.searchName : ''
