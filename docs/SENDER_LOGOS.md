# Local sender logos

## Design

SenderAvatar is a presentation-only component used in top senders, all senders, sender details, the filtered table, and message/action previews. SenderLogoService uses the normalized email address and an exact, case-insensitive domain allowlist. It never trusts a display name, guesses a registrable domain, accesses arbitrary URLs, or performs any network calls. Public email providers and unmapped domains show initials. Known subdomains must be explicitly reviewed and mapped. Browser image loading is same-origin, lazy and compatible with the normal static-file cache. A failed image falls back to initials.

The app does not fetch or persist Gmail bodies, images from messages, external tracking pixels, avatars from Google People, or BIMI. No scan or Gmail write behavior changes. Icons are not proof that a message is authenticated, important or safe. Gmail metadata and the displayed email address remain authoritative for selection and actions.

## Assets and rights

The initial catalog contains Google, YouTube, GitHub, Spotify, Netflix, Stripe, Reddit, Medium, Product Hunt, Substack, Notion and Slack. SVG geometry is sourced from [Simple Icons 14.0.0](https://github.com/simple-icons/simple-icons/tree/14.0.0/icons), with the corresponding catalog brand color applied to the path. Only the minimal static path-only SVGs are included. No CDN is used. Source and brand guideline links are recorded in [the pinned upstream metadata](https://github.com/simple-icons/simple-icons/blob/14.0.0/_data/simple-icons.json). Simple Icons' project-level CC0 dedication does not mean every brand logo is free of third-party intellectual property restrictions; see [upstream disclaimer](https://github.com/simple-icons/simple-icons/blob/14.0.0/DISCLAIMER.md). The respective brands retain their rights. Review each brand's current guidelines and obtain any required permission before public/commercial distribution; this catalog is not a claim of endorsement or permission. Remove any asset whose use is not permitted.

Amazon and LinkedIn are intentionally not bundled: they are among the brands excluded by Simple Icons' current contribution guidelines. Unknown senders use initials. Do not fetch them from untrusted favicon services.

To extend the catalog, review the brand's guidelines, pin a trusted source, validate a static SVG with no scripts, embedded resources or external references, put it in wwwroot/images/senders, add an exact domain mapping and a test. Keep the same-origin asset policy. Avoid catch-all provider domains and user-controlled subdomains.

## Verification

Run the unit tests and the existing Playwright demo flow. The demo retains 48 messages per account and contains a clearly synthetic GitHub sender to demonstrate both branded and fallback UI. The test verifies a locally served icon, fallback for unknown senders, sender detail and a blocked image request, with external network requests disabled. The demo is Development-only and does not send any mail.
