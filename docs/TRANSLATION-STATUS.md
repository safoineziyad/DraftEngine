# Translation Status

> The 17 pre-existing duplicate keys per file were removed to mirror main's ea717e4/252a06c repair (no key added, renamed or re-translated).

Updated: 2026-12-09

## Resource coverage

| Language | Resource file | Keys | Key parity | Human review |
|---|---|---:|---|---|
| English | `DraftEngine.App/Resources/Strings.resx` | 619 | Pass: `LocalizationResourceTests.AllLanguages_HaveTheSameKeys` | Source language |
| French | `DraftEngine.App/Resources/Strings.fr.resx` | 619 | Pass | Native-speaker review still required |
| Arabic | `DraftEngine.App/Resources/Strings.ar.resx` | 619 | Pass | Native-speaker and RTL layout review still required |
| Spanish | `DraftEngine.App/Resources/Strings.es.resx` | 619 | Pass | Native-speaker review still required |

`LocalizationResourceTests.NoTranslationValue_IsEmpty` and
`LocalizationResourceTests.EveryLocMarkupKey_ExistsInEveryLanguage` enforce non-empty
translations and XAML key coverage. Passing tests do not certify translation quality.

## Migrated screens

Main window/navigation, Settings, onboarding, Dashboard, Contracts list, the New Contract
wizard, and Contract detail have localization-key coverage. The New Contract wizard adds 66 keys
and Contract detail adds 94 keys per language.
The wizard migration is covered by `LocalizationResourceTests.MigratedScreens_ContainNoLiteralUserFacingStrings`,
`LocalizationTests.NewContractDynamicLabels_RerenderWhenLanguageChanges`,
`LocalizationTests.NewContractSummaryUsesLocalizedFieldLabels`, and
`ContractContentBuilderTests.BuildSummary_ReturnsFieldKeysRatherThanDisplayLabels`.
Contract detail's live metadata/status, history rows and failure-message switching are covered by
`ContractDetailLocalizationTests.ContractDetailAndHistoryRows_RerenderAfterLanguageChange`.

The XAML literal baseline is now **0**: Clause Manager, Analyze, About and License Activation
were migrated in Phase 4, so every screen uses `{loc:T}` keys. `docs/i18n-baseline.txt` and
`LocalizationResourceTests.PendingLiteralCount_DoesNotExceedBaseline` keep it at zero.

## Update flow (Phase 3, machine-drafted)

48 new `Update.*`, `Settings.*` and `Onboarding.Step1.Bullet4` keys were added in EN/FR/AR/ES
for the signed update banner, release notes, buttons, install confirmation, status lines and the
18 `Update.Error.*` messages. `UpdateFlowViewModelTests.EveryUpdateString_ExistsInAllFourLanguages`
and the existing parity/empty-value/loc-markup guards verify coverage only. The privacy disclosure
sentence was appended to `About.PrivacyBody`, `Settings.PrivacyDescription` and the first onboarding
step in all four languages. **All values are machine-drafted and not human-reviewed; the update UI
has not been viewed in any language, including Arabic RTL.**

## Remaining known gaps (Phase 4)

- **C# UI strings.** Resolved on `integration/rc1` (2026-12-09): the user-visible status,
  dialog, filter, severity, contract-type and license sentences in `ClauseManagerViewModel`,
  `AnalyzeViewModel`, `AboutViewModel` and `LicenseService` now use resource keys in all four
  languages (42 new keys). Core-generated license verification messages (from
  `LicenseKeyVerifier`) are still English strings returned by the core service.
- **Clause and legal text** is seed data and is intentionally English-only until a lawyer
  reviews each language.
- **Visual verification.** No screen has been checked visually in any language; Arabic RTL
  is wired through the shared window style (`FlowDirection` binding) but has not been seen.
- **Human review.** All non-English values remain machine-drafted.
