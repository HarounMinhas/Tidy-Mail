using MailboxCleaner.Web.Application.Services;

namespace MailboxCleaner.Web.Application.Cleanup;

/// <summary>A result reported by the current mailbox review session, not a persistent audit log.</summary>
public sealed record MailboxActionReport(MailBulkAction Action, GmailBulkActionResult Result, bool CanRetry, DateTimeOffset CompletedAt);
