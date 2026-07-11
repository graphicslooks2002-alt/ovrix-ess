using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/accounting")]
[Authorize]
public class AccountingController : ControllerBase
{
    private readonly AppDbContext _db;
    public AccountingController(AppDbContext db) => _db = db;

    [HttpGet("accounts")]
    public async Task<IActionResult> Accounts() =>
        Ok(await _db.Accounts.OrderBy(a => a.Code)
            .Select(a => new { a.Id, a.Code, a.Name, Type = a.Type.ToString() }).ToListAsync());

    [HttpGet("journals")]
    public async Task<IActionResult> Journals()
    {
        var entries = await _db.JournalEntries
            .Include(j => j.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(j => j.EntryDate).Take(100).ToListAsync();
        return Ok(entries.Select(j => new
        {
            j.Id, j.Number, j.EntryDate, j.Memo, j.DocumentType,
            Lines = j.Lines.Select(l => new { Account = $"{l.Account!.Code} {l.Account.Name}", l.Debit, l.Credit })
        }));
    }

    /// <summary>Per-account debit/credit totals with matching grand totals (blueprint 15.4).</summary>
    [HttpGet("trial-balance")]
    public async Task<IActionResult> TrialBalance()
    {
        var bals = await BalancesAsync();
        var rows = bals.Select(b => new
        {
            b.acc.Code, b.acc.Name, Type = b.acc.Type.ToString(),
            Debit = b.debit, Credit = b.credit,
        }).Where(r => r.Debit != 0 || r.Credit != 0).OrderBy(r => r.Code).ToList();
        return Ok(new { rows, totalDebit = rows.Sum(r => r.Debit), totalCredit = rows.Sum(r => r.Credit) });
    }

    [HttpGet("profit-loss")]
    public async Task<IActionResult> ProfitLoss()
    {
        var bals = await BalancesAsync();
        var income = bals.Where(b => b.acc.Type == AccountType.Income)
            .Select(b => new { b.acc.Code, b.acc.Name, Amount = b.credit - b.debit }).ToList();
        var expense = bals.Where(b => b.acc.Type == AccountType.Expense)
            .Select(b => new { b.acc.Code, b.acc.Name, Amount = b.debit - b.credit }).ToList();
        var revenue = income.Sum(x => x.Amount);
        var cost = expense.Sum(x => x.Amount);
        return Ok(new { income, expense, totalIncome = revenue, totalExpense = cost, netProfit = revenue - cost });
    }

    [HttpGet("balance-sheet")]
    public async Task<IActionResult> BalanceSheet()
    {
        var bals = await BalancesAsync();
        var assets = bals.Where(b => b.acc.Type == AccountType.Asset)
            .Select(b => new { b.acc.Code, b.acc.Name, Amount = b.debit - b.credit }).ToList();
        var liabilities = bals.Where(b => b.acc.Type == AccountType.Liability)
            .Select(b => new { b.acc.Code, b.acc.Name, Amount = b.credit - b.debit }).ToList();
        var equity = bals.Where(b => b.acc.Type == AccountType.Equity)
            .Select(b => new { b.acc.Code, b.acc.Name, Amount = b.credit - b.debit }).ToList();
        var netProfit = bals.Where(b => b.acc.Type == AccountType.Income).Sum(b => b.credit - b.debit)
                        - bals.Where(b => b.acc.Type == AccountType.Expense).Sum(b => b.debit - b.credit);

        var totalAssets = assets.Sum(x => x.Amount);
        var totalLiab = liabilities.Sum(x => x.Amount);
        var totalEquity = equity.Sum(x => x.Amount) + netProfit;   // retained result
        return Ok(new
        {
            assets, liabilities, equity, retainedResult = netProfit,
            totalAssets, totalLiabilitiesAndEquity = totalLiab + totalEquity,
            balanced = decimal.Round(totalAssets, 2) == decimal.Round(totalLiab + totalEquity, 2)
        });
    }

    private async Task<List<(Account acc, decimal debit, decimal credit)>> BalancesAsync()
    {
        var accounts = await _db.Accounts.ToListAsync();
        var sums = await _db.JournalLines
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);
        return accounts.Select(a =>
        {
            sums.TryGetValue(a.Id, out var s);
            return (a, s?.Debit ?? 0m, s?.Credit ?? 0m);
        }).ToList();
    }
}
