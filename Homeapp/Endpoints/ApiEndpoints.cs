using Homeapp.Auth;
using Homeapp.Models;
using Homeapp.Services;
using Microsoft.Extensions.Options;

namespace Homeapp.Endpoints;

public static class ApiEndpoints
{
    public sealed record CreateExpenseRequest(decimal Amount, string Category, string? Note);
    public sealed record UpdateExpenseRequest(decimal Amount, string Category, string? Note);
    public sealed record StatsResponse(decimal Total, int Count, IReadOnlyList<CategoryTotal> ByCategory);
    public sealed record CategoryTotal(string Category, string Icon, decimal Total);

    public enum Scope { Month, All }

    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        // ----- Expenses -----
        var expenses = api.MapGroup("/expenses").WithTags("Expenses");

        expenses.MapGet("/", async (
            IExpenseStore store,
            IOptions<AuthOptions> authOptions,
            Scope scope = Scope.Month,
            string user = "Both",
            CancellationToken ct = default) =>
        {
            var users = ResolveUsers(user, authOptions.Value);
            var data = scope == Scope.All
                ? await store.GetAllAsync(users, ct)
                : await store.GetMonthAsync(users, DateTime.UtcNow.Year, DateTime.UtcNow.Month, ct);
            return Results.Ok(data);
        })
        .WithSummary("List expenses.")
        .WithDescription("`scope`=Month|All, `user`=Both or any configured user name.")
        .Produces<IReadOnlyList<Expense>>(StatusCodes.Status200OK);

        expenses.MapPost("/", async (
            CreateExpenseRequest body,
            HttpContext ctx,
            IExpenseStore store,
            CancellationToken ct) =>
        {
            var name = ctx.User.Identity?.Name;
            if (string.IsNullOrEmpty(name)) return Results.Unauthorized();
            if (body.Amount <= 0) return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["amount"] = ["Amount must be greater than zero."]
            });
            if (!ExpenseCategory.All.Any(c => c.Name == body.Category))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["category"] = ["Unknown category."]
                });

            var expense = new Expense
            {
                User = name,
                Amount = body.Amount,
                Category = body.Category,
                Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim(),
                CreatedUtc = DateTime.UtcNow,
            };
            await store.AddAsync(expense, ct);
            return Results.Created($"/api/expenses/{expense.Id}", expense);
        })
        .WithSummary("Create a new expense for the current user.")
        .Produces<Expense>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        expenses.MapPut("/{id}", async (
            string id,
            UpdateExpenseRequest body,
            HttpContext ctx,
            IExpenseStore store,
            CancellationToken ct) =>
        {
            var name = ctx.User.Identity?.Name;
            var existing = await store.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();
            if (!string.Equals(existing.User, name, StringComparison.OrdinalIgnoreCase))
                return Results.Forbid();

            existing.Amount = body.Amount;
            existing.Category = body.Category;
            existing.Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim();
            await store.UpdateAsync(existing, ct);
            return Results.Ok(existing);
        })
        .WithSummary("Update one of your own expenses.")
        .Produces<Expense>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status403Forbidden);

        expenses.MapDelete("/{id}", async (
            string id,
            HttpContext ctx,
            IExpenseStore store,
            CancellationToken ct) =>
        {
            var name = ctx.User.Identity?.Name;
            var existing = await store.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();
            if (!string.Equals(existing.User, name, StringComparison.OrdinalIgnoreCase))
                return Results.Forbid();

            await store.DeleteAsync(existing.User, existing.CreatedUtc, existing.Id, ct);
            return Results.NoContent();
        })
        .WithSummary("Delete one of your own expenses.")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status403Forbidden);

        // ----- Stats -----
        var stats = api.MapGroup("/stats").WithTags("Stats");

        stats.MapGet("/", async (
            IExpenseStore store,
            IOptions<AuthOptions> authOptions,
            Scope scope = Scope.Month,
            string user = "Both",
            CancellationToken ct = default) =>
        {
            var users = ResolveUsers(user, authOptions.Value);
            var data = scope == Scope.All
                ? await store.GetAllAsync(users, ct)
                : await store.GetMonthAsync(users, DateTime.UtcNow.Year, DateTime.UtcNow.Month, ct);

            var byCat = data.GroupBy(e => e.Category)
                            .Select(g => new CategoryTotal(g.Key, ExpenseCategory.IconFor(g.Key), g.Sum(x => x.Amount)))
                            .OrderByDescending(t => t.Total)
                            .ToList();

            return Results.Ok(new StatsResponse(data.Sum(e => e.Amount), data.Count, byCat));
        })
        .WithSummary("Get aggregated stats.")
        .Produces<StatsResponse>(StatusCodes.Status200OK);

        // ----- Reference data -----
        api.MapGet("/categories", () => Results.Ok(ExpenseCategory.All))
           .WithTags("Reference")
           .WithSummary("List of available expense categories.")
           .AllowAnonymous();

        // ----- Events -----
        var events = api.MapGroup("/events").WithTags("Events");

        events.MapGet("/", async (
            IEventStore store,
            DateTime? from = null,
            DateTime? to = null,
            string? owner = null,
            CancellationToken ct = default) =>
        {
            var all = await store.GetAllAsync(ct);

            IEnumerable<Event> filtered = all;
            if (from.HasValue) filtered = filtered.Where(e => !e.When.HasValue || e.When >= from.Value);
            if (to.HasValue)   filtered = filtered.Where(e => !e.When.HasValue || e.When <  to.Value);
            // owner: "Both" (default) = no filter; any configured user name = events involving that user (their own + shared).
            if (!string.IsNullOrEmpty(owner) && owner != "Both")
                filtered = filtered.Where(e => e.Owner == owner || e.Owner == "Both");

            return Results.Ok(filtered.ToList());
        })
        .WithSummary("List events.")
        .WithDescription("Optional `from`/`to` (UTC) filters scheduled events to a window. Events with no date are always included. `owner`=Both or any configured user name (default Both = everything).")
        .Produces<IReadOnlyList<Event>>(StatusCodes.Status200OK);

        events.MapPost("/", async (
            CreateEventRequest body,
            HttpContext ctx,
            IEventStore store,
            CancellationToken ct) =>
        {
            var name = ctx.User.Identity?.Name;
            if (string.IsNullOrEmpty(name)) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(body.Title))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["title"] = ["Title is required."] });
            if (!EventOwner.IsValid(body.Owner))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["owner"] = ["Owner must be a configured user name or \"Both\"."] });

            var ev = new Event
            {
                Title = body.Title.Trim(),
                When = body.When,
                Owner = body.Owner,
                Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim(),
                CreatedBy = name,
                CreatedUtc = DateTime.UtcNow,
            };
            await store.AddAsync(ev, ct);
            return Results.Created($"/api/events/{ev.Id}", ev);
        })
        .WithSummary("Create a new event.")
        .Produces<Event>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        events.MapPut("/{id}", async (
            string id,
            UpdateEventRequest body,
            IEventStore store,
            CancellationToken ct) =>
        {
            var existing = await store.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();
            if (string.IsNullOrWhiteSpace(body.Title))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["title"] = ["Title is required."] });
            if (!EventOwner.IsValid(body.Owner))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["owner"] = ["Owner must be a configured user name or \"Both\"."] });

            existing.Title = body.Title.Trim();
            existing.When = body.When;
            existing.Owner = body.Owner;
            existing.Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim();
            await store.UpdateAsync(existing, ct);
            return Results.Ok(existing);
        })
        .WithSummary("Update an event. Anyone can edit any event (it's a shared household).")
        .Produces<Event>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem();

        events.MapDelete("/{id}", async (string id, IEventStore store, CancellationToken ct) =>
        {
            var existing = await store.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();
            await store.DeleteAsync(id, ct);
            return Results.NoContent();
        })
        .WithSummary("Delete an event.")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record CreateEventRequest(string Title, DateTime? When, string Owner, string? Note);
    public sealed record UpdateEventRequest(string Title, DateTime? When, string Owner, string? Note);

    private static string[] ResolveUsers(string user, AuthOptions options)
    {
        if (string.IsNullOrWhiteSpace(user) ||
            string.Equals(user, AuthOptions.BothOwner, StringComparison.OrdinalIgnoreCase))
        {
            return options.AllUserNames();
        }
        return [user];
    }
}
