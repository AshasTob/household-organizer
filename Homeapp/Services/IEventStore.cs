using Homeapp.Models;

namespace Homeapp.Services;

public interface IEventStore
{
    Task AddAsync(Event ev, CancellationToken ct = default);
    Task UpdateAsync(Event ev, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<Event?> GetByIdAsync(string id, CancellationToken ct = default);

    /// <summary>All events. Caller filters by date range / owner.</summary>
    Task<IReadOnlyList<Event>> GetAllAsync(CancellationToken ct = default);
}
