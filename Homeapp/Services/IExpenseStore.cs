using Homeapp.Models;

namespace Homeapp.Services;

public interface IExpenseStore
{
    Task AddAsync(Expense expense, CancellationToken ct = default);
    Task UpdateAsync(Expense expense, CancellationToken ct = default);
    Task DeleteAsync(string user, DateTime createdUtc, string id, CancellationToken ct = default);

    /// <summary>Returns one expense by id, or null. May scan multiple partitions.</summary>
    Task<Expense?> GetByIdAsync(string id, CancellationToken ct = default);

    /// <summary>Returns expenses for the given users in the given month, newest first.</summary>
    Task<IReadOnlyList<Expense>> GetMonthAsync(IEnumerable<string> users, int year, int month, CancellationToken ct = default);

    /// <summary>Returns all expenses for the given users (newest first). Use sparingly.</summary>
    Task<IReadOnlyList<Expense>> GetAllAsync(IEnumerable<string> users, CancellationToken ct = default);
}
