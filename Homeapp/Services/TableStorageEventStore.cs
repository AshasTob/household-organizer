using Azure;
using Azure.Data.Tables;
using Homeapp.Models;

namespace Homeapp.Services;

public sealed class TableStorageEventStore : IEventStore
{
    private const string TableName = "Events";
    private const string PartitionKey = "Event"; // single partition; trivial volume
    private readonly TableClient _table;

    public TableStorageEventStore(IConfiguration config)
    {
        var conn = config.GetConnectionString("Storage")
                   ?? throw new InvalidOperationException("ConnectionStrings:Storage is missing.");
        var service = new TableServiceClient(conn);
        service.CreateTableIfNotExists(TableName);
        _table = service.GetTableClient(TableName);
    }

    public Task AddAsync(Event ev, CancellationToken ct = default) =>
        _table.UpsertEntityAsync(ToEntity(ev), TableUpdateMode.Replace, ct);

    public Task UpdateAsync(Event ev, CancellationToken ct = default) =>
        _table.UpsertEntityAsync(ToEntity(ev), TableUpdateMode.Replace, ct);

    public Task DeleteAsync(string id, CancellationToken ct = default) =>
        _table.DeleteEntityAsync(PartitionKey, id, ETag.All, ct);

    public async Task<Event?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        try
        {
            var resp = await _table.GetEntityAsync<TableEntity>(PartitionKey, id, cancellationToken: ct);
            return FromEntity(resp.Value);
        }
        catch (RequestFailedException ex) when (ex.Status == 404) { return null; }
    }

    public async Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken ct = default)
    {
        var result = new List<Event>();
        await foreach (var e in _table.QueryAsync<TableEntity>(x => x.PartitionKey == PartitionKey, cancellationToken: ct))
            result.Add(FromEntity(e));
        return result.OrderBy(e => e.When.HasValue ? 0 : 1)
                     .ThenBy(e => e.When ?? DateTime.MaxValue)
                     .ToList();
    }

    private static TableEntity ToEntity(Event e) => new(PartitionKey, e.Id)
    {
        ["Title"] = e.Title,
        ["WhenUtc"] = e.When,
        ["Owner"] = e.Owner,
        ["Note"] = e.Note ?? "",
        ["CreatedBy"] = e.CreatedBy,
        ["CreatedUtc"] = e.CreatedUtc,
    };

    private static Event FromEntity(TableEntity t) => new()
    {
        Id = t.RowKey,
        Title = t.GetString("Title") ?? "",
        When = t.GetDateTime("WhenUtc"),
        Owner = t.GetString("Owner") ?? "Both",
        Note = string.IsNullOrEmpty(t.GetString("Note")) ? null : t.GetString("Note"),
        CreatedBy = t.GetString("CreatedBy") ?? "",
        CreatedUtc = t.GetDateTime("CreatedUtc") ?? DateTime.UtcNow,
    };
}
