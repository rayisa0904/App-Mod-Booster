# Azure Services Architecture Diagram

This diagram shows the Azure services created by the deployment scripts and how they connect to each other.

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│                              Azure Resource Group                                 │
│                           (rg-expensemgmt-demo)                                  │
├─────────────────────────────────────────────────────────────────────────────────┤
│                                                                                   │
│   ┌─────────────────────────────────────────────────────────────────────────┐   │
│   │                    User Assigned Managed Identity                         │   │
│   │                    (mid-appmodassist-xxxxx)                              │   │
│   │                                                                           │   │
│   │    Used for authentication between all Azure services                     │   │
│   └────────────────────────────┬─────────────────────────────────────────────┘   │
│                                │                                                   │
│            ┌───────────────────┼───────────────────┐                              │
│            │                   │                   │                              │
│            ▼                   ▼                   ▼                              │
│   ┌────────────────┐  ┌────────────────┐  ┌────────────────┐                     │
│   │   App Service   │  │   Azure SQL    │  │  Azure OpenAI  │ ◄── Optional       │
│   │   (UKSOUTH)     │  │   Database     │  │ (SwedenCentral)│     (GenAI)        │
│   │                 │  │   (UKSOUTH)    │  │                │                     │
│   │  ┌───────────┐  │  │  ┌──────────┐  │  │  ┌──────────┐  │                     │
│   │  │ ASP.NET   │  │  │  │Northwind │  │  │  │  GPT-4o  │  │                     │
│   │  │ Razor     │  │  │  │ Database │  │  │  │  Model   │  │                     │
│   │  │ Pages     │  │  │  └──────────┘  │  │  └──────────┘  │                     │
│   │  │ (.NET 8)  │  │  │               │  │                │                     │
│   │  └───────────┘  │  │  Stored       │  └────────────────┘                     │
│   │                 │  │  Procedures   │          │                              │
│   │  ┌───────────┐  │  │               │          │                              │
│   │  │ Chat UI   │──┼──┼───────────────┼──────────┘                              │
│   │  └───────────┘  │  │               │                                         │
│   │        │        │  └───────────────┘                                         │
│   │        │        │          ▲                                                 │
│   │  ┌───────────┐  │          │                                                 │
│   │  │ REST API  │──┼──────────┘                    ┌────────────────┐           │
│   │  │ Endpoints │  │                               │ Azure AI Search│ ◄── Optional
│   │  └───────────┘  │                               │   (UKSOUTH)    │     (GenAI)
│   │                 │                               │                │           │
│   └────────────────┘                               │   RAG Pattern  │           │
│            │                                        └────────────────┘           │
│            │                                                                      │
└────────────┼──────────────────────────────────────────────────────────────────────┘
             │
             ▼
    ┌────────────────┐
    │    End Users    │
    │                 │
    │  - Employees    │
    │  - Managers     │
    └────────────────┘
```

## Service Connections

| From | To | Authentication | Purpose |
|------|-----|----------------|---------|
| App Service | Azure SQL | Managed Identity | Database operations via stored procedures |
| App Service | Azure OpenAI | Managed Identity | Chat AI responses with function calling |
| App Service | AI Search | Managed Identity | RAG pattern for contextual responses |
| End Users | App Service | HTTPS | Web application access |

## Deployment Options

### deploy.sh (Basic Deployment)
- App Service with Managed Identity
- Azure SQL Database with Northwind schema
- No GenAI resources (Chat returns placeholder message)

### deploy-with-chat.sh (Full Deployment)
- All basic deployment resources
- Azure OpenAI with GPT-4o model
- Azure AI Search for RAG
- Full chat functionality with function calling

## URLs After Deployment

| Resource | URL Pattern |
|----------|-------------|
| Web Application | `https://app-expensemgmt-xxxxx.azurewebsites.net/Index` |
| Chat UI | `https://app-expensemgmt-xxxxx.azurewebsites.net/Chat` |
| Swagger API Docs | `https://app-expensemgmt-xxxxx.azurewebsites.net/swagger` |

## Resource Naming Convention

All resources use lowercase names with a unique suffix generated from the resource group ID:
- `app-expensemgmt-{suffix}` - App Service
- `asp-expensemgmt-{suffix}` - App Service Plan
- `mid-appmodassist-{suffix}` - Managed Identity
- `sql-expensemgmt-{suffix}` - SQL Server
- `aoai-expensemgmt-{suffix}` - Azure OpenAI (optional)
- `search-expensemgmt-{suffix}` - AI Search (optional)
