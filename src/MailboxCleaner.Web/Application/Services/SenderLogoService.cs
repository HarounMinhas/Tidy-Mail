using System.Globalization;
using System.Net.Mail;

namespace MailboxCleaner.Web.Application.Services;

/// <summary>Presentation only. A matching domain is not proof of sender authentication.</summary>
public sealed record SenderAvatarInfo(string? LogoPath, string Initials, int PaletteIndex);

/// <summary>
/// Resolves only bundled, explicitly mapped assets. No HTTP, DNS, message-body reads,
/// arbitrary filesystem paths, or per-user caches are involved.
/// </summary>
public static class SenderLogoService
{
    private static readonly IReadOnlyDictionary<string, string> LogoByDomain =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["google.com"] = "google",
            ["accounts.google.com"] = "google",
            ["youtube.com"] = "youtube",
            ["github.com"] = "github",
            ["notifications.github.com"] = "github",
            ["spotify.com"] = "spotify",
            ["netflix.com"] = "netflix",
            ["stripe.com"] = "stripe",
            ["reddit.com"] = "reddit",
            ["medium.com"] = "medium",
            ["producthunt.com"] = "producthunt",
            ["substack.com"] = "substack",
            ["notion.so"] = "notion",
            ["notion.com"] = "notion",
            ["slack.com"] = "slack"
        };

    public static SenderAvatarInfo Resolve(string? senderEmail, string? senderName)
    {
        var email = senderEmail?.Trim() ?? string.Empty;
        var name = senderName?.Trim() ?? string.Empty;
        string? path = null;
        string? localPart = null;

        // Only accept the normalized address, never an address hidden in a display name.
        // Match entire, explicitly allowed domains, not substring or suffix guesses.
        if (MailAddress.TryCreate(email, out var address) &&
            string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            localPart = address.User;
            if (LogoByDomain.TryGetValue(address.Host, out var slug))
                path = $"images/senders/{slug}.svg";
        }

        var initials = GetInitials(name.Contains('@') ? localPart : name);
        if (initials.Length == 0)
            initials = GetInitials(localPart);

        // A small fixed palette, stable across process restarts and casing.
        // Never inject sender-controlled CSS or derive an asset path from an email.
        var key = string.IsNullOrEmpty(email) ? name : email;
        uint hash = 2166136261;
        foreach (var character in key.ToUpperInvariant())
            hash = unchecked((hash ^ character) * 16777619);

        return new SenderAvatarInfo(path, initials.Length == 0 ? "?" : initials, (int)(hash % 6));
    }

    private static string GetInitials(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var parts = value.Split(new[] { ' ', '\t', '\r', '\n', '.', '-', '_' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var initials = new List<string>(2);
        foreach (var part in parts)
        {
            var elements = StringInfo.GetTextElementEnumerator(part);
            while (elements.MoveNext())
            {
                var element = elements.GetTextElement();
                if (char.IsLetterOrDigit(element, 0) || char.IsSurrogatePair(element, 0))
                {
                    initials.Add(element.ToUpperInvariant());
                    break;
                }
            }
            if (initials.Count == 2) break;
        }
        return string.Concat(initials);
    }
}
