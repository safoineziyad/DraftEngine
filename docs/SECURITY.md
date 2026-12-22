# DraftEngine Desktop — Security Notes

This document describes the technical security and privacy controls in the
DraftEngine desktop application. It states what the code does and does not
claim that the product is free of defects. For the reporting process, see the
repository root [SECURITY.md](../SECURITY.md). The public page is
<https://draftengine-site.paperdraft.workers.dev/security>.

## Supported versions

| Version | Supported |
| --- | --- |
| 0.4.0-beta.x (latest beta) | Yes |
| Older beta builds | No |

## Reporting

Email **contact@draftengine.app**. Do not open a public issue for a security
problem. The website publishes
<https://draftengine-site.paperdraft.workers.dev/.well-known/security.txt>.

## Controls

### Local data at rest

- `SensitiveDataInterceptor` encrypts the sensitive text columns of the
  contract database with Windows DPAPI (current user) before `SaveChanges`, and
  decrypts them when entities are loaded. This covers assembled contract text,
  intake field values, chat messages, contract version snapshots, analysis
  results and wizard draft payloads.
- The AI API key in `settings.json` is encrypted with DPAPI through
  `ISecretProtector`.
- The activated license key in `license.dat` is protected with DPAPI.
- The database file itself is not encrypted as a whole; the sensitive columns
  are. Metadata such as contract titles and statuses stays readable in the
  SQLite file.

### Backup, export and import

- Portable backups (`.debk`) use AES-256-GCM with a key derived from the user
  password (PBKDF2). The container does not expose plaintext payload values.
- A wrong password or a modified container fails authentication and aborts the
  import.
- Before a destructive import, the app writes a pre-import restore point next to
  the backups folder.
- Plain JSON and CSV exports are unencrypted. The app shows a warning before it
  writes one. JSON export excludes the API key.
- Importers enforce: a maximum file size, a ZIP entry-count and compression
  ratio guard (ZIP bomb), a PDF size cap, and filename sanitization for
  generated output names. Document export uses a filename sanitizer so a
  contract title cannot escape the chosen folder.

### Updates

- Update manifest verification uses an embedded public key (RSA). When no key
  is configured in `appsettings.json`, the update check reports "disabled" and
  makes no request.
- A manifest with a bad signature or a key that does not match is rejected.
- Download URLs must use HTTPS and an allowed host from the configuration.
- A manifest with a lower version than the installed build is rejected.
- Before an update is applied to the database, a `pre-update-*.db` snapshot is
  written under `%LOCALAPPDATA%\DraftEngine\updates`.

### Licensing (DE1)

- License keys are verified offline with an embedded public key.
- Verification checks the product id, expiry, revocation list and machine
  binding, and rejects tampered payloads or signatures.
- No license server is contacted during verification or refresh.

### AI data flow

- AI features stay disabled until the user grants consent.
- Redaction can remove party names before text is sent to the AI provider.
- Only the current contract text, the user instruction and the model name are
  sent to the configured provider. Custom OpenAI-compatible endpoints are
  supported and configured by the user.
- No telemetry, analytics or crash reporting is sent anywhere.

### Logging

- Serilog writes rolling files under `%APPDATA%\DraftEngine\logs` (or the
  upgraded path when `DRAFTENGINE_DATA_DIR` is used).
- Messages record counts, types, identifiers and error kinds. They do not
  record contract text, intake answers, chat content, API keys, license keys,
  AI request/response bodies or full file paths that contain user data.
- See `docs/SECURITY-TESTS.md` for the tests that guard these rules.

### Local data controls

- Settings offers "Export my data" (JSON/CSV, no API key) and a Danger zone
  action "Delete all local data". The second action requires typing `DELETE`,
  warns the user to export a backup first, clears all user rows and removes
  local settings, license, logs, app-owned backups and pre-update snapshots.
  It keeps the app binaries and any backup the user saved to another folder.
- See `docs/SECURITY-TESTS.md` for the exact data reset behaviour.

### Dependencies

- `dotnet list DraftEngine.sln package --vulnerable --include-transitive` is run
  for the security audit. No known vulnerable NuGet packages were reported at
  the time of this run.

## Limitations

- The app is a single-user desktop tool. It does not defend against malware or
  another process running as the same Windows user, which can call DPAPI too.
- The website account and billing portal are outside this repository.
- Legal text on the website is a draft and needs a lawyer's review.
