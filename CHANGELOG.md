# Changelog

## Unreleased — security, privacy and completion (after 0.4.0-beta.3)
### Added
- Security policy (`SECURITY.md`) and technical security notes (`docs/SECURITY.md`).
- Security regression test map (`docs/SECURITY-TESTS.md`) with new tests for DE1 wrong-product keys, export filename path traversal and the PDF page cap.
- Settings Danger zone: "Delete all local data" with a typed-DELETE confirmation. It clears all user rows, resets the local user record, keeps system clauses and removes local settings, license, logs, app-owned backups and pre-update snapshots. A restart prompt follows the reset.
- Local data reset and log privacy tests, plus a portable backup export coverage test.
- English, French, Arabic and Spanish strings for the Danger zone and delete-all-data dialog (685 keys per language).

### Changed
- Log privacy: settings save, export history and open-exported-file warnings no longer log full file paths, which can contain the Windows user name. They log only generic messages or the file type. All other log lines record only counts, types, exception type names, ids or localization keys.

## [0.4.0-beta.3] - 2026-12-20
### Added
- Offline DE1 licensing and Free/Pro/Max plan gating merged into `main`, with a 14-day grace period and no startup block.
- Change license key button in Settings and About opens the modal activation window; plan and status refresh without restart.
- Localized license status text in English, French, Arabic and Spanish.

### Changed
- Update checks skip cleanly when `Updates:PublicKey` is empty (zero requests, no repeated signature errors).
- Localized remaining contract-type names, default provider names and the unexpected-error dialog.
- Build version 0.4.0-beta.3 / file version 0.4.0.3; unsigned `DraftEngine-Setup-0.4.0-beta.3.exe` pre-release published.

## [0.4.0-beta.2] - 2026-12-09
### Added
- Arabic RTL export: DOCX and PDF documents flow right to left, with Arabic fonts, mirrored margins and correct bidirectional order.
- Anthropic (Claude) support next to OpenAI and Ollama, with a provider picker in Settings.
- Manage Countries: add your own country; it appears in the Contract Wizard and in the Settings governing-law picker.
- New Enterprise UI: sharp corners, tight density, strict typography, light and dark themes, and redesigned Settings.

### Fixed
- CRITICAL: Resolved silent DPAPI decryption failures overwriting contract data.
- CRITICAL: Fixed app crash when deleting contracts with saved analyses (Cascade Delete).
- Fixed duplicated contracts losing their text and jurisdiction.
- Fixed PDF export failing if the local database was temporarily unavailable.
- Fixed dark mode showing blue instead of dark slate.
- Fixed raw C# object names appearing in dropdown menus.

## 0.4.0-beta.1 (local candidate)
- Local test installer uses Windows upgrade version 0.4.0.1 and retains the v0.2.2 installer AppId.
- About displays the assembly version plus its build commit and UTC timestamp.
- Added an automated app-startup upgrade check for a copied v0.2.2-era database and its pre-migration backup.
- The uninstaller now leaves `%APPDATA%\DraftEngine` untouched.

## 0.4.0
- New UI-agnostic `DraftEngine.Analysis` engine: DOCX/PDF/TXT import into a normalized document with offsets, clause segmentation, seeded playbooks for all four contract types, deterministic checks (missing clauses, required facts, red flags, placeholders), fact extraction and document comparison.
- Optional AI review behind consent, using the existing redaction and endpoint; every AI finding must quote the source verbatim or it is discarded, and citation-like text is filtered out.
- Analyze page with import, severity-grouped findings, click-to-highlight quotes, AI toggle (off by default), encrypted saved analyses with archive, DOCX/PDF review reports and the mandatory "Not legal advice" disclaimer.
- Tracked-change DOCX redline builder (w:ins/w:del) with tests.
- Password-encrypted portable backup/restore (AES-256-GCM, PBKDF2, pre-import restore point) and plain JSON/CSV data export, wired into Settings.
- Contract search now covers body text; content-free diagnostics in About; Ctrl+N / Ctrl+F / Ctrl+K shortcuts.
- New App startup test project and analysis test project; total test count 291.
- Version bumped to 0.4.0.

## 0.3.0
- Four contract types: Mutual NDA, One-Way NDA, Independent Contractor Agreement, Consulting Agreement.
- Registry-driven intake, clause defaults, type-aware preamble, recitals and signature blocks.
- Offline template generation and DOCX/PDF export for every type (no API key required).
- Schema migrations: archive flags, user-defined clause flags, wizard drafts, canonical contract-type strings, seed clauses 13-42, plus an upgrade test.
- Clause Manager: create, edit, duplicate and archive user clauses; seeded clauses stay read-only.
- Editable contracts after creation with snapshot-then-regenerate; duplicate, archive/restore/permanent delete; export history.
- Encrypted wizard draft persistence across navigation and restarts.
- AI editing: preview diff with Accept/Reject, consent gate, configurable OpenAI-compatible endpoint, party-name/address redaction, consent revocation in Settings.
- Optional three-screen onboarding and About & Help page (version, folders, privacy, update check, license status).
- Offline signed licensing behind Features:LicensingEnabled (off by default); notify-only update check (off by default); optional Authenticode signing in the installer build.
- Version bumped to 0.3.0; test suite now 222 tests.

## 0.2.2
- Previous release
