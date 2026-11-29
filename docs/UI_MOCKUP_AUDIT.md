# Mockup-aligned UI: implementation and audit checklist

Reference: eight supplied Tidy-Mail designs (mailbox overview, scan, sender details, filtered results, suggestions, action preview, move to label, action completed).

## Implementation

| Reference | Implementation | Evidence to check |
| --- | --- | --- |
| Shared shell | MailboxWorkspace, TmIcon, WorkspaceLayout | Sticky sidebar, topbar, six navigation sections, local assets |
| Mailbox overview | MailboxDashboard, MailboxStatCards | Four live statistics, top senders, suggestions and metadata preview |
| Scan | MailboxScan, ScanProgressBar | Real scanned/discovered counts, progress, cancellation, diagnostic logging |
| Sender details | SenderOverview with exact sender scope | Five sender statistics, real matching messages, safe actions |
| Filtered results | SenderOverview | Flat metadata table, applied filter chips, pagination, selection across pages |
| Suggestions | MailboxDashboard | Unique affected count, explanation, risk, preview |
| Action preview | SenderOverview, local dialog script | Affected count, top senders, filters, sample, confirmation and additional warnings |
| Move / add label | SenderOverview | Existing and new label modes, no changes until confirmation |
| Action completed | MailboxDashboard, MailboxActionReport | Acknowledged/rejected/uncertain results, latest snapshot, safe retry, session history |

## Deliberate differences from the designs

- Real sender initials instead of guessed logos; no external image service.
- Real scan counts and pages, no fabricated remaining-time estimate. Keep the scan page open while scanning.
- The right-side notes are concise user guidance, not internal design annotations.
- All statistics use the metadata snapshot. Archiving does not imply a reduction in total mailbox messages.
- Gmail may not return a separate reason per rejected ID; do not fabricate individual failure reasons.
- Action history is limited to the current dashboard session, not a durable audit log.
- No fake email snippets, message bodies, or invented attachment size. Message size is an estimate of the entire email.

## Validation

The browser test exercises the eight screens using two isolated demo accounts, captures screenshots and verifies local CSS with external requests blocked. It checks exact sender scoping, local filters, pagination, label selection without saving, cancellation, explicit Trash confirmation, action reporting and account isolation. It also checks mobile horizontal overflow.

Run the repository's .NET build, unit/integration tests and Playwright demo test before merging. Inspect the screenshots from the GitHub Actions browser artifact at 1408 × 1056 and the mobile viewport. This document records implementation coverage, not a claim that a CI run or pixel comparison has passed.
