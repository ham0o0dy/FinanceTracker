using FinanceTracker.BusinessLogic.DTOs.Common;
using FinanceTracker.BusinessLogic.DTOs.Transfers;
using FinanceTracker.BusinessLogic.Exceptions;
using FinanceTracker.DataAccess;
using FinanceTracker.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.BusinessLogic.Services;

public class TransferService(FinanceTrackerDbContext db) : ITransferService
{
    public async Task<PagedResult<TransferDto>> GetAllAsync(Guid userId, TransferQueryParameters query)
    {
        if (query.From is not null && query.To is not null && query.From > query.To)
            throw new BadRequestApiException("'from' cannot be later than 'to'.");

        var baseQuery = db.Transfers
            .Include(t => t.FromAccount)
            .Include(t => t.ToAccount)
            .Where(t => t.FromAccount.UserId == userId);

        if (query.AccountId is not null)
        {
            var accountId = query.AccountId.Value;
            baseQuery = baseQuery.Where(t => t.FromAccountId == accountId || t.ToAccountId == accountId);
        }

        if (query.From is not null)
        {
            var fromDate = query.From.Value;
            baseQuery = baseQuery.Where(t => t.Date >= fromDate);
        }

        if (query.To is not null)
        {
            var toDate = query.To.Value;
            baseQuery = baseQuery.Where(t => t.Date <= toDate);
        }

        var ordered = baseQuery
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.CreatedAt);

        var totalCount = await ordered.CountAsync();
        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResult<TransferDto>
        {
            Items = items.Select(ToDto).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<TransferDto> GetByIdAsync(Guid userId, Guid transferId)
    {
        var transfer = await FindOwnedOrThrowAsync(userId, transferId);
        return ToDto(transfer);
    }

    public async Task<TransferDto> CreateAsync(Guid userId, CreateTransferRequest request)
    {
        var fromAccount = await db.Accounts.FirstOrDefaultAsync(a => a.Id == request.FromAccountId!.Value)
            ?? throw new NotFoundApiException("Source account not found.");
        var toAccount = await db.Accounts.FirstOrDefaultAsync(a => a.Id == request.ToAccountId!.Value)
            ?? throw new NotFoundApiException("Destination account not found.");

        // R8 / R15: both accounts must belong to the requesting user.
        if (fromAccount.UserId != userId || toAccount.UserId != userId)
            throw new ForbiddenApiException("Both accounts must belong to you.");

        // R8: different accounts, same currency.
        if (fromAccount.Id == toAccount.Id)
            throw new BadRequestApiException("A transfer must be between two different accounts.");
        if (fromAccount.Currency != toAccount.Currency)
            throw new BadRequestApiException("A transfer requires both accounts to use the same currency.");

        // R2: amount > 0, at most 2 decimal places.
        var amount = request.Amount!.Value;
        if (amount <= 0)
            throw new BadRequestApiException("Amount must be greater than zero.");
        if (decimal.Round(amount, 2) != amount)
            throw new BadRequestApiException("Amount can have at most 2 decimal places.");

        // R4: date not later than today (UTC).
        var date = request.Date!.Value;
        if (date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new BadRequestApiException("Date cannot be in the future.");

        // R5: both accounts must be non-archived.
        if (fromAccount.IsArchived || toAccount.IsArchived)
            throw new ConflictApiException("Cannot create a transfer involving an archived account.");

        var transfer = new Transfer
        {
            Id = Guid.NewGuid(),
            FromAccountId = fromAccount.Id,
            FromAccount = fromAccount,
            ToAccountId = toAccount.Id,
            ToAccount = toAccount,
            Amount = amount,
            Date = date,
            Comment = request.Comment,
            CreatedAt = DateTime.UtcNow
        };

        db.Transfers.Add(transfer);
        await db.SaveChangesAsync();

        return ToDto(transfer);
    }

    public async Task DeleteAsync(Guid userId, Guid transferId)
    {
        var transfer = await FindOwnedOrThrowAsync(userId, transferId);
        db.Transfers.Remove(transfer);
        await db.SaveChangesAsync();
    }

    private async Task<Transfer> FindOwnedOrThrowAsync(Guid userId, Guid transferId)
    {
        var transfer = await db.Transfers
            .Include(t => t.FromAccount)
            .Include(t => t.ToAccount)
            .FirstOrDefaultAsync(t => t.Id == transferId);

        if (transfer is null)
            throw new NotFoundApiException("Transfer not found.");

        if (transfer.FromAccount.UserId != userId)
            throw new ForbiddenApiException("This transfer belongs to another user.");

        return transfer;
    }

    private static TransferDto ToDto(Transfer t) => new()
    {
        Id = t.Id,
        FromAccountId = t.FromAccountId,
        FromAccountName = t.FromAccount.Name,
        ToAccountId = t.ToAccountId,
        ToAccountName = t.ToAccount.Name,
        Currency = t.FromAccount.Currency,
        Amount = t.Amount,
        Date = t.Date,
        Comment = t.Comment,
        CreatedAt = t.CreatedAt
    };
}
