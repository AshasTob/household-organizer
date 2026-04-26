using System.Text.Json;
using Homeapp.Models;

namespace Homeapp.Services;

/// <summary>
/// Tiny single-file JSON store. Used as a fallback for local dev when no
/// Azure Storage connection string is configured. Not for production.
/// </summary>
public sealed class JsonFileExpenseStore : IExpenseStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonFileExpenseStore(IWebHostEnvironment env)
    {
        var dir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "expenses.json");
    }

    private async Task<List<Expense>> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(_path)) return new();
        await using var fs = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<List<Expense>>(fs, cancellationToken: ct) ?? new();
    }

    private async Task SaveAsync(List<Expense> all, CancellationToken ct)
    {
        var tmp = _path + ".tmp";
        await using (var fs = File.Create(tmp))
            await JsonSerializer.SerializeAsync(fs, all, new JsonSerializerOptions { WriteIndented = true }, ct);
        File.Move(tmp, _path, overwrite: true);
    }

    public async Task AddAsync(Expense e, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var all = await LoadAsync(ct);
            all.Add(e);
            await SaveAsync(all, ct);
        }
        finally { _lock.Release(); }
    }

    public async Task UpdateAsync(Expense e, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var all = await LoadAsync(ct);
            var idx = all.FindIndex(x => x.Id == e.Id);
            if (idx >= 0) all[idx] = e; else all.Add(e);
            await SaveAsync(all, ct);
        }
        finally { _lock.Release(); }
    }

    public async Task DeleteAsync(string user, DateTime createdUtc, string id, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var all = await LoadAsync(ct);
            all.RemoveAll(x => x.Id == id);
            await SaveAsync(all, ct);
        }
        finally { _lock.Release(); }
    }

    public async Task<Expense?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var all = await LoadAsync(ct);
        return all.FirstOrDefault(e => e.Id == id);
    }

    public async Task<IReadOnlyList<Expense>> GetMonthAsync(IEnumerable<string> users, int year, int month, CancellationToken ct = default)
    {
        var set = users.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var all = await LoadAsync(ct);
        return all.Where(e => set.Contains(e.User)
                              && e.CreatedUtc.Year == year
                              && e.CreatedUtc.Month == month)
                  .OrderByDescending(e => e.CreatedUtc)
                  .ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetAllAsync(IEnumerable<string> users, CancellationToken ct = default)
    {
        var set = users.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var all = await LoadAsync(ct);
        return all.Where(e => set.Contains(e.User))
                  .OrderByDescending(e => e.CreatedUtc)
                  .ToList();
    }
}
