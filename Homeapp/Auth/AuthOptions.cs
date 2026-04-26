namespace Homeapp.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Sentinel owner value meaning "shared between everyone".</summary>
    public const string BothOwner = "Both";

    public List<UserCredential> Users { get; set; } = new();

    /// <summary>Zero-based index of a configured user by name, or -1 if not found.</summary>
    public int IndexOf(string name)
    {
        for (int i = 0; i < Users.Count; i++)
        {
            if (string.Equals(Users[i].Name, name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Maps an owner / user identifier to a stable CSS modifier class:
    /// <c>"both"</c> for the shared sentinel, otherwise <c>"user-{n}"</c> based on
    /// the user's position in <see cref="Users"/>. Unknown names fall back to <c>"both"</c>.
    /// </summary>
    public string CssClassFor(string ownerOrUser)
    {
        if (string.IsNullOrWhiteSpace(ownerOrUser) ||
            string.Equals(ownerOrUser, BothOwner, StringComparison.OrdinalIgnoreCase))
            return "both";
        var idx = IndexOf(ownerOrUser);
        return idx >= 0 ? $"user-{idx + 1}" : "both";
    }

    /// <summary>Toggle-button variant of <see cref="CssClassFor"/>: <c>tog-both</c> / <c>tog-user-N</c>.</summary>
    public string ToggleClassFor(string ownerOrUser) => "tog-" + CssClassFor(ownerOrUser);

    /// <summary>All configured user names, in configuration order.</summary>
    public string[] AllUserNames() => Users.Select(u => u.Name).ToArray();
}

public sealed class UserCredential
{
    public string Name { get; set; } = "";
    public string Password { get; set; } = "";

    /// <summary>Optional emoji shown on the login tile. Purely cosmetic.</summary>
    public string? Emoji { get; set; }
}
