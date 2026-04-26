using Azure;
using Azure.Data.Tables;
using Homeapp.Models;

namespace Homeapp.Services;

public sealed class TableStorageExpenseStore : IExpenseStore
{
    private const string TableName = "Expenses";
    private readonly TableClient _table;

    public TableStorageExpenseStore(IConfiguration config)
    {
        var conn = config.GetConnectionString("Storage")
                   ?? throw new InvalidOperationException("ConnectionStrings:Storage is missing.");
        var service = new TableServiceClient(conn);
        service.CreateTableIfNotExists(TableName);
        _table = service.GetTableClient(TableName);
    }

    private static string RowKeyFor(DateTime createdUtc, string id) =>
        $"{(DateTime.MaxValue.Ticks - createdUtc.Ticks):D19}-{id}";

    public Task AddAsync(Expense e, CancellationToken ct = default) =>
        _table.UpsertEntityAsync(ToEntity(e), TableUpdateMode.Replace, ct);

    public Task UpdateAsync(Expense e, CancellationToken ct = default) =>
        _table.UpsertEntityAsync(ToEntity(e), TableUpdateMode.Replace, ct);

    public Task DeleteAsync(string user, DateTime createdUtc, string id, CancellationToken ct = default)
    {
        var pk = $"{user}-{createdUtc:yyyy-MM}";
        var rk = RowKeyFor(createdUtc, id);
        return _table.DeleteEntityAsync(pk, rk, ETag.All, ct);
    }

    public async Task<Expense?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        // Cross-partition scan filtered server-side by stored Id property.
        var filter = $"Id eq '{id.Replace("'", "''")}'";
        await foreach (var entity in _table.QueryAsync<TableEntity>(filter, cancellationToken: ct))
            return FromEntity(entity);
        return null;
    }

    public async Task<IReadOnlyList<Expense>> GetMonthAsync(IEnumerable<string> users, int year, int month, CancellationToken ct = default)
    {
        var result = new List<Expense>();
        foreach (var user in users)
        {
            var pk = $"{user}-{year:D4}-{month:D2}";
            await foreach (var entity in _table.QueryAsync<TableEntity>(e => e.PartitionKey == pk, cancellationToken: ct))
                result.Add(FromEntity(entity));
        }
        return result.OrderByDescending(x => x.CreatedUtc).ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetAllAsync(IEnumerable<string> users, CancellationToken ct = default)
    {
        var set = users.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<Expense>();
        await foreach (var entity in _table.QueryAsync<TableEntity>(cancellationToken: ct))
        {
            var e = FromEntity(entity);
            if (set.Contains(e.User)) result.Add(e);
        }
        return result.OrderByDescending(x => x.CreatedUtc).ToList();
    }

    private static TableEntity ToEntity(Expense e)
    {
        var pk = e.PartitionKey;
        var rk = RowKeyFor(e.CreatedUtc, e.Id);
        return new TableEntity(pk, rk)
        {
            ["Id"] = e.Id,
            ["User"] = e.User,
            ["Amount"] = (double)e.Amount,
            ["Category"] = e.Category,
            ["Note"] = e.Note ?? "",
            ["CreatedUtc"] = e.CreatedUtc,
        };
    }

    private static Expense FromEntity(TableEntity t) => new()
    {
        Id = t.GetString("Id") ?? Guid.NewGuid().ToString("N"),
        User = t.GetString("User") ?? "",
        Amount = (decimal)(t.GetDouble("Amount") ?? 0d),
        Category = t.GetString("Category") ?? "Other",
        Note = string.IsNullOrEmpty(t.GetString("Note")) ? null : t.GetString("Note"),
        CreatedUtc = t.GetDateTime("CreatedUtc") ?? DateTime.UtcNow,
    };
}
