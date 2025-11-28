using ExpenseManagement.Models;
using ExpenseManagement.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ExpenseManagement.Pages;

public class IndexModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly IDummyDataService _dummyDataService;
    private readonly ILogger<IndexModel> _logger;

    public DashboardStats Stats { get; set; } = new();
    public List<Expense> RecentExpenses { get; set; } = new();

    public IndexModel(IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<IndexModel> logger)
    {
        _expenseService = expenseService;
        _dummyDataService = dummyDataService;
        _logger = logger;
    }

    public async Task OnGetAsync()
    {
        try
        {
            Stats = await _expenseService.GetDashboardStatsAsync();
            var expenses = await _expenseService.GetExpensesAsync();
            RecentExpenses = expenses.Take(10).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading dashboard data at {File}:{Line}", 
                GetType().Name, GetLineNumber(ex));
            
            // Set error message for header display
            var errorDetails = GetErrorDetails(ex);
            ViewData["ErrorMessage"] = $"Database connection error. Showing dummy data. {errorDetails.Message}";
            ViewData["ErrorDetails"] = $"File: {errorDetails.File}, Line: {errorDetails.Line}";
            
            // Return dummy data
            Stats = _dummyDataService.GetDummyDashboardStats();
            RecentExpenses = _dummyDataService.GetDummyExpenses().Take(10).ToList();
        }
    }

    private static int GetLineNumber(Exception ex)
    {
        var st = new System.Diagnostics.StackTrace(ex, true);
        var frame = st.GetFrame(0);
        return frame?.GetFileLineNumber() ?? 0;
    }

    private static (string Message, string File, int Line) GetErrorDetails(Exception ex)
    {
        var st = new System.Diagnostics.StackTrace(ex, true);
        var frame = st.GetFrame(0);
        var file = frame?.GetFileName() ?? "Unknown";
        var line = frame?.GetFileLineNumber() ?? 0;
        
        // Check for managed identity issues
        var message = ex.Message;
        if (message.Contains("Managed Identity") || message.Contains("managed identity"))
        {
            message += " - Ensure the managed identity is assigned to the App Service and has db_datareader/db_datawriter roles in the database. Check AZURE_CLIENT_ID environment variable.";
        }
        
        return (message, Path.GetFileName(file), line);
    }
}
