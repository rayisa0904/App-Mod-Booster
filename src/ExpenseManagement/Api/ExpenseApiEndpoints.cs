using ExpenseManagement.Models;
using ExpenseManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseManagement.Api;

public static class ExpenseApiEndpoints
{
    public static void MapExpenseApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        // Categories
        api.MapGet("/categories", async (IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<Program> logger) =>
        {
            try
            {
                var categories = await expenseService.GetCategoriesAsync();
                return Results.Ok(categories);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching categories, returning dummy data");
                return Results.Ok(dummyDataService.GetDummyCategories());
            }
        })
        .WithName("GetCategories")
        .WithTags("Categories")
        .Produces<List<ExpenseCategory>>();

        // Statuses
        api.MapGet("/statuses", async (IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<Program> logger) =>
        {
            try
            {
                var statuses = await expenseService.GetStatusesAsync();
                return Results.Ok(statuses);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching statuses, returning dummy data");
                return Results.Ok(dummyDataService.GetDummyStatuses());
            }
        })
        .WithName("GetStatuses")
        .WithTags("Statuses")
        .Produces<List<ExpenseStatus>>();

        // Users
        api.MapGet("/users", async (IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<Program> logger) =>
        {
            try
            {
                var users = await expenseService.GetUsersAsync();
                return Results.Ok(users);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching users, returning dummy data");
                return Results.Ok(dummyDataService.GetDummyUsers());
            }
        })
        .WithName("GetUsers")
        .WithTags("Users")
        .Produces<List<User>>();

        api.MapGet("/users/{id}", async (int id, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                var user = await expenseService.GetUserByIdAsync(id);
                return user != null ? Results.Ok(user) : Results.NotFound();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching user {UserId}", id);
                return Results.Problem($"Error fetching user: {ex.Message}");
            }
        })
        .WithName("GetUserById")
        .WithTags("Users")
        .Produces<User>()
        .ProducesProblem(404);

        // Expenses
        api.MapGet("/expenses", async (
            string? status,
            string? category,
            int? userId,
            IExpenseService expenseService,
            IDummyDataService dummyDataService,
            ILogger<Program> logger) =>
        {
            try
            {
                var expenses = await expenseService.GetExpensesAsync(status, category, userId);
                return Results.Ok(expenses);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching expenses, returning dummy data");
                return Results.Ok(dummyDataService.GetDummyExpenses());
            }
        })
        .WithName("GetExpenses")
        .WithTags("Expenses")
        .Produces<List<Expense>>();

        api.MapGet("/expenses/{id}", async (int id, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                var expense = await expenseService.GetExpenseByIdAsync(id);
                return expense != null ? Results.Ok(expense) : Results.NotFound();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching expense {ExpenseId}", id);
                return Results.Problem($"Error fetching expense: {ex.Message}");
            }
        })
        .WithName("GetExpenseById")
        .WithTags("Expenses")
        .Produces<Expense>()
        .ProducesProblem(404);

        api.MapGet("/expenses/pending", async (IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<Program> logger) =>
        {
            try
            {
                var expenses = await expenseService.GetPendingExpensesAsync();
                return Results.Ok(expenses);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching pending expenses, returning dummy data");
                var dummyExpenses = dummyDataService.GetDummyExpenses()
                    .Where(e => e.StatusName == "Submitted")
                    .ToList();
                return Results.Ok(dummyExpenses);
            }
        })
        .WithName("GetPendingExpenses")
        .WithTags("Expenses")
        .Produces<List<Expense>>();

        api.MapPost("/expenses", async (CreateExpenseRequest request, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                var amountMinor = (int)(request.Amount * 100);
                var expenseId = await expenseService.CreateExpenseAsync(
                    request.UserId,
                    request.CategoryId,
                    amountMinor,
                    request.ExpenseDate,
                    request.Description);
                return Results.Created($"/api/expenses/{expenseId}", new { expenseId });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error creating expense");
                return Results.Problem($"Error creating expense: {ex.Message}");
            }
        })
        .WithName("CreateExpense")
        .WithTags("Expenses")
        .Produces<object>(StatusCodes.Status201Created);

        api.MapPut("/expenses/{id}", async (int id, UpdateExpenseRequest request, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                var amountMinor = (int)(request.Amount * 100);
                await expenseService.UpdateExpenseAsync(id, request.CategoryId, amountMinor, request.ExpenseDate, request.Description);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating expense {ExpenseId}", id);
                return Results.Problem($"Error updating expense: {ex.Message}");
            }
        })
        .WithName("UpdateExpense")
        .WithTags("Expenses")
        .Produces(StatusCodes.Status204NoContent);

        api.MapPost("/expenses/{id}/submit", async (int id, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                await expenseService.SubmitExpenseAsync(id);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error submitting expense {ExpenseId}", id);
                return Results.Problem($"Error submitting expense: {ex.Message}");
            }
        })
        .WithName("SubmitExpense")
        .WithTags("Expenses")
        .Produces(StatusCodes.Status204NoContent);

        api.MapPost("/expenses/{id}/approve", async (int id, [FromQuery] int reviewerId, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                await expenseService.ApproveExpenseAsync(id, reviewerId);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error approving expense {ExpenseId}", id);
                return Results.Problem($"Error approving expense: {ex.Message}");
            }
        })
        .WithName("ApproveExpense")
        .WithTags("Expenses")
        .Produces(StatusCodes.Status204NoContent);

        api.MapPost("/expenses/{id}/reject", async (int id, [FromQuery] int reviewerId, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                await expenseService.RejectExpenseAsync(id, reviewerId);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error rejecting expense {ExpenseId}", id);
                return Results.Problem($"Error rejecting expense: {ex.Message}");
            }
        })
        .WithName("RejectExpense")
        .WithTags("Expenses")
        .Produces(StatusCodes.Status204NoContent);

        api.MapDelete("/expenses/{id}", async (int id, IExpenseService expenseService, ILogger<Program> logger) =>
        {
            try
            {
                await expenseService.DeleteExpenseAsync(id);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error deleting expense {ExpenseId}", id);
                return Results.Problem($"Error deleting expense: {ex.Message}");
            }
        })
        .WithName("DeleteExpense")
        .WithTags("Expenses")
        .Produces(StatusCodes.Status204NoContent);

        // Dashboard
        api.MapGet("/dashboard/stats", async (IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<Program> logger) =>
        {
            try
            {
                var stats = await expenseService.GetDashboardStatsAsync();
                return Results.Ok(stats);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching dashboard stats, returning dummy data");
                return Results.Ok(dummyDataService.GetDummyDashboardStats());
            }
        })
        .WithName("GetDashboardStats")
        .WithTags("Dashboard")
        .Produces<DashboardStats>();

        // Chat
        api.MapPost("/chat", async (ChatRequest request, IChatService chatService, ILogger<Program> logger) =>
        {
            try
            {
                var response = await chatService.SendMessageAsync(request.Message, request.History);
                return Results.Ok(response);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing chat message");
                return Results.Ok(new ChatResponse { Success = false, Error = ex.Message });
            }
        })
        .WithName("Chat")
        .WithTags("Chat")
        .Produces<ChatResponse>();
    }
}
