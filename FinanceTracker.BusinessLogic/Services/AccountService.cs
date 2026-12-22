using FinanceTracker.BusinessLogic.DTOs.Accounts;
using FinanceTracker.BusinessLogic.Exceptions;
using FinanceTracker.DataAccess;
using FinanceTracker.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.BusinessLogic.Services;

public class AccountService(FinanceTrackerDbContext db, IConfiguration configuration) : IAccountService
{
    public async Task<List<AccountDto>> GetAllAsync(Guid userId, bool includeArchived)
    {
        var query = db.Accounts.Where(a => a.UserId == userId);
        if (!includeArchived)
            query = query.Where(a => !a.IsArchived);

        return await ProjectAsync(query.OrderBy(a => a.CreatedAt).ThenBy(a => a.Name));
    }

    public async Task<AccountDto> GetByIdAsync(Guid userId, Guid accountId)
    {
        await FindOwnedOrThrowAsync(userId, accountId);
        return await GetDtoAsync(accountId);
    }

    public async Task<AccountDto> CreateAsync(Guid userId, CreateAccountRequest request)
    {
        ValidateCurrency(request.Currency);

        var account = new Account
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name,
            Currency = request.Currency,
            StartAmount = request.StartAmount,
            IsArchived = false,
            CreatedAt = DateTime.UtcNow
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        return await GetDtoAsync(account.Id);
    }

    public async Task<AccountDto> UpdateAsync(Guid userId, Guid accountId, UpdateAccountRequest request)
    {
        var account = await FindOwnedOrThrowAsync(userId, accountId);

        ValidateCurrency(request.Currency);

        // R7: currency can only change while the account has no operations and no transfers.
        if (account.Currency != request.Currency && await HasHistoryAsync(accountId))
            throw new ConflictApiException("Currency can only be changed while the account has no operations or transfers.");

        account.Name = request.Name;
        account.Currency = request.Currency;
        account.StartAmount = request.StartAmount!.Value;
        await db.SaveChangesAsync();

        return await GetDtoAsync(accountId);
    }

    public async Task<AccountDto> ArchiveAsync(Guid userId, Guid accountId, ArchiveAccountRequest request)
    {
        var account = await FindOwnedOrThrowAsync(userId, accountId);
        account.IsArchived = request.IsArchived!.Value;
        await db.SaveChangesAsync();
        return await GetDtoAsync(accountId);
    }

    public async Task DeleteAsync(Guid userId, Guid accountId)
    {
        var account = await FindOwnedOrThrowAsync(userId, accountId);

        // R6: an account with at least one operation or transfer cannot be deleted.
        if (await HasHistoryAsync(accountId))
            throw new ConflictApiException("An account with operations or transfers cannot be deleted. Archive it instead.");

        db.Accounts.Remove(account);
        await db.SaveChangesAsync();
    }

    private void ValidateCurrency(string currency)
    {
        if (!CurrencyList.Allowed(configuration).Contains(currency))
            throw new BadRequestApiException($"Currency '{currency}' is not supported.");
    }

    private async Task<bool> HasHistoryAsync(Guid accountId) =>
        await db.Operations.AnyAsync(o => o.AccountId == accountId)
        || await db.Transfers.AnyAsync(t => t.FromAccountId == accountId || t.ToAccountId == accountId);

    private async Task<Account> FindOwnedOrThrowAsync(Guid userId, Guid accountId)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == accountId);
        if (account is null)
            throw new NotFoundApiException("Account not found.");

        // R15: another user's resource -> 403, a resource that does not exist -> 404.
        if (account.UserId != userId)
            throw new ForbiddenApiException("This account belongs to another user.");

        return account;
    }

    private async Task<AccountDto> GetDtoAsync(Guid accountId) =>
        (await ProjectAsync(db.Accounts.Where(a => a.Id == accountId))).Single();

    // R1: the balance is never stored. All balances are calculated by ONE SQL query:
    // every account row carries four correlated sums (income, expense, incoming and
    // outgoing transfers), so the number of queries does not depend on the number of accounts.
    private async Task<List<AccountDto>> ProjectAsync(IQueryable<Account> accounts)
    {
        var rows = await accounts
            .Select(a => new
            {
                a.Id,
                a.Name,
                a.Currency,
                a.StartAmount,
                a.IsArchived,
                a.CreatedAt,
                Income = db.Operations
                    .Where(o => o.AccountId == a.Id && o.Type == OperationType.Income)
                    .Sum(o => (decimal?)o.Amount) ?? 0m,
                Expense = db.Operations
                    .Where(o => o.AccountId == a.Id && o.Type == OperationType.Expense)
                    .Sum(o => (decimal?)o.Amount) ?? 0m,
                Incoming = db.Transfers
                    .Where(t => t.ToAccountId == a.Id)
                    .Sum(t => (decimal?)t.Amount) ?? 0m,
                Outgoing = db.Transfers
                    .Where(t => t.FromAccountId == a.Id)
                    .Sum(t => (decimal?)t.Amount) ?? 0m
            })
            .ToListAsync();

        return rows.Select(r => new AccountDto
        {
            Id = r.Id,
            Name = r.Name,
            Currency = r.Currency,
            StartAmount = r.StartAmount,
            Balance = r.StartAmount + r.Income - r.Expense + r.Incoming - r.Outgoing,
            IsArchived = r.IsArchived,
            CreatedAt = r.CreatedAt
        }).ToList();
    }
}
