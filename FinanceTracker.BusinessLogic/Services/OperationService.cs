using FinanceTracker.BusinessLogic.DTOs.Common;
using FinanceTracker.BusinessLogic.DTOs.Operations;
using FinanceTracker.BusinessLogic.Exceptions;
using FinanceTracker.DataAccess;
using FinanceTracker.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.BusinessLogic.Services;

public class OperationService(FinanceTrackerDbContext db) : IOperationService
{
    public async Task<PagedResult<OperationDto>> GetAllAsync(Guid userId, OperationQueryParameters query)
    {
        if (query.From is not null && query.To is not null && query.From > query.To)
            throw new BadRequestApiException("'from' cannot be later than 'to'.");

        var baseQuery = db.Operations
            .Include(o => o.Account)
            .Include(o => o.Category)
            .Where(o => o.Account.UserId == userId);

        if (query.AccountId is not null)
        {
            var accountId = query.AccountId.Value;
            baseQuery = baseQuery.Where(o => o.AccountId == accountId);
        }

        if (!string.IsNullOrEmpty(query.Type))
        {
            var type = Enum.Parse<OperationType>(query.Type);
            baseQuery = baseQuery.Where(o => o.Type == type);
        }

        if (query.CategoryIds is { Count: > 0 })
        {
            var categoryIds = query.CategoryIds;
            baseQuery = baseQuery.Where(o => categoryIds.Contains(o.CategoryId));
        }

        if (query.From is not null)
        {
            var fromDate = query.From.Value;
            baseQuery = baseQuery.Where(o => o.Date >= fromDate);
        }

        if (query.To is not null)
        {
            var toDate = query.To.Value;
            baseQuery = baseQuery.Where(o => o.Date <= toDate);
        }

        // Ties are ordered by createdAt descending.
        var ordered = query.SortBy switch
        {
            "dateAsc" => baseQuery.OrderBy(o => o.Date).ThenByDescending(o => o.CreatedAt),
            "amountDesc" => baseQuery.OrderByDescending(o => o.Amount).ThenByDescending(o => o.CreatedAt),
            "amountAsc" => baseQuery.OrderBy(o => o.Amount).ThenByDescending(o => o.CreatedAt),
            _ => baseQuery.OrderByDescending(o => o.Date).ThenByDescending(o => o.CreatedAt),
        };

        var totalCount = await ordered.CountAsync();
        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResult<OperationDto>
        {
            Items = items.Select(ToDto).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<OperationDto> GetByIdAsync(Guid userId, Guid operationId)
    {
        var operation = await FindOwnedOrThrowAsync(userId, operationId);
        return ToDto(operation);
    }

    public async Task<OperationDto> CreateAsync(Guid userId, CreateOperationRequest request)
    {
        var account = await GetOwnedAccountAsync(userId, request.AccountId!.Value);
        var category = await GetUsableCategoryAsync(userId, request.CategoryId!.Value);
        var type = Enum.Parse<OperationType>(request.Type);

        ValidateOperationRules(request.Amount!.Value, request.Date!.Value, type, category.Type, account.IsArchived);

        var operation = new Operation
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Account = account,
            CategoryId = category.Id,
            Category = category,
            Type = type,
            Amount = request.Amount.Value,
            Date = request.Date.Value,
            Comment = request.Comment,
            CreatedAt = DateTime.UtcNow
        };

        db.Operations.Add(operation);
        await db.SaveChangesAsync();

        return ToDto(operation);
    }

    public async Task<OperationDto> UpdateAsync(Guid userId, Guid operationId, UpdateOperationRequest request)
    {
        var operation = await FindOwnedOrThrowAsync(userId, operationId);

        var account = await GetOwnedAccountAsync(userId, request.AccountId!.Value);
        var category = await GetUsableCategoryAsync(userId, request.CategoryId!.Value);
        var type = Enum.Parse<OperationType>(request.Type);

        ValidateOperationRules(request.Amount!.Value, request.Date!.Value, type, category.Type, account.IsArchived);

        operation.Account = account;
        operation.AccountId = account.Id;
        operation.Category = category;
        operation.CategoryId = category.Id;
        operation.Type = type;
        operation.Amount = request.Amount.Value;
        operation.Date = request.Date.Value;
        operation.Comment = request.Comment;

        await db.SaveChangesAsync();

        return ToDto(operation);
    }

    public async Task DeleteAsync(Guid userId, Guid operationId)
    {
        // Operations of an archived account can still be deleted, so there is no archived check here.
        var operation = await FindOwnedOrThrowAsync(userId, operationId);
        db.Operations.Remove(operation);
        await db.SaveChangesAsync();
    }

    private async Task<Account> GetOwnedAccountAsync(Guid userId, Guid accountId)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == accountId)
            ?? throw new NotFoundApiException("Account not found.");

        if (account.UserId != userId)
            throw new ForbiddenApiException("This account belongs to another user.");

        return account;
    }

    private async Task<Category> GetUsableCategoryAsync(Guid userId, Guid categoryId)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId)
            ?? throw new NotFoundApiException("Category not found.");

        // System categories (UserId = null) are shared, user categories belong to one user.
        if (category.UserId is not null && category.UserId != userId)
            throw new ForbiddenApiException("This category belongs to another user.");

        return category;
    }

    private static void ValidateOperationRules(decimal amount, DateOnly date, OperationType requestedType, OperationType categoryType, bool accountIsArchived)
    {
        // R2: amount > 0, at most 2 decimal places.
        if (amount <= 0)
            throw new BadRequestApiException("Amount must be greater than zero.");
        if (decimal.Round(amount, 2) != amount)
            throw new BadRequestApiException("Amount can have at most 2 decimal places.");

        // R3: operation type must match category type.
        if (requestedType != categoryType)
            throw new BadRequestApiException("The operation type must match the category's type.");

        // R4: date not later than today (UTC).
        if (date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new BadRequestApiException("Date cannot be in the future.");

        // R5: operations are created or moved only on non-archived accounts.
        if (accountIsArchived)
            throw new ConflictApiException("Cannot add or move an operation to an archived account.");
    }

    private async Task<Operation> FindOwnedOrThrowAsync(Guid userId, Guid operationId)
    {
        var operation = await db.Operations
            .Include(o => o.Account)
            .Include(o => o.Category)
            .FirstOrDefaultAsync(o => o.Id == operationId);

        if (operation is null)
            throw new NotFoundApiException("Operation not found.");

        if (operation.Account.UserId != userId)
            throw new ForbiddenApiException("This operation belongs to another user.");

        return operation;
    }

    private static OperationDto ToDto(Operation o) => new()
    {
        Id = o.Id,
        AccountId = o.AccountId,
        AccountName = o.Account.Name,
        Currency = o.Account.Currency,
        CategoryId = o.CategoryId,
        CategoryName = o.Category.Name,
        Type = o.Type.ToString(),
        Amount = o.Amount,
        Date = o.Date,
        Comment = o.Comment,
        CreatedAt = o.CreatedAt
    };
}
