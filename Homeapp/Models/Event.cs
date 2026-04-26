namespace Homeapp.Models;

public sealed class Event
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Title { get; set; } = "";

    /// <summary>Optional scheduled time (UTC). Null = "no date yet" / inbox.</summary>
    public DateTime? When { get; set; }

    /// <summary>A configured user name, or "Both" for shared events.</summary>
    public string Owner { get; set; } = "Both";

    public string? Note { get; set; }

    public string CreatedBy { get; set; } = "";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public static class EventOwner
{
    /// <summary>Sentinel value meaning "shared between all users".</summary>
    public const string Both = "Both";

    /// <summary>
    /// An owner is valid if it's a non-empty string. We don't validate against the
    /// configured user list here because the model layer should not depend on auth config;
    /// the UI / API are responsible for offering a sensible set of choices.
    /// </summary>
    public static bool IsValid(string owner) => !string.IsNullOrWhiteSpace(owner);
}
