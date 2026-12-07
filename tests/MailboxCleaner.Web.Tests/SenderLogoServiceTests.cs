using MailboxCleaner.Web.Application.Services;
using Xunit;

namespace MailboxCleaner.Web.Tests;

public sealed class SenderLogoServiceTests
{
    [Theory]
    [InlineData("no-reply@accounts.google.com", "google")]
    [InlineData("NOTIFICATIONS@GITHUB.COM", "github")]
    [InlineData("notifications@notifications.github.com", "github")]
    [InlineData("info@youtube.com", "youtube")]
    [InlineData("news@spotify.com", "spotify")]
    [InlineData("info@netflix.com", "netflix")]
    [InlineData("receipts@stripe.com", "stripe")]
    [InlineData("info@reddit.com", "reddit")]
    [InlineData("digest@medium.com", "medium")]
    [InlineData("hello@producthunt.com", "producthunt")]
    [InlineData("news@substack.com", "substack")]
    [InlineData("team@notion.so", "notion")]
    [InlineData("team@notion.com", "notion")]
    [InlineData("team@slack.com", "slack")]
    public void KnownDomainsResolveOnlyBundledAssets(string email, string slug)
    {
        Assert.Equal($"images/senders/{slug}.svg", SenderLogoService.Resolve(email, "Sender").LogoPath);
    }

    [Theory]
    [InlineData("personal@gmail.com")]
    [InlineData("personal@outlook.com")]
    [InlineData("sender@google.com.evil.example")]
    [InlineData("sender@evilgoogle.com")]
    [InlineData("sender@unknown.google.com")]
    [InlineData("sender@github.io")]
    [InlineData("sender@some-publication.substack.com")]
    [InlineData("Google <sender@google.com>")]
    [InlineData("sender@google.com/../../other")]
    [InlineData("not an address")]
    [InlineData("")]
    [InlineData(null)]
    public void UnknownOrMalformedAddressNeverResolvesBrand(string? email)
    {
        // Even a spoofed display name must not determine a logo.
        var result = SenderLogoService.Resolve(email, "Google");
        Assert.Null(result.LogoPath);
        Assert.Equal("G", result.Initials);
        Assert.InRange(result.PaletteIndex, 0, 5);
    }

    [Theory]
    [InlineData("jane@example.test", "Jane Doe", "JD")]
    [InlineData("john.doe@example.test", "", "JD")]
    [InlineData("john.doe@example.test", "john.doe@example.test", "JD")]
    [InlineData("sender@example.test", "Élodie Noël", "ÉN")]
    [InlineData(null, null, "?")]
    [InlineData("", "  ", "?")]
    public void FallbackInitialsAreDeterministic(string? email, string? name, string initials)
    {
        Assert.Equal(initials, SenderLogoService.Resolve(email, name).Initials);
    }

    [Fact]
    public void FallbackColorIsStableAcrossCaseAndDisplayNameChanges()
    {
        var first = SenderLogoService.Resolve(" Jane@Example.test ", "Jane");
        var second = SenderLogoService.Resolve("jane@example.test", "A different name");
        Assert.Equal(first.PaletteIndex, second.PaletteIndex);
    }
}
