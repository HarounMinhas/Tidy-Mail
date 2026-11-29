using System.Net.Mail;
using MailboxCleaner.Web.Application.DTOs;
using MailboxCleaner.Web.Application.Queries;
using MailboxCleaner.Web.Application.Sorting;
using MailboxCleaner.Web.Infrastructure.Google;
using MailboxCleaner.Web.Application.Cleanup;
using MailboxCleaner.Web.Application.MailboxScanning;

namespace MailboxCleaner.Web.Application.Services;

public sealed class SenderOverviewService : ISenderOverviewService
{
    private readonly IGmailClient _gmailClient;
    private readonly IMailboxMetadataStore? _metadataStore;
    private readonly GmailBulkActionService? _bulkActionService;
    private readonly IUserMailboxKeyProvider? _userMailboxKeyProvider;
    private readonly MailboxUserContext? _mailboxUserContext;
    private readonly MailboxOperationCoordinator _coordinator;

    public SenderOverviewService(ISenderAggregationService aggregationService, IGmailClient gmailClient)
    {
        _gmailClient = gmailClient;
        _coordinator = new MailboxOperationCoordinator();
    }

    public SenderOverviewService(ISenderAggregationService aggregationService, IGmailClient gmailClient, IMailboxMetadataStore metadataStore, GmailBulkActionService bulkActionService, IUserMailboxKeyProvider userMailboxKeyProvider, MailboxUserContext mailboxUserContext, MailboxOperationCoordinator? coordinator = null)
    {
        _gmailClient = gmailClient;
        _metadataStore = metadataStore;
        _bulkActionService = bulkActionService;
        _userMailboxKeyProvider = userMailboxKeyProvider;
        _mailboxUserContext = mailboxUserContext;
        _coordinator = coordinator ?? new MailboxOperationCoordinator();
    }

    public async Task<IReadOnlyList<SenderStatDto>> GetOverviewAsync(GetSenderOverviewQuery query, CancellationToken cancellationToken)
    {
        var messages = await GetMailItemsAsync(cancellationToken);
        IEnumerable<SenderStatDto> results = messages.GroupBy(message => message.SenderEmail, StringComparer.OrdinalIgnoreCase).Select(group =>
        {
            var first = group.First();
            var dates = group.Select(message => message.ReceivedAt).Where(date => date.HasValue).Select(date => date!.Value).ToList();
            return new SenderStatDto(first.SenderEmail, first.SenderName, group.Count(), first.Domain, dates.Count > 0 ? dates.Max() : null, dates.Count > 0 ? dates.Min() : null);
        });

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            results = results.Where(dto => dto.Email.Contains(term, StringComparison.OrdinalIgnoreCase) || dto.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(query.DomainFilter)) results = results.Where(dto => dto.Domain.Equals(query.DomainFilter, StringComparison.OrdinalIgnoreCase));
        if (query.NoreplyOnly) results = results.Where(dto => dto.Email.Contains("noreply", StringComparison.OrdinalIgnoreCase));

        results = query.SortOption switch
        {
            SenderSortOption.CountAsc => results.OrderBy(dto => dto.Count).ThenBy(dto => dto.Email),
            SenderSortOption.SenderNameAsc => results.OrderBy(dto => dto.Name).ThenBy(dto => dto.Email),
            SenderSortOption.SenderNameDesc => results.OrderByDescending(dto => dto.Name).ThenBy(dto => dto.Email),
            SenderSortOption.EmailAsc => results.OrderBy(dto => dto.Email),
            SenderSortOption.EmailDesc => results.OrderByDescending(dto => dto.Email),
            SenderSortOption.NewestMessageAsc => results.OrderBy(dto => dto.NewestMessage),
            SenderSortOption.NewestMessageDesc => results.OrderByDescending(dto => dto.NewestMessage),
            SenderSortOption.OldestMessageAsc => results.OrderBy(dto => dto.OldestMessage),
            SenderSortOption.OldestMessageDesc => results.OrderByDescending(dto => dto.OldestMessage),
            _ => results.OrderByDescending(dto => dto.Count).ThenBy(dto => dto.Email)
        };
        return results.ToList();
    }

    public async Task<IReadOnlyList<MailItemDto>> GetMailItemsAsync(CancellationToken cancellationToken)
    {
        var userKey = GetUserKey();
        var cachedMetadata = _metadataStore is null ? Array.Empty<MailboxMetadata>() : await _metadataStore.GetMetadataAsync(userKey, cancellationToken);
        var scan = _metadataStore is null ? null : await _metadataStore.GetCurrentScanAsync(userKey, cancellationToken);
        var hasLocalSnapshot = cachedMetadata.Count > 0 || scan?.Status == MailboxScanStatus.Completed;
        var metadataItems = hasLocalSnapshot
            ? cachedMetadata.Select(ToGmailMetadata).ToList()
            : await _gmailClient.FetchMessageMetadataAsync(cancellationToken);
        // Label names must be available even when message metadata came from local cache.
        var labelsById = (await _gmailClient.FetchLabelsAsync(cancellationToken))
            .GroupBy(label => label.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        return metadataItems.Select(item =>
        {
            var (email, name) = ParseSender(item.FromHeader);
            var domain = email.Contains('@') ? email.Split('@')[^1] : string.Empty;
            var newsletter = !string.IsNullOrWhiteSpace(item.ListUnsubscribe)
                || string.Equals(item.Precedence, "bulk", StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.Precedence, "list", StringComparison.OrdinalIgnoreCase);
            var notification = email.Contains("notify", StringComparison.OrdinalIgnoreCase)
                || email.Contains("notification", StringComparison.OrdinalIgnoreCase)
                || item.Subject.Contains("alert", StringComparison.OrdinalIgnoreCase)
                || item.Subject.Contains("notification", StringComparison.OrdinalIgnoreCase);
            return new MailItemDto(item.Id, email, name, domain, item.Subject, item.ReceivedAt,
                item.IsRead, item.HasAttachment, !item.Labels.Contains("INBOX", StringComparer.OrdinalIgnoreCase),
                ResolvePrimaryFolder(item.Labels, labelsById), newsletter, notification, item.Labels, item.SizeEstimate);
        }).ToList();
    }

    /// <summary>Re-read Gmail after an uncertain partial mutation, not just local cache.</summary>
    public async Task<IReadOnlyList<MailItemDto>> ReconcileMailItemsAsync(CancellationToken cancellationToken)
    {
        var userKey = GetUserKey();
        using var operation = await _coordinator.EnterAsync(userKey, cancellationToken);
        var liveMetadata = await _gmailClient.FetchMessageMetadataAsync(true, null, cancellationToken);
        if (_metadataStore is not null)
            await _metadataStore.ReplaceMetadataAsync(userKey, liveMetadata.Select(MailboxScanService.Map), cancellationToken);
        return await GetMailItemsAsync(cancellationToken);
    }

    public Task<IReadOnlyList<GmailLabel>> GetLabelsAsync(CancellationToken cancellationToken) => _gmailClient.FetchLabelsAsync(cancellationToken);

    // Preserve the original service API for existing callers and tests.
    public async Task ApplyActionAsync(MailBulkAction action, IReadOnlyCollection<string> messageIds,
        string? labelId, string? newLabelName, CancellationToken cancellationToken)
    {
        var result = await ApplyActionWithResultAsync(action, messageIds, labelId, newLabelName, cancellationToken);
        if (result.RequiresReconciliation)
            throw new GmailOperationException(
                $"Gmail accepted {result.TotalSucceeded} of {result.TotalRequested}; " +
                $"{result.TotalFailed} rejected and {result.TotalUnknown} uncertain. Review before retrying.",
                new InvalidOperationException(string.Join("; ", result.ErrorMessages)));
    }

    public async Task<GmailBulkActionResult> ApplyActionWithResultAsync(MailBulkAction action,
        IReadOnlyCollection<string> messageIds, string? labelId, string? newLabelName,
        CancellationToken cancellationToken)
    {
        if (_bulkActionService is not null)
        {
            return await _bulkActionService.ApplyAsync(GetUserKey(),
                GmailBulkActionService.FromLegacyAction(action), messageIds,
                labelId, newLabelName, cancellationToken);
        }

        // Compatibility path used by tests; production calls GmailBulkActionService.
        var ids = messageIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (ids.Count == 0) return GmailBulkActionResult.Empty;

        var targetLabelId = labelId;
        if (action is MailBulkAction.Move or MailBulkAction.AddLabel)
        {
            if (!string.IsNullOrWhiteSpace(newLabelName))
                targetLabelId = (await _gmailClient.CreateLabelAsync(newLabelName, cancellationToken)).Id;
            if (string.IsNullOrWhiteSpace(targetLabelId))
                throw new ArgumentException("A Gmail label is required.", nameof(labelId));
        }

        var result = action switch
        {
            MailBulkAction.Delete => await _gmailClient.TrashMessagesAsync(ids, cancellationToken),
            MailBulkAction.Archive => await _gmailClient.ArchiveMessagesAsync(ids, cancellationToken),
            MailBulkAction.MarkRead => await _gmailClient.MarkMessagesReadAsync(ids, cancellationToken),
            MailBulkAction.MarkUnread => await _gmailClient.MarkMessagesUnreadAsync(ids, cancellationToken),
            MailBulkAction.Move => await _gmailClient.MoveMessagesToLabelAsync(ids, targetLabelId!, cancellationToken),
            MailBulkAction.AddLabel => await _gmailClient.AddLabelToMessagesAsync(ids, targetLabelId!, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
        };
        return new GmailBulkActionResult(ids.Count, result.TotalSucceeded, result.TotalFailed,
            result.FailedMessageIds, result.ErrorMessages, result.UnknownMessageIds, targetLabelId);
    }

    private string GetUserKey() => _mailboxUserContext?.CurrentUserKey ?? _userMailboxKeyProvider?.GetCurrentUserKey() ?? "legacy-test-session";

    private static GmailMessageMetadata ToGmailMetadata(MailboxMetadata item)
    {
        var fromHeader = string.IsNullOrWhiteSpace(item.FromName) || item.FromName.Equals(item.FromEmail, StringComparison.OrdinalIgnoreCase)
            ? item.FromEmail
            : $"{item.FromName} <{item.FromEmail}>";
        return new GmailMessageMetadata(item.MessageId, fromHeader, item.Subject, item.ReceivedAt, item.IsRead, item.HasAttachment, item.Labels, item.ThreadId, item.SizeEstimate, item.ListUnsubscribe, item.Precedence, item.ScannedAt);
    }

    private static string ResolvePrimaryFolder(IReadOnlyCollection<string> labels, IReadOnlyDictionary<string, GmailLabel> labelsById)
    {
        if (labels.Contains("TRASH", StringComparer.OrdinalIgnoreCase)) return "Trash";
        if (labels.Contains("SPAM", StringComparer.OrdinalIgnoreCase)) return "Spam";
        if (labels.Contains("DRAFT", StringComparer.OrdinalIgnoreCase)) return "Draft";
        if (labels.Contains("INBOX", StringComparer.OrdinalIgnoreCase)) return "Inbox";

        var userLabel = labels
            .Select(labelId => labelsById.TryGetValue(labelId, out var gmailLabel) ? gmailLabel : new GmailLabel(labelId, labelId, IsSystemLabel(labelId)))
            .FirstOrDefault(label => !label.IsSystemLabel && !string.IsNullOrWhiteSpace(label.Name));
        if (userLabel is not null) return userLabel.Name;

        var systemLabel = labels.FirstOrDefault(label => label.Equals("TRASH", StringComparison.OrdinalIgnoreCase) || label.Equals("SPAM", StringComparison.OrdinalIgnoreCase) || label.Equals("SENT", StringComparison.OrdinalIgnoreCase) || label.Equals("DRAFT", StringComparison.OrdinalIgnoreCase));
        return systemLabel?.ToLowerInvariant() switch { "trash" => "Trash", "spam" => "Spam", "sent" => "Sent", "draft" => "Draft", _ => "Archive" };
    }

    private static bool IsSystemLabel(string label) => label.Equals("UNREAD", StringComparison.OrdinalIgnoreCase)
        || label.Equals("SENT", StringComparison.OrdinalIgnoreCase)
        || label.Equals("DRAFT", StringComparison.OrdinalIgnoreCase)
        || label.Equals("TRASH", StringComparison.OrdinalIgnoreCase)
        || label.Equals("SPAM", StringComparison.OrdinalIgnoreCase)
        || label.Equals("STARRED", StringComparison.OrdinalIgnoreCase)
        || label.Equals("IMPORTANT", StringComparison.OrdinalIgnoreCase)
        || label.Equals("INBOX", StringComparison.OrdinalIgnoreCase)
        || label.Equals("CATEGORY_PERSONAL", StringComparison.OrdinalIgnoreCase)
        || label.Equals("CATEGORY_SOCIAL", StringComparison.OrdinalIgnoreCase)
        || label.Equals("CATEGORY_PROMOTIONS", StringComparison.OrdinalIgnoreCase)
        || label.Equals("CATEGORY_UPDATES", StringComparison.OrdinalIgnoreCase)
        || label.Equals("CATEGORY_FORUMS", StringComparison.OrdinalIgnoreCase);

    private static (string Email, string Name) ParseSender(string header)
    {
        try { var mailAddress = new MailAddress(header); return (mailAddress.Address, string.IsNullOrWhiteSpace(mailAddress.DisplayName) ? mailAddress.Address : mailAddress.DisplayName); }
        catch { var fallback = header.Trim(); return (fallback, fallback); }
    }
}
