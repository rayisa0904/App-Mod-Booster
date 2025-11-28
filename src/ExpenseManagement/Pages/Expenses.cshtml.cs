using ExpenseManagement.Models;
using ExpenseManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ExpenseManagement.Pages;

public class ExpensesModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly IDummyDataService _dummyDataService;
    private readonly ILogger<ExpensesModel> _logger;

    public List<Expense> Expenses { get; set; } = new();
    public List<SelectListItem> StatusOptions { get; set; } = new();
    public List<SelectListItem> CategoryOptions { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Category { get; set; }

    public ExpensesModel(IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<ExpensesModel> logger)
    {
        _expenseService = expenseService;
        _dummyDataService = dummyDataService;
        _logger = logger;
    }

    public async Task OnGetAsync()
    {
        try
        {
            Expenses = await _expenseService.GetExpensesAsync(Status, Category);
            
            var statuses = await _expenseService.GetStatusesAsync();
            StatusOptions = statuses.Select(s => new SelectListItem(s.StatusName, s.StatusName, s.StatusName == Status)).ToList();
            
            var categories = await _expenseService.GetCategoriesAsync();
            CategoryOptions = categories.Select(c => new SelectListItem(c.CategoryName, c.CategoryName, c.CategoryName == Category)).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading expenses");
            SetErrorMessage(ex);
            
            Expenses = _dummyDataService.GetDummyExpenses();
            StatusOptions = _dummyDataService.GetDummyStatuses().Select(s => new SelectListItem(s.StatusName, s.StatusName)).ToList();
            CategoryOptions = _dummyDataService.GetDummyCategories().Select(c => new SelectListItem(c.CategoryName, c.CategoryName)).ToList();
        }
    }

    public async Task<IActionResult> OnPostSubmitAsync(int expenseId)
    {
        try
        {
            await _expenseService.SubmitExpenseAsync(expenseId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting expense {ExpenseId}", expenseId);
            TempData["Error"] = ex.Message;
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int expenseId)
    {
        try
        {
            await _expenseService.DeleteExpenseAsync(expenseId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting expense {ExpenseId}", expenseId);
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
