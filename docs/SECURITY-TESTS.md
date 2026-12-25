# Security regression test map

This page maps each security or privacy control to the automated tests that cover it.
All tests run offline against temporary databases and temporary data folders
(`DRAFTENGINE_DATA_DIR`). No test contacts an external service.

Test projects:

- `DraftEngine.Tests` — core, data, licensing, updates, AI clients.
- `DraftEngine.App.Tests` — app services, view models, backup, settings, localization.
- `DraftEngine.Analysis.Tests` — document import, analysis, export.

## License key (DE1)

| Control | Test file | Test |
| --- | --- | --- |
| Valid RSA-SHA256-PKCS1 key with required claims is accepted | `DraftEngine.Tests/Commercial/LicenseKeyVerifierTests.cs` | `Verify_AcceptsDE1RsaSha256Pkcs1KeyWithRequiredClaims` |
| Tampered payload is rejected | same | `Verify_RejectsTamperedPayload` |
| Missing required claim (`ExpiresAt`) is rejected | same | `Verify_RejectsMissingRequiredExpiresAtClaim` |
| Key for another product is rejected | same | `Verify_RejectsKeyForAnotherProduct` |
| Expired key is rejected after the grace period | same | `Verify_RejectsAnExpiredKeyAfterGrace` |
| Expired key stays usable during the grace period | same | `Verify_AllowsAnExpiredKeyDuringGrace` |
| Revoked key is rejected | same | `Verify_RejectsRevokedKey` |
| Optional machine binding is enforced | same | `Verify_EnforcesOptionalMachineBinding` |
| Licensing disabled / no key falls back to Free without network | `DraftEngine.Tests/Commercial/LicenseServiceTests.cs` | `LoadAsync_LicensingDisabled_ReturnsDisabled`, `LoadAsync_EnabledWithoutKey_StartsAsFreeWithoutNetwork` |
| Activation unlocks paid features; grace key keeps them | same | `ActivateAsync_EnabledWithValidKey_UnlocksProFeatures`, `ActivateAsync_EnabledWithGraceKey_KeepsPaidFeaturesDuringGrace` |
| Plan matrix cells, Free fallback, disabled licensing | `DraftEngine.Tests/Commercial/PlanMatrixTests.cs` | `RestrictedStates_KeepFreeFeaturesAndDenyPaidFeatures`, `PaidAndGraceStates_AllowAdvancedFeatures`, `PlanService_MapsLicenseStatuses`, `PlanService_MapsValidTiers`, `PlanService_WhenLicensingDisabled_AllowsAllFeatures`, `PlanService_WhenEnabledAndMissingKey_BehavesAsFreePlan`, `PlanService_ValidPaidKey_AllowsPaidFeatures`, `PlanService_GracePeriod_AllowsPaidFeatures` |
| Activation window wiring in Settings and About | `DraftEngine.App.Tests/LicenseActivationWiringTests.cs` | `Settings_OpenActivationWindow_RefreshesPlanAfterActivation`, `Settings_OpenActivationWindow_Cancelled_DoesNotRefreshPlan`, `About_OpenActivationWindow_RefreshesPlanAfterActivation`, `About_OpenActivationWindow_Cancelled_DoesNothing`, `ChangeKeyStrings_ExistInAllFourLanguages` |

## Update manifest, download and install

| Control | Test file | Test |
| --- | --- | --- |
| Manifest parsing, schema, hash and file name checks | `DraftEngine.Tests/Updates/UpdateFlowTests.cs` | `Parser_AcceptsAValidManifest_AndExposesLocalizedNotes`, `Parser_RejectsMalformedJson`, `Parser_RejectsUnsupportedSchema`, `Parser_RejectsBadHashAndFileName` |
| Installer host allowlist; look-alike and HTTP hosts blocked | same | `Parser_BlocksLookAlikeAndHttpInstallerHosts`, `Parser_AllowsConfiguredInstallerHosts` |
| Signature valid / tampered / wrong key / malformed | same | `Signature_ValidManifestVerifies`, `Signature_TamperedFieldFails`, `Signature_WrongKeyFails`, `Signature_MissingOrMalformedFails` |
| Version downgrade refused | same | `Check_OlderVersion_IsRefusedAsDowngrade`, `SemanticVersionTests` |
| Unsafe manifest URL blocked | same | `Check_BlocksUnsafeManifestUrl` |
| Logs record only versions and error types | same | `Check_LogsOnlyVersionsAndErrorTypes` |
| Download SHA/size mismatch and truncated body rejected and deleted | same | `Download_HashMismatch_IsRejectedAndDeleted`, `Download_HashMismatchWithCorrectLength_ReportsHash`, `Download_TruncatedBody_ReportsTruncation` |
| Blocked installer host rejected before any request | same | `Download_BlockedInstallerHost_IsRejectedBeforeAnyRequest` |
| Authenticode required | same | `Download_RequiredAuthenticodeFailure_IsRejected` |
| Snapshot before launch; no launch on failure; launch once | same | `Install_TakesSnapshotThenLaunchesOnce`, `Install_SnapshotFailure_DoesNotLaunch`, `Install_LauncherFailure_KeepsAppRunning`, `Install_MissingInstaller_IsRejected` |
| End-to-end flow: check, download, verify, confirm, snapshot, launch | `DraftEngine.App.Tests/UpdateEndToEndTests.cs` | `FullFlow_ChecksDownloadVerifiesConfirmsSnapshotsAndLaunches`, `TamperedInstaller_IsDeletedAndNeverLaunched`, `TamperedManifest_IsRejectedBeforeAnyDownload`, `Downgrade_IsRefused`, `WrongKey_IsRejected`, `BlockedInstallerHost_IsRefused` |
| User cancels confirmation: installer never launched | `DraftEngine.App.Tests/UpdateFlowViewModelTests.cs` | `DownloadAndInstall_DeclinedConfirmation_NeverLaunchesInstaller` |
| Empty update public key disables checks without requests | same | `EmptyPublicKey_DisablesChecksCleanlyWithoutRequestsOrErrors`, `ChecksDisabled_MakesNoRequestAndNeverShowsBanner` |

## Portable backup and export

| Control | Test file | Test |
| --- | --- | --- |
| AES-256-GCM round-trip; wrong password rejected; tamper rejected | `DraftEngine.App.Tests/PortableBackupTests.cs` | `EncryptedBackup_RoundTripsContractsFieldsVersionsAndChat`, `EncryptedBackup_RoundTripsContractAnalyses_AndDecryptsWizardDrafts`, `EncryptedBackup_RoundTripsJurisdictionFields`, `EncryptedBackup_RestoresAiProfiles_WithoutKeys`, `WrongPassword_IsRejected`, `TamperedFile_IsRejected` |
| No plaintext content or party names in the encrypted container | same | `EncryptedBackup_ContainsNoPlaintextContentOrPartyNames` |
| DPAPI-undecryptable draft is preserved/skipped, not fatal | same | `UndecryptableWizardDraft_IsSkippedWithACountInsteadOfAbortingTheBackup` |
| WAL snapshot includes committed rows | same | `Backup_IncludesCommittedRowsThatAreStillInTheWalFile` |
| SQL identifiers in backup are validated/parameterized before restore | same | `EncryptedBackupWithUnexpectedSqlIdentifiers_IsRejectedBeforeDatabaseChanges` |
| Failed restore rolls back database and settings | same | `FailedRestoreStep_RollsBackDatabaseChanges`, `FailedSettingsRestore_RollsBackDatabaseChanges` |
| Import without confirmation changes nothing | same | `ImportWithoutConfirmation_ChangesNothing` |
| JSON/CSV export contains data; API key is not exported | same | `JsonAndCsvExports_ContainReadableContractData`, `EveryDbSet_IsEitherBackedUpOrExplicitlyExcludedWithAReason` |

## Document import hardening

| Control | Test file | Test |
| --- | --- | --- |
| Input file size cap | `DraftEngine.Analysis.Tests/DocumentImporterHardeningTests.cs` | `TextFileAboveTheSizeLimit_IsRejected` |
| ZIP bomb single-entry compression ratio | same | `DocxWithAZipBombEntry_IsRejectedBeforeOfficeOpenXmlParsesIt` |
| ZIP entry count cap | same | `DocxWithTooManyEntries_IsRejected` |
| PDF page cap | same | `PdfAboveThePageLimit_IsRejected` |

Known gap: the total uncompressed DOCX size cap (`MaxUncompressedBytes = 100 MB`)
has no dedicated test. A reachable fixture needs incompressible data above 100 MB,
because compressible data trips the ratio cap first. The ratio and entry-count caps
are tested.

## Export file name sanitizer

| Control | Test file | Test |
| --- | --- | --- |
| Windows reserved device names under any culture | `DraftEngine.App.Tests/ExportFileNameSanitizerTests.cs` | `ReservedNames_ArePrefixedUnderEveryCulture` |
| Invalid and control characters replaced; empty name falls back | same | `InvalidAndControlCharacters_AreReplaced_AndEmptyNamesFallBack` |
| Path traversal and directory separators removed | same | `PathTraversal_AndDirectorySeparators_AreReplaced` |
| Long names capped without trailing dot or space | same | `LongNames_AreCappedWithoutTrailingDotOrSpace` |
| Extension normalized invariantly (including Turkish culture) | same | `Extensions_AreNormalizedInvariantly` |

## AI consent, redaction and errors

| Control | Test file | Test |
| --- | --- | --- |
| No consent: typed error, no HTTP client created | `DraftEngine.App.Tests/AiConsentGateTests.cs` | `WithoutConsent_NoHttpClientIsCreated_AndTheTypedConsentErrorIsThrown` |
| No consent: analysis makes no AI call | `DraftEngine.Analysis.Tests/AiReviewTests.cs` | `WithoutConsent_NoAiCallIsMade` |
| Consent metadata round-trip; legacy consent without timestamp ignored | `DraftEngine.App.Tests/AiProfileSettingsTests.cs` | `AiDataModeAndConsentMetadata_RoundTrip`, `LegacyConsentWithoutTimestamp_IsNotTreatedAsCurrentCloudConsent` |
| Party-name redaction round-trip and restore | `DraftEngine.Tests/Data/AiRedactionServiceTests.cs`, `DraftEngine.Tests/Data/AiRedactionRealValuesTests.cs` | `Redact_RestoresRoundtrip_WhenEnabled`, `Redact_ReturnsTextUnchanged_WhenDisabled`, `Redact_ReplacesConfiguredValuesAndRestoresThem`, `Configure_ResetsTheTokenMapBetweenRequests` |
| Error classification; API key never leaked | `DraftEngine.Tests/AI/AiProviderClientTests.cs` | `TestConnection_InvalidKey_ReportsInvalidKey_WithoutLeakingIt`, `TestConnection_WrongUrl_ReportsEndpointNotFound`, `TestConnection_QuotaExceeded_ReportsQuota`, `TestConnection_ServerError_ReportsUnavailable`, `TestConnection_NetworkFailure_ReportsNetwork`, `TestConnection_Forbidden_ReportsAccessDenied`, `TestConnection_RateLimited_ReportsRateLimited`, `TestConnection_NoModelList_FallsBackToChatPing`, `ChatService_AllowsKeylessLocalEndpoint_ButNotRemote` |

## Data at rest

| Control | Test file | Test |
| --- | --- | --- |
| Sensitive columns stored as ciphertext, read back as plaintext | `DraftEngine.Tests/Data/SensitiveDataEncryptionTests.cs` | `SaveContract_StoresSensitiveColumnsAsCiphertext`, `SaveContract_ReadsBackAsPlaintextThroughTheProductionOptions`, `SaveChatMessageFieldAndVersion_EncryptTheirTextToo`, `GeneratedContractBody_IsStoredAsCiphertextOnDisk` |
| Legacy plaintext migrated on save; no double encryption | same | `LegacyPlaintextRows_FromV01Databases_StillLoad`, `Save_KeepsPlaintextInMemory_AndNeverDoubleEncrypts`, `UpdateOfAnEncryptedColumn_WritesCiphertextToDisk` |
| Undecryptable DPAPI value preserved when other fields are saved | same, `DraftEngine.Tests/Data/DpapiRoundtripIntegrationTests.cs` | `UndecryptableCiphertext_IsPreservedWhenAnUnrelatedFieldIsSaved`, `DecryptFailure_WithCorruptedCiphertext_PreservesTheStoredValueAndFlagsIt` |
| Database backup before migration and restore | `DraftEngine.Tests/Data/DatabaseBackupTests.cs` | `WalDatabase_BackupAndRestore_PreservesEveryTable`, `PruneBackups_KeepsOnlyTheNewestBackups`, `BackupBeforePendingMigrations_MissingFile_IsNoOp` |

## Local data export, delete and log privacy

| Control | Test file | Test |
| --- | --- | --- |
| Delete all local data clears rows, keeps seeded user and system clauses, removes local files, keeps external backups | `DraftEngine.App.Tests/LocalDataResetServiceTests.cs` | `Reset_ClearsUserRows_KeepsLocalUserAndSystemClauses_AndRemovesLocalFilesOnly` |
| Only pre-update snapshots and database snapshots are recognized | same | `PathHelpers_RecognizeOnlySnapshotNames` |
| Settings save/load logs no path, user name or API key | `DraftEngine.App.Tests/LogPrivacyTests.cs` | `Settings_SaveAndLoad_LogGenericMessage_WithoutPathOrApiKey` |
| Reset file-delete failure logs no path or file name | same | `LocalDataReset_FileDeleteFailure_LogsNoPathOrFileName` |
| Update logs record only versions and error types | `DraftEngine.Tests/Updates/UpdateFlowTests.cs` | `Check_LogsOnlyVersionsAndErrorTypes` |

## Localization safety for security strings

| Control | Test file | Test |
| --- | --- | --- |
| All four languages have the same resource keys (includes Danger zone and Delete-all-data strings) | `DraftEngine.App.Tests/LocalizationResourceTests.cs` | `AllLanguages_HaveTheSameKeys`, `EveryLocMarkupKey_ExistsInEveryLanguage` |
| Update strings exist in all four languages | `DraftEngine.App.Tests/UpdateFlowViewModelTests.cs` | `EveryUpdateString_ExistsInAllFourLanguages` |
