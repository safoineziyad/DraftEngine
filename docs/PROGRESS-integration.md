# Integration rc1 — progress

> The 17 pre-existing duplicate keys per file were removed to mirror main's ea717e4/252a06c repair (no key added, renamed or re-translated).

Branch: `integration/rc1` (from `origin/feature/i18n-theme` @ `c734130`).
Owner: integration agent. One line per batch; the NEXT STEP line is the resume point.

## Phase 0 — inventory (done)

- Inventory, build/test matrix and merge order in `docs/INVENTORY.md`.
- Baseline GATE 0 on `origin/feature/i18n-theme`: build exit 0, **493 tests / 492 passed / 1 failed**
  (`28 Analysis + 335 Tests (334 pass) + 130 App`). The 1 failure is the CRLF snapshot assertion
  `MultiTypeGenerationTests.MutualNda_AssembledText_MatchesSnapshot`.
- Branches measured in isolated worktrees: audit 513/0 fail, save 503/0 fail, profile 411/0 fail.
- `feature/morocco-data-mode` does not exist anywhere on the remote.

## Phase 1 — integrate (done)

- `6fd1d30` "merge: data safety" merges `fix/audit-data-safety` (`d5fee8d`).
- `6fcfcdb` "merge: morocco data mode" merges `wip/unfinished-save` (`b728646`).
- `955a01b` "merge: complete profile mode and rc1 integration" merges `feature/profile-mode` (`3236359`).
  `6c79a01` repeats the same message on top of `955a01b` (single parent).
- Re-verified 2026-12-09: `git merge-base --is-ancestor` reports MERGED for all three `origin/*` tips.
- Suite after the merges: 564 tests (31 Analysis + 339 Tests + 194 App), 0 failed. Build: 0 warnings, 0 errors.
- resx keys per language: base `c734130` had 546; audit merge 559; profile merge 575; BUG-4 commit adds 42 -> 617. `origin/integration/rc1` already carried 17 duplicate keys per file (636 lines, 619 unique); the duplicates were removed in the resx repair commit -> **619 unique keys per file** in all four files.

## Bug-fix batch (2026-12-09)

- `a97f35e` BUG-2: removed `.tmpdiag/`, added it to `.gitignore`.
- `30835d5` BUG-3: archived stale audit/i18n docs; fixed `TRANSLATION-STATUS.md` key count to 619.
- `e1c6f84` BUG-4: localized remaining C# strings in `ClauseManagerViewModel`, `AnalyzeViewModel`,
  `AboutViewModel` and `LicenseService` (+42 keys per language).

NEXT STEP: push `integration/rc1` after the gate, then start Phase 2 review.

## Licensing batch merge to main (2026-12-20)

- `integration/rc1` merged into `main` at the licensing merge commit. All conflicts resolved; resx union is 663 keys before the new `Update.DisabledInBuild` key (664 after).
- Plan gating now skips when `Features:LicensingEnabled` is false; DI wiring passes `IClauseService` and `IPlanService` to `ContractService`.
- Follow-up batch added update-key safety, localized license activation status, docs, tests and the `0.4.0-beta.3` version bump.
- Follow-up (2026-12-20): wired the modal activation window to `Change license key` buttons in Settings and About (commit `ce90bc6`), built the unsigned `0.4.0-beta.3` installer (file version `0.4.0.3`) and published pre-release `v0.4.0-beta.3`.
- Follow-up (2026-12-20, autonomous run): remaining contract-type, default-provider and error-dialog labels localized (669 keys ×4; `RemainingLocalizationTests`); README/installer/RELEASE/UPDATES/CHANGELOG synced to beta.3; final gate 642 passed, 0 failed; build 0 warnings/0 errors.
- NEXT STEP: run Paddle/site E2E, have the maintainer supply `Updates:PublicKey`, and review Arabic RTL visually.
