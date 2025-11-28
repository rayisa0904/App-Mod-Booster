using ExpenseManagement.Models;
using ExpenseManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ExpenseManagement.Pages;

public class ApprovalsModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly IDummyDataService _dummyDataService;
    private readonly ILogger<ApprovalsModel> _logger;

    public List<Expense> PendingExpenses { get; set; } = new();
    public List<User> Managers { get; set; } = new();

    public ApprovalsModel(IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<ApprovalsModel> logger)
    {
        _expenseService = expenseService;
        _dummyDataService = dummyDataService;
        _logger = logger;
    }

    public async Task OnGetAsync()
    {
        try
        {
            PendingExpenses = await _expenseService.GetPendingExpensesAsync();
            var users = await _expenseService.GetUsersAsync();
            Managers = users.Where(u => u.RoleName == "Manager").ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading pending expenses");
            SetErrorMessage(ex);
            
            PendingExpenses = _dummyDataService.GetDummyExpenses()
                .Where(e => e.StatusName == "Submitted").ToList();
            Managers = _dummyDataService.GetDummyUsers()
                .Where(u => u.RoleName == "Manager").ToList();
        }
    }

    public async Task<IActionResult> OnPostApproveAsync(int expenseId, int reviewerId)
    {
        if (reviewerId == 0)
        {
            TempData["Error"] = "Please select a reviewer";
            return RedirectToPage();
        }

        try
        {
            await _expenseService.ApproveExpenseAsync(expenseId, reviewerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error approving expense {ExpenseId}", expenseId);
            TempData["Error"] = ex.Message;
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRejectAsync(int expenseId, int reviewerId)
    {
        if (reviewerId == 0)
        {
            TempData["Error"] = "Please select a reviewer";
            return RedirectToPage();
        }

        try
        {
            await _expenseService.RejectExpenseAsync(expenseId, reviewerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting expense {ExpenseId}", expenseId);
            TempData["Error"] = ex.Message;
        }
        return RedirectToPage();
    }

    private void SetErrorMessage(Exception ex)
    {
        var message = ex.Message;
        if (message.Contains("Managed Identity") || message.Contains("managed identity"))
        {
            message += " - Ensure AZURE_CLIENT_ID is set and the managed identity has database access.";
        }
        ViewData["ErrorMessage"] = $"Database error. Showing dummy data. {message}";
    }
}
