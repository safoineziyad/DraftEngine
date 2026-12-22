# Security Policy

DraftEngine is a local-first Windows desktop application for drafting contracts.
This policy covers the desktop application, its offline license check, update
check, portable backup/restore and data import features.

## Supported versions

| Version | Supported |
| --- | --- |
| 0.4.0-beta.x (latest beta) | Yes |
| Older beta builds | No |

Beta builds are pre-release software. Only the latest published beta receives
security fixes.

## Reporting a vulnerability

Send a report to **contact@draftengine.app**. Do not open a public issue for a
security problem.

Please include:

- the affected version and Windows version;
- a short description of the problem and its impact;
- steps to reproduce, or a proof of concept if you have one.

Do not include real secrets, API keys, license keys or other people's personal
data in your report. Use dummy values.

We aim to acknowledge a report within 5 working days. This is a best-effort
target for a small project, not a guaranteed response time. Please allow time
for a fix before you publish details.

The website also publishes a `security.txt` file at
<https://draftengine-site.paperdraft.workers.dev/.well-known/security.txt>.

## Scope

In scope:

- the desktop application (WPF / .NET 8);
- offline license verification (DE1 keys);
- update checks and update package verification;
- encrypted portable backup and restore;
- plain data export and import;
- local storage of settings, logs and the contract database.

Out of scope:

- the website and its account/billing pages (see the website repository);
- Paddle billing, which is operated by Paddle;
- vulnerabilities that need an already compromised Windows account, malware on
  the machine, or physical access to an unlocked session;
- missing hardening that has no realistic impact.

## Security posture

The points below describe what the code does today. They are not a claim of
perfect security.

- **Local data at rest.** Sensitive contract columns (assembled text, intake
  answers, chat history, version snapshots, analysis results, wizard drafts) are
  encrypted with Windows DPAPI for the current user before they are written to
  the SQLite database. Settings secrets, such as the AI API key, are also
  protected with DPAPI.
- **Encrypted backups.** Portable backups are encrypted with AES-256-GCM using a
  key derived from the user's password (PBKDF2). A wrong password or modified
  file fails authentication. A plain data export (JSON/CSV) is unencrypted and
  the app warns the user before writing it; it never includes API keys.
- **No telemetry.** The app collects no analytics, usage statistics or crash
  reports. AI features send data only after the user gives consent, and only to
  the configured provider.
- **Update checks.** When no update public key is configured in the build, update
  checks are disabled. When a key is configured, the update manifest must carry
  a valid signature for that key, use an allowed HTTPS host, and not downgrade
  the installed version.
- **Offline license check.** DE1 license keys are verified locally with an
  embedded public key. A license key is checked for product, expiry, revocation
  and machine binding. No license server is contacted.
- **Hostile import limits.** Importers enforce file size caps, a ZIP bomb ratio
  and entry-count guard, a PDF size cap, and safe output filenames. Imported
  file names are sanitized before use.
- **No secrets in logs.** Logs record counts, types and error kinds. They do not
  record contract text, intake answers, chat content, API keys, license keys or
  AI request bodies.

## More detail

See [docs/SECURITY.md](docs/SECURITY.md) for the technical controls and the test
map. The public security page is at
<https://draftengine-site.paperdraft.workers.dev/security>.
