namespace MailboxCleaner.Web.Application.DTOs;

public sealed record MailItemDto(
    string Id,
    string SenderEmail,
    string SenderName,
    string Domain,
    string Subject,
    DateTimeOffset? ReceivedAt,
    bool IsRead,
    bool HasAttachment,
    bool IsArchived,
    string Folder,
    bool IsNewsletterLike = false,
    bool IsNotificationLike = false,
    IReadOnlyCollection<string>? LabelIds = null,
    long? SizeEstimate = null);
