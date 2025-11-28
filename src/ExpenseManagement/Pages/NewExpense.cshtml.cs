using ExpenseManagement.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace ExpenseManagement.Pages;

public class NewExpenseModel : PageModel
{
    private readonly IExpenseService _expenseService;
    private readonly IDummyDataService _dummyDataService;
    private readonly ILogger<NewExpenseModel> _logger;

    public List<SelectListItem> CategoryOptions { get; set; } = new();
    public List<SelectListItem> UserOptions { get; set; } = new();

    [BindProperty]
    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than 0")]
    public decimal Amount { get; set; }

    [BindProperty]
    [Required]
    public DateTime ExpenseDate { get; set; } = DateTime.Today;

    [BindProperty]
    [Required]
    public int CategoryId { get; set; }

    [BindProperty]
    [Required]
    public int UserId { get; set; }

    [BindProperty]
    [MaxLength(1000)]
    public string? Description { get; set; }

    public NewExpenseModel(IExpenseService expenseService, IDummyDataService dummyDataService, ILogger<NewExpenseModel> logger)
    {
        _expenseService = expenseService;
        _dummyDataService = dummyDataService;
        _logger = logger;
    }

    public async Task OnGetAsync()
    {
        await LoadOptionsAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadOptionsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var amountMinor = (int)(Amount * 100);
            await _expenseService.CreateExpenseAsync(UserId, CategoryId, amountMinor, ExpenseDate, Description);
            return RedirectToPage("/Expenses");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating expense");
            ModelState.AddModelError(string.Empty, $"Error creating expense: {ex.Message}");
            return Page();
        }
    }

    private async Task LoadOptionsAsync()
    {
        try
        {
            var categories = await _expenseService.GetCategoriesAsync();
            CategoryOptions = categories.Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString())).ToList();

            var users = await _expenseService.GetUsersAsync();
            UserOptions = users.Select(u => new SelectListItem($"{u.UserName} ({u.RoleName})", u.UserId.ToString())).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading options");
            SetErrorMessage(ex);

            CategoryOptions = _dummyDataService.GetDummyCategories()
                .Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString())).ToList();
            UserOptions = _dummyDataService.GetDummyUsers()
                .Select(u => new SelectListItem($"{u.UserName} ({u.RoleName})", u.UserId.ToString())).ToList();
        }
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
