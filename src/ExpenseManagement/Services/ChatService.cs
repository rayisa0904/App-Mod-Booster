using Azure;
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using OpenAI.Chat;
using System.Text.Json;
using ChatMessageModel = ExpenseManagement.Models.ChatMessage;
using ChatResponseModel = ExpenseManagement.Models.ChatResponse;

namespace ExpenseManagement.Services;

public interface IChatService
{
    Task<ChatResponseModel> SendMessageAsync(string message, List<ChatMessageModel>? history = null);
    bool IsConfigured { get; }
}

public class ChatService : IChatService
{
    private readonly IConfiguration _configuration;
    private readonly IExpenseService _expenseService;
    private readonly ILogger<ChatService> _logger;
    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public bool IsConfigured => _client != null && !string.IsNullOrEmpty(_deploymentName);

    public ChatService(IConfiguration configuration, IExpenseService expenseService, ILogger<ChatService> logger)
    {
        _configuration = configuration;
        _expenseService = expenseService;
        _logger = logger;

        var endpoint = configuration["OpenAI:Endpoint"];
        _deploymentName = configuration["OpenAI:DeploymentName"];

        if (!string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(_deploymentName))
        {
            try
            {
                var managedIdentityClientId = configuration["ManagedIdentityClientId"];
                TokenCredential credential;

                if (!string.IsNullOrEmpty(managedIdentityClientId))
                {
                    _logger.LogInformation("Using ManagedIdentityCredential with client ID: {ClientId}", managedIdentityClientId);
                    credential = new ManagedIdentityCredential(managedIdentityClientId);
                }
                else
                {
                    _logger.LogInformation("Using DefaultAzureCredential");
                    credential = new DefaultAzureCredential();
                }

                _client = new AzureOpenAIClient(new Uri(endpoint), credential);
                _logger.LogInformation("Azure OpenAI client configured successfully with endpoint: {Endpoint}", endpoint);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize Azure OpenAI client");
            }
        }
        else
        {
            _logger.LogWarning("Azure OpenAI not configured. Chat will return dummy responses.");
        }
    }

    public async Task<ChatResponseModel> SendMessageAsync(string message, List<ChatMessageModel>? history = null)
    {
        if (!IsConfigured)
        {
            return new ChatResponseModel
            {
                Success = true,
                Message = "**GenAI services are not deployed.**\n\n" +
                          "To enable AI-powered chat, please run the `deploy-with-chat.sh` script which will deploy:\n" +
                          "- Azure OpenAI with GPT-4o model\n" +
                          "- Azure AI Search for RAG capabilities\n\n" +
                          "Once deployed, you'll be able to:\n" +
                          "- Ask questions about expenses in natural language\n" +
                          "- Get summaries and analytics\n" +
                          "- Create and manage expenses through conversation"
            };
        }

        try
        {
            var chatClient = _client!.GetChatClient(_deploymentName);

            // Define function tools for expense operations
            var tools = new List<ChatTool>
            {
                ChatTool.CreateFunctionTool(
                    "get_expenses",
                    "Retrieves a list of expenses from the database. Can filter by status, category, or user.",
                    BinaryData.FromObjectAsJson(new
                    {
                        type = "object",
                        properties = new
                        {
                            status_filter = new { type = "string", description = "Filter by status: Draft, Submitted, Approved, Rejected" },
                            category_filter = new { type = "string", description = "Filter by category: Travel, Meals, Supplies, Accommodation, Other" }
                        }
                    })
                ),
                ChatTool.CreateFunctionTool(
                    "get_dashboard_stats",
                    "Gets dashboard statistics including total expenses, pending approvals, approved amount, and approved count.",
                    BinaryData.FromObjectAsJson(new { type = "object", properties = new { } })
                ),
                ChatTool.CreateFunctionTool(
                    "get_pending_expenses",
                    "Gets all expenses that are pending approval (submitted status).",
                    BinaryData.FromObjectAsJson(new { type = "object", properties = new { } })
                ),
                ChatTool.CreateFunctionTool(
                    "create_expense",
                    "Creates a new expense. Requires user ID, category, amount, date, and optional description.",
                    BinaryData.FromObjectAsJson(new
                    {
                        type = "object",
                        properties = new
                        {
                            user_id = new { type = "integer", description = "The ID of the user creating the expense" },
                            category = new { type = "string", description = "Category: Travel, Meals, Supplies, Accommodation, Other" },
                            amount = new { type = "number", description = "Amount in GBP (e.g., 25.40)" },
                            date = new { type = "string", description = "Expense date in YYYY-MM-DD format" },
                            description = new { type = "string", description = "Description of the expense" }
                        },
                        required = new[] { "user_id", "category", "amount", "date" }
                    })
                ),
                ChatTool.CreateFunctionTool(
                    "approve_expense",
                    "Approves a submitted expense. Requires expense ID and reviewer ID.",
                    BinaryData.FromObjectAsJson(new
                    {
                        type = "object",
                        properties = new
                        {
                            expense_id = new { type = "integer", description = "The ID of the expense to approve" },
                            reviewer_id = new { type = "integer", description = "The ID of the manager approving the expense" }
                        },
                        required = new[] { "expense_id", "reviewer_id" }
                    })
                ),
                ChatTool.CreateFunctionTool(
                    "get_categories",
                    "Gets all available expense categories.",
                    BinaryData.FromObjectAsJson(new { type = "object", properties = new { } })
                ),
                ChatTool.CreateFunctionTool(
                    "get_users",
                    "Gets all users in the system.",
                    BinaryData.FromObjectAsJson(new { type = "object", properties = new { } })
                )
            };

            // Build conversation messages
            var messages = new List<OpenAI.Chat.ChatMessage>
            {
                new SystemChatMessage(
                    "You are an AI assistant for the Expense Management System. " +
                    "You help users manage expenses, view reports, and understand their expense data. " +
                    "You have access to functions to query and manage expense data. " +
                    "When listing data, format it nicely with markdown. " +
                    "Available categories: Travel, Meals, Supplies, Accommodation, Other. " +
                    "Available statuses: Draft, Submitted, Approved, Rejected. " +
                    "Currency is GBP (British Pounds).")
            };

            // Add conversation history
            if (history != null)
            {
                foreach (var msg in history)
                {
                    if (msg.Role == "user")
                        messages.Add(new UserChatMessage(msg.Content));
                    else if (msg.Role == "assistant")
                        messages.Add(new AssistantChatMessage(msg.Content));
                }
            }

            messages.Add(new UserChatMessage(message));

            var options = new ChatCompletionOptions();
            foreach (var tool in tools)
            {
                options.Tools.Add(tool);
            }

            // Function calling loop
            var maxIterations = 5;
            var iteration = 0;

            while (iteration < maxIterations)
            {
                iteration++;
                var completion = await chatClient.CompleteChatAsync(messages, options);

                if (completion.Value.FinishReason == ChatFinishReason.ToolCalls)
                {
                    var assistantMessage = new AssistantChatMessage(completion.Value);
                    messages.Add(assistantMessage);

                    foreach (var toolCall in completion.Value.ToolCalls)
                    {
                        var result = await ExecuteFunctionAsync(toolCall.FunctionName, toolCall.FunctionArguments.ToString());
                        messages.Add(new ToolChatMessage(toolCall.Id, result));
                    }
                }
                else
                {
                    return new ChatResponseModel
                    {
                        Success = true,
                        Message = completion.Value.Content[0].Text
                    };
                }
            }

            return new ChatResponseModel
            {
                Success = false,
                Error = "Maximum function call iterations reached."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing chat message");
            return new ChatResponseModel
            {
                Success = false,
                Error = $"Error: {ex.Message}"
            };
        }
    }

    private async Task<string> ExecuteFunctionAsync(string functionName, string arguments)
    {
        try
        {
            var args = JsonDocument.Parse(arguments).RootElement;

            switch (functionName)
            {
                case "get_expenses":
                    var statusFilter = args.TryGetProperty("status_filter", out var sf) ? sf.GetString() : null;
                    var categoryFilter = args.TryGetProperty("category_filter", out var cf) ? cf.GetString() : null;
                    var expenses = await _expenseService.GetExpensesAsync(statusFilter, categoryFilter);
                    return JsonSerializer.Serialize(expenses.Select(e => new
                    {
                        e.ExpenseId,
                        e.UserName,
                        e.CategoryName,
                        Amount = $"£{e.AmountGBP:F2}",
                        e.StatusName,
                        Date = e.ExpenseDate.ToString("dd MMM yyyy"),
                        e.Description
                    }));

                case "get_dashboard_stats":
                    var stats = await _expenseService.GetDashboardStatsAsync();
                    return JsonSerializer.Serialize(new
                    {
                        stats.TotalExpenses,
                        stats.PendingApprovals,
                        ApprovedAmount = $"£{stats.ApprovedAmount:F2}",
                        stats.ApprovedCount
                    });

                case "get_pending_expenses":
                    var pending = await _expenseService.GetPendingExpensesAsync();
                    return JsonSerializer.Serialize(pending.Select(e => new
                    {
                        e.ExpenseId,
                        e.UserName,
                        e.CategoryName,
                        Amount = $"£{e.AmountGBP:F2}",
                        Date = e.ExpenseDate.ToString("dd MMM yyyy"),
                        e.Description
                    }));

                case "create_expense":
                    var userId = args.GetProperty("user_id").GetInt32();
                    var category = args.GetProperty("category").GetString();
                    var amount = args.GetProperty("amount").GetDecimal();
                    var dateStr = args.GetProperty("date").GetString();
                    var description = args.TryGetProperty("description", out var desc) ? desc.GetString() : null;

                    var categories = await _expenseService.GetCategoriesAsync();
                    var categoryMatch = categories.FirstOrDefault(c => c.CategoryName.Equals(category, StringComparison.OrdinalIgnoreCase));
                    if (categoryMatch == null)
                        return JsonSerializer.Serialize(new { error = $"Category '{category}' not found" });

                    var amountMinor = (int)(amount * 100);
                    var expenseDate = DateTime.Parse(dateStr!);
                    var newExpenseId = await _expenseService.CreateExpenseAsync(userId, categoryMatch.CategoryId, amountMinor, expenseDate, description);
                    return JsonSerializer.Serialize(new { success = true, expense_id = newExpenseId, message = $"Created expense #{newExpenseId}" });

                case "approve_expense":
                    var expenseIdToApprove = args.GetProperty("expense_id").GetInt32();
                    var reviewerId = args.GetProperty("reviewer_id").GetInt32();
                    await _expenseService.ApproveExpenseAsync(expenseIdToApprove, reviewerId);
                    return JsonSerializer.Serialize(new { success = true, message = $"Expense #{expenseIdToApprove} approved" });

                case "get_categories":
                    var cats = await _expenseService.GetCategoriesAsync();
                    return JsonSerializer.Serialize(cats.Select(c => c.CategoryName));

                case "get_users":
                    var users = await _expenseService.GetUsersAsync();
                    return JsonSerializer.Serialize(users.Select(u => new { u.UserId, u.UserName, u.RoleName }));

                default:
                    return JsonSerializer.Serialize(new { error = $"Unknown function: {functionName}" });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing function {FunctionName}", functionName);
            return JsonSerializer.Serialize(new { error = ex.Message });
        }
    }
}
