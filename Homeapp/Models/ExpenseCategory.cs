namespace Homeapp.Models;

public static class ExpenseCategory
{
    public static readonly IReadOnlyList<CategoryInfo> All =
    [
        new("Groceries",  "🛒"),
        new("Eating out", "🍽️"),
        new("Transport",  "🚗"),
        new("Home",       "🏠"),
        new("Health",     "💊"),
        new("Gifts",      "🎁"),
        new("Fun",        "🎬"),
        new("Bills",      "💡"),
        new("Travel",     "✈️"),
        new("Other",      "❓"),
    ];

    public static string IconFor(string name) =>
        All.FirstOrDefault(c => c.Name == name)?.Icon ?? "❓";

    public sealed record CategoryInfo(string Name, string Icon);
}
