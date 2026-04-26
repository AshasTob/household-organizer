using System.Text.Json;
using Homeapp.Models;

namespace Homeapp.Services;

public sealed class JsonFileEventStore : IEventStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonFileEventStore(IWebHostEnvironment env)
    {
        var dir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "events.json");
    }

    private async Task<List<Event>> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(_path)) return new();
        await using var fs = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<List<Event>>(fs, cancellationToken: ct) ?? new();
    }

    private async Task SaveAsync(List<Event> all, CancellationToken ct)
    {
        var tmp = _path + ".tmp";
        await using (var fs = File.Create(tmp))
            await JsonSerializer.SerializeAsync(fs, all, new JsonSerializerOptions { WriteIndented = true }, ct);
        File.Move(tmp, _path, overwrite: true);
    }

    public async Task AddAsync(Event ev, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try { var all = await LoadAsync(ct); all.Add(ev); await SaveAsync(all, ct); }
        finally { _lock.Release(); }
    }

    public async Task UpdateAsync(Event ev, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var all = await LoadAsync(ct);
            var idx = all.FindIndex(x => x.Id == ev.Id);
            if (idx >= 0) all[idx] = ev; else all.Add(ev);
            await SaveAsync(all, ct);
        }
        finally { _lock.Release(); }
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try { var all = await LoadAsync(ct); all.RemoveAll(x => x.Id == id); await SaveAsync(all, ct); }
        finally { _lock.Release(); }
    }

    public async Task<Event?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var all = await LoadAsync(ct);
        return all.FirstOrDefault(e => e.Id == id);
    }

    public async Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken ct = default)
    {
        var all = await LoadAsync(ct);
        return all.OrderBy(e => e.When.HasValue ? 0 : 1)
                  .ThenBy(e => e.When ?? DateTime.MaxValue)
                  .ToList();
    }
}
