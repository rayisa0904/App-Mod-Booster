#!/bin/bash
# Deploy script for Expense Management System WITH GenAI resources
# This script deploys all resources including Azure OpenAI and AI Search for Chat UI

set -e

# =============================================
# Configuration - Update these values before running
# =============================================
RESOURCE_GROUP="rg-expensemgmt-demo"
LOCATION="uksouth"

# Get the current user's Azure AD Object ID and UPN
echo "Getting Azure AD information for current user..."
ADMIN_OBJECT_ID=$(az ad signed-in-user show --query id -o tsv)
ADMIN_LOGIN=$(az ad signed-in-user show --query userPrincipalName -o tsv)

echo "Admin Object ID: $ADMIN_OBJECT_ID"
echo "Admin Login: $ADMIN_LOGIN"

# =============================================
# Step 1: Create Resource Group
# =============================================
echo ""
echo "Step 1: Creating resource group..."
az group create --name $RESOURCE_GROUP --location $LOCATION

# =============================================
# Step 2: Deploy Infrastructure with GenAI (Bicep)
# =============================================
echo ""
echo "Step 2: Deploying infrastructure with GenAI resources..."
DEPLOYMENT_OUTPUT=$(az deployment group create \
  --resource-group $RESOURCE_GROUP \
  --template-file infra/main.bicep \
  --parameters adminObjectId=$ADMIN_OBJECT_ID adminLogin=$ADMIN_LOGIN deployGenAI=true \
  --query properties.outputs -o json)

# Extract deployment outputs
APP_SERVICE_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.appServiceName.value')
SQL_SERVER_FQDN=$(echo $DEPLOYMENT_OUTPUT | jq -r '.sqlServerFqdn.value')
SQL_SERVER_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.sqlServerName.value')
DATABASE_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.databaseName.value')
MANAGED_IDENTITY_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.managedIdentityName.value')
MANAGED_IDENTITY_CLIENT_ID=$(echo $DEPLOYMENT_OUTPUT | jq -r '.managedIdentityClientId.value')
APP_HOSTNAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.appServiceDefaultHostname.value')
OPENAI_ENDPOINT=$(echo $DEPLOYMENT_OUTPUT | jq -r '.openAIEndpoint.value')
OPENAI_MODEL_NAME=$(echo $DEPLOYMENT_OUTPUT | jq -r '.openAIModelName.value')
SEARCH_ENDPOINT=$(echo $DEPLOYMENT_OUTPUT | jq -r '.searchEndpoint.value')

echo "App Service Name: $APP_SERVICE_NAME"
echo "SQL Server FQDN: $SQL_SERVER_FQDN"
echo "Database Name: $DATABASE_NAME"
echo "Managed Identity: $MANAGED_IDENTITY_NAME"
echo "Managed Identity Client ID: $MANAGED_IDENTITY_CLIENT_ID"
echo "OpenAI Endpoint: $OPENAI_ENDPOINT"
echo "OpenAI Model: $OPENAI_MODEL_NAME"
echo "Search Endpoint: $SEARCH_ENDPOINT"

# =============================================
# Step 3: Configure App Service Settings
# =============================================
echo ""
echo "Step 3: Configuring App Service settings..."

# Build connection string for managed identity
CONNECTION_STRING="Server=tcp:${SQL_SERVER_FQDN},1433;Initial Catalog=${DATABASE_NAME};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;Authentication=Active Directory Managed Identity;User Id=${MANAGED_IDENTITY_CLIENT_ID};"

az webapp config connection-string set \
  --name $APP_SERVICE_NAME \
  --resource-group $RESOURCE_GROUP \
  --connection-string-type SQLAzure \
  --settings DefaultConnection="$CONNECTION_STRING"

# Configure all app settings including GenAI
az webapp config appsettings set \
  --name $APP_SERVICE_NAME \
  --resource-group $RESOURCE_GROUP \
  --settings \
    "AZURE_CLIENT_ID=$MANAGED_IDENTITY_CLIENT_ID" \
    "ManagedIdentityClientId=$MANAGED_IDENTITY_CLIENT_ID" \
    "OpenAI__Endpoint=$OPENAI_ENDPOINT" \
    "OpenAI__DeploymentName=$OPENAI_MODEL_NAME" \
    "Search__Endpoint=$SEARCH_ENDPOINT"

# =============================================
# Step 4: Wait for SQL Server to be ready
# =============================================
echo ""
echo "Step 4: Waiting 30 seconds for SQL Server to be fully ready..."
sleep 30

# =============================================
# Step 5: Add local IP to SQL firewall
# =============================================
echo ""
echo "Step 5: Adding local IP to SQL Server firewall..."
MY_IP=$(curl -s https://api.ipify.org)
echo "Your IP address: $MY_IP"

az sql server firewall-rule create \
  --resource-group $RESOURCE_GROUP \
  --server $SQL_SERVER_NAME \
  --name "LocalDevelopment" \
  --start-ip-address $MY_IP \
  --end-ip-address $MY_IP

# =============================================
# Step 6: Update Python scripts with server details
# =============================================
echo ""
echo "Step 6: Updating Python scripts with deployment values..."

# Update run-sql.py (cross-platform sed)
sed -i.bak "s/sql-expensemgmt-REPLACE_WITH_SUFFIX.database.windows.net/${SQL_SERVER_FQDN}/g" run-sql.py && rm -f run-sql.py.bak

# Update run-sql-dbrole.py
sed -i.bak "s/sql-expensemgmt-REPLACE_WITH_SUFFIX.database.windows.net/${SQL_SERVER_FQDN}/g" run-sql-dbrole.py && rm -f run-sql-dbrole.py.bak

# Update run-sql-stored-procs.py
sed -i.bak "s/sql-expensemgmt-REPLACE_WITH_SUFFIX.database.windows.net/${SQL_SERVER_FQDN}/g" run-sql-stored-procs.py && rm -f run-sql-stored-procs.py.bak

# Update script.sql with managed identity name
sed -i.bak "s/MANAGED-IDENTITY-NAME/${MANAGED_IDENTITY_NAME}/g" script.sql && rm -f script.sql.bak

# =============================================
# Step 7: Install Python dependencies and run schema import
# =============================================
echo ""
echo "Step 7: Installing Python dependencies..."
pip3 install --quiet pyodbc azure-identity

echo ""
echo "Step 8: Importing database schema..."
python3 run-sql.py

# =============================================
# Step 9: Configure database roles for managed identity
# =============================================
echo ""
echo "Step 9: Configuring database roles for managed identity..."
python3 run-sql-dbrole.py

# =============================================
# Step 10: Create stored procedures
# =============================================
echo ""
echo "Step 10: Creating stored procedures..."
python3 run-sql-stored-procs.py

# =============================================
# Step 11: Deploy application code
# =============================================
echo ""
echo "Step 11: Deploying application code..."

if [ -f "app.zip" ]; then
    az webapp deploy \
      --resource-group $RESOURCE_GROUP \
      --name $APP_SERVICE_NAME \
      --src-path ./app.zip
    echo "Application deployed successfully!"
else
    echo "WARNING: app.zip not found. Please build the application first:"
    echo "  cd src/ExpenseManagement"
    echo "  dotnet publish -c Release -o ./publish"
    echo "  cd publish && zip -r ../../../app.zip . && cd ../../.."
    echo ""
    echo "Then run: az webapp deploy --resource-group $RESOURCE_GROUP --name $APP_SERVICE_NAME --src-path ./app.zip"
fi

# =============================================
# Summary
# =============================================
echo ""
echo "============================================="
echo "Deployment Complete (with GenAI resources)!"
echo "============================================="
echo ""
echo "App Service URL: https://${APP_HOSTNAME}/Index"
echo "Chat UI URL: https://${APP_HOSTNAME}/Chat"
echo ""
echo "GenAI Resources:"
echo "  OpenAI Endpoint: $OPENAI_ENDPOINT"
echo "  OpenAI Model: $OPENAI_MODEL_NAME"
echo "  Search Endpoint: $SEARCH_ENDPOINT"
echo ""
echo "To view the application, navigate to the URL above."
echo "Note: Navigate to /Index as the root URL may not redirect automatically."
echo ""
echo "For local development, update appsettings.json with:"
echo "  \"Authentication=Active Directory Default\" instead of \"Active Directory Managed Identity\""
echo "  Then run: az login"
echo ""
