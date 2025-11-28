using ExpenseManagement.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace ExpenseManagement.Services;

public interface IExpenseService
{
    Task<List<ExpenseCategory>> GetCategoriesAsync();
    Task<List<ExpenseStatus>> GetStatusesAsync();
    Task<List<User>> GetUsersAsync();
    Task<User?> GetUserByIdAsync(int userId);
    Task<List<Expense>> GetExpensesAsync(string? statusFilter = null, string? categoryFilter = null, int? userIdFilter = null);
    Task<Expense?> GetExpenseByIdAsync(int expenseId);
    Task<List<Expense>> GetPendingExpensesAsync();
    Task<int> CreateExpenseAsync(int userId, int categoryId, int amountMinor, DateTime expenseDate, string? description);
    Task UpdateExpenseAsync(int expenseId, int categoryId, int amountMinor, DateTime expenseDate, string? description);
    Task SubmitExpenseAsync(int expenseId);
    Task ApproveExpenseAsync(int expenseId, int reviewerId);
    Task RejectExpenseAsync(int expenseId, int reviewerId);
    Task DeleteExpenseAsync(int expenseId);
    Task<DashboardStats> GetDashboardStatsAsync();
}

public class ExpenseService : IExpenseService
{
    private readonly string _connectionString;
    private readonly ILogger<ExpenseService> _logger;

    public ExpenseService(IConfiguration configuration, ILogger<ExpenseService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _logger = logger;
    }

    private async Task<SqlConnection> GetConnectionAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    public async Task<List<ExpenseCategory>> GetCategoriesAsync()
    {
        var categories = new List<ExpenseCategory>();
        
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetCategories", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                categories.Add(new ExpenseCategory
                {
                    CategoryId = reader.GetInt32("CategoryId"),
                    CategoryName = reader.GetString("CategoryName"),
                    IsActive = reader.GetBoolean("IsActive")
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching categories from database");
            throw;
        }

        return categories;
    }

    public async Task<List<ExpenseStatus>> GetStatusesAsync()
    {
        var statuses = new List<ExpenseStatus>();
        
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetStatuses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                statuses.Add(new ExpenseStatus
                {
                    StatusId = reader.GetInt32("StatusId"),
                    StatusName = reader.GetString("StatusName")
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching statuses from database");
            throw;
        }

        return statuses;
    }

    public async Task<List<User>> GetUsersAsync()
    {
        var users = new List<User>();
        
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetUsers", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new User
                {
                    UserId = reader.GetInt32("UserId"),
                    UserName = reader.GetString("UserName"),
                    Email = reader.GetString("Email"),
                    RoleId = reader.GetInt32("RoleId"),
                    RoleName = reader.GetString("RoleName"),
                    ManagerId = reader.IsDBNull("ManagerId") ? null : reader.GetInt32("ManagerId"),
                    IsActive = reader.GetBoolean("IsActive")
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching users from database");
            throw;
        }

        return users;
    }

    public async Task<User?> GetUserByIdAsync(int userId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetUserById", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", userId);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new User
                {
                    UserId = reader.GetInt32("UserId"),
                    UserName = reader.GetString("UserName"),
                    Email = reader.GetString("Email"),
                    RoleId = reader.GetInt32("RoleId"),
                    RoleName = reader.GetString("RoleName"),
                    ManagerId = reader.IsDBNull("ManagerId") ? null : reader.GetInt32("ManagerId"),
                    IsActive = reader.GetBoolean("IsActive")
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching user {UserId} from database", userId);
            throw;
        }

        return null;
    }

    public async Task<List<Expense>> GetExpensesAsync(string? statusFilter = null, string? categoryFilter = null, int? userIdFilter = null)
    {
        var expenses = new List<Expense>();
        
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetExpenses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@StatusFilter", (object?)statusFilter ?? DBNull.Value);
            command.Parameters.AddWithValue("@CategoryFilter", (object?)categoryFilter ?? DBNull.Value);
            command.Parameters.AddWithValue("@UserIdFilter", (object?)userIdFilter ?? DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expenses.Add(MapExpenseFromReader(reader));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching expenses from database");
            throw;
        }

        return expenses;
    }

    public async Task<Expense?> GetExpenseByIdAsync(int expenseId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetExpenseById", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapExpenseFromReader(reader);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching expense {ExpenseId} from database", expenseId);
            throw;
        }

        return null;
    }

    public async Task<List<Expense>> GetPendingExpensesAsync()
    {
        var expenses = new List<Expense>();
        
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetPendingExpenses", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                expenses.Add(new Expense
                {
                    ExpenseId = reader.GetInt32("ExpenseId"),
                    UserId = reader.GetInt32("UserId"),
                    UserName = reader.GetString("UserName"),
                    CategoryId = reader.GetInt32("CategoryId"),
                    CategoryName = reader.GetString("CategoryName"),
                    StatusId = reader.GetInt32("StatusId"),
                    StatusName = reader.GetString("StatusName"),
                    AmountMinor = reader.GetInt32("AmountMinor"),
                    AmountGBP = reader.GetDecimal("AmountGBP"),
                    Currency = reader.GetString("Currency"),
                    ExpenseDate = reader.GetDateTime("ExpenseDate"),
                    Description = reader.IsDBNull("Description") ? null : reader.GetString("Description"),
                    ReceiptFile = reader.IsDBNull("ReceiptFile") ? null : reader.GetString("ReceiptFile"),
                    SubmittedAt = reader.IsDBNull("SubmittedAt") ? null : reader.GetDateTime("SubmittedAt"),
                    CreatedAt = reader.GetDateTime("CreatedAt")
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching pending expenses from database");
            throw;
        }

        return expenses;
    }

    public async Task<int> CreateExpenseAsync(int userId, int categoryId, int amountMinor, DateTime expenseDate, string? description)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_CreateExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@CategoryId", categoryId);
            command.Parameters.AddWithValue("@AmountMinor", amountMinor);
            command.Parameters.AddWithValue("@ExpenseDate", expenseDate);
            command.Parameters.AddWithValue("@Description", (object?)description ?? DBNull.Value);

            var outputParam = new SqlParameter("@ExpenseId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };
            command.Parameters.Add(outputParam);

            await command.ExecuteNonQueryAsync();
            return (int)outputParam.Value;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating expense in database");
            throw;
        }
    }

    public async Task UpdateExpenseAsync(int expenseId, int categoryId, int amountMinor, DateTime expenseDate, string? description)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_UpdateExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);
            command.Parameters.AddWithValue("@CategoryId", categoryId);
            command.Parameters.AddWithValue("@AmountMinor", amountMinor);
            command.Parameters.AddWithValue("@ExpenseDate", expenseDate);
            command.Parameters.AddWithValue("@Description", (object?)description ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating expense {ExpenseId} in database", expenseId);
            throw;
        }
    }

    public async Task SubmitExpenseAsync(int expenseId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_SubmitExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task ApproveExpenseAsync(int expenseId, int reviewerId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_ApproveExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);
            command.Parameters.AddWithValue("@ReviewerId", reviewerId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error approving expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task RejectExpenseAsync(int expenseId, int reviewerId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_RejectExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);
            command.Parameters.AddWithValue("@ReviewerId", reviewerId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task DeleteExpenseAsync(int expenseId)
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_DeleteExpense", connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            command.Parameters.AddWithValue("@ExpenseId", expenseId);

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting expense {ExpenseId}", expenseId);
            throw;
        }
    }

    public async Task<DashboardStats> GetDashboardStatsAsync()
    {
        try
        {
            await using var connection = await GetConnectionAsync();
            await using var command = new SqlCommand("usp_GetDashboardStats", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new DashboardStats
                {
                    TotalExpenses = reader.GetInt32("TotalExpenses"),
                    PendingApprovals = reader.GetInt32("PendingApprovals"),
                    ApprovedAmount = reader.GetInt32("ApprovedAmountMinor") / 100m,
                    ApprovedCount = reader.GetInt32("ApprovedCount")
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching dashboard stats from database");
            throw;
        }

        return new DashboardStats();
    }

    private static Expense MapExpenseFromReader(SqlDataReader reader)
    {
        return new Expense
        {
            ExpenseId = reader.GetInt32("ExpenseId"),
            UserId = reader.GetInt32("UserId"),
            UserName = reader.GetString("UserName"),
            CategoryId = reader.GetInt32("CategoryId"),
            CategoryName = reader.GetString("CategoryName"),
            StatusId = reader.GetInt32("StatusId"),
            StatusName = reader.GetString("StatusName"),
            AmountMinor = reader.GetInt32("AmountMinor"),
            AmountGBP = reader.GetDecimal("AmountGBP"),
            Currency = reader.GetString("Currency"),
            ExpenseDate = reader.GetDateTime("ExpenseDate"),
            Description = reader.IsDBNull("Description") ? null : reader.GetString("Description"),
            ReceiptFile = reader.IsDBNull("ReceiptFile") ? null : reader.GetString("ReceiptFile"),
            SubmittedAt = reader.IsDBNull("SubmittedAt") ? null : reader.GetDateTime("SubmittedAt"),
            ReviewedBy = reader.IsDBNull("ReviewedBy") ? null : reader.GetInt32("ReviewedBy"),
            ReviewerName = reader.IsDBNull("ReviewerName") ? null : reader.GetString("ReviewerName"),
            ReviewedAt = reader.IsDBNull("ReviewedAt") ? null : reader.GetDateTime("ReviewedAt"),
            CreatedAt = reader.GetDateTime("CreatedAt")
        };
    }
}
