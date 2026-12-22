using FinanceTracker.BusinessLogic.DTOs.Statistics;
using FinanceTracker.BusinessLogic.Exceptions;
using FinanceTracker.DataAccess;
using FinanceTracker.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.BusinessLogic.Services;

public class StatisticsService(FinanceTrackerDbContext db, IConfiguration configuration) : IStatisticsService
{
    public async Task<StatisticsDto> GetAsync(Guid userId, StatisticsQueryParameters query)
    {
        var fromDate = query.From!.Value;
        var toDate = query.To!.Value;

        // R16: exactly one of accountId / currency, period of at most 366 days.
        var hasAccountId = query.AccountId is not null;
        var hasCurrency = !string.IsNullOrEmpty(query.Currency);

        if (hasAccountId == hasCurrency) // both or neither
            throw new BadRequestApiException("Provide exactly one of accountId or currency.");

        if (fromDate > toDate)
            throw new BadRequestApiException("'from' cannot be later than 'to'.");

        if ((toDate.ToDateTime(TimeOnly.MinValue) - fromDate.ToDateTime(TimeOnly.MinValue)).TotalDays > 366)
            throw new BadRequestApiException("The period cannot exceed 366 days.");

        if (hasCurrency && !CurrencyList.Allowed(configuration).Contains(query.Currency!))
            throw new BadRequestApiException($"Currency '{query.Currency}' is not supported.");

        List<Guid> accountIds;
        string currency;

        if (hasAccountId)
        {
            var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == query.AccountId)
                ?? throw new NotFoundApiException("Account not found.");

            if (account.UserId != userId)
                throw new ForbiddenApiException("This account belongs to another user.");

            accountIds = new List<Guid> { account.Id };
            currency = account.Currency;
        }
        else
        {
            currency = query.Currency!;
            accountIds = await db.Accounts
                .Where(a => a.UserId == userId && a.Currency == currency && !a.IsArchived)
                .Select(a => a.Id)
                .ToListAsync();
        }

        var operations = await db.Operations
            .Include(o => o.Category)
            .Where(o => accountIds.Contains(o.AccountId) && o.Date >= fromDate && o.Date <= toDate)
            .ToListAsync();

        var totalIncome = operations.Where(o => o.Type == OperationType.Income).Sum(o => o.Amount);
        var totalExpense = operations.Where(o => o.Type == OperationType.Expense).Sum(o => o.Amount);

        var categoryStats = operations
            .GroupBy(o => new { o.CategoryId, o.Category.Name, o.Type })
            .Select(g =>
            {
                var amount = g.Sum(o => o.Amount);
                var typeTotal = g.Key.Type == OperationType.Income ? totalIncome : totalExpense;
                return new CategoryStatistics
                {
                    CategoryId = g.Key.CategoryId,
                    CategoryName = g.Key.Name,
                    Type = g.Key.Type.ToString(),
                    Amount = amount,
                    Share = typeTotal == 0 ? 0 : Math.Round((double)(amount / typeTotal), 4)
                };
            })
            .OrderByDescending(c => c.Amount)
            .ToList();

        var timeline = query.GroupBy == "month"
            ? operations
                .GroupBy(o => $"{o.Date.Year:D4}-{o.Date.Month:D2}")
                .Select(g => new TimelinePoint
                {
                    Period = g.Key,
                    Income = g.Where(o => o.Type == OperationType.Income).Sum(o => o.Amount),
                    Expense = g.Where(o => o.Type == OperationType.Expense).Sum(o => o.Amount)
                })
                .OrderBy(p => p.Period)
                .ToList()
            : operations
                .GroupBy(o => o.Date)
                .Select(g => new TimelinePoint
                {
                    Period = g.Key.ToString("yyyy-MM-dd"),
                    Income = g.Where(o => o.Type == OperationType.Income).Sum(o => o.Amount),
                    Expense = g.Where(o => o.Type == OperationType.Expense).Sum(o => o.Amount)
                })
                .OrderBy(p => p.Period)
                .ToList();

        return new StatisticsDto
        {
            From = fromDate,
            To = toDate,
            Currency = currency,
            AccountId = hasAccountId ? query.AccountId : null,
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            Net = totalIncome - totalExpense,
            ByCategory = categoryStats,
            Timeline = timeline
        };
    }
}
