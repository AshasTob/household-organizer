namespace Homeapp.Models;

public sealed class Expense
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string User { get; set; } = "";
    public decimal Amount { get; set; }
    public string Category { get; set; } = "Other";
    public string? Note { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public string PartitionKey => $"{User}-{CreatedUtc:yyyy-MM}";
}
