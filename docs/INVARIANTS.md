1. Template generation works fully offline. AI is optional, never required.
2. Sensitive data stays DPAPI-encrypted at rest. Never log contract text, intake answers, chat messages, API keys, or AI request/response bodies.
3. Version snapshot before any destructive change (AI edit, regenerate, revert, edit-and-regenerate).
4. Page ViewModels are singletons: reload state on every navigation.
5. Exporters depend on the "N. Title" heading convention. Do not break it.
6. Any seed change needs an EF migration.
7. CurrentUserId = 1 remains the single-user assumption.
8. All existing tests keep passing; every new feature ships with tests.
9. No telemetry. Desktop network calls are limited to the user-configured AI endpoint, the signed update flow, and (only when explicitly configured) a license refresh to `Licensing:RefreshUrl` for an active subscription. License activation and refresh are offline in this build: the user obtains or refreshes a DE1 key on the website, then pastes it into the desktop app for local signature verification. The desktop does not contact the licensing website, send the machine binding, or receive later revocation changes unless the user installs a refreshed key. Update checks are **on by default** when `Updates:PublicKey` is set (notify-only: one HTTPS GET with `User-Agent: DraftEngine/<version>`, no identifiers, no query string). With an empty `Updates:PublicKey` checks skip cleanly with zero requests; checks can also be turned off in Settings (then no update request is made at all), and are disclosed in the first-run screen and About privacy text. Installing an update always requires an explicit click plus a confirmation.
10. Do not rebuild anything that already works.
