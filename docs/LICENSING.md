# Licensing

DraftEngine licensing is offline-first. The desktop app has no account requirement and makes no
network call for licensing. A license key is a signed text key that the app verifies locally with
an embedded RSA public key. Missing, invalid, expired, or revoked keys put the app on the Free
plan; they never block startup.

## DE1 key format

```
DE1.<base64url(utf8(payloadJSON))>.<base64url(signature)>
```

- `DE1` is a fixed prefix.
- `<base64url payload>` is UTF-8 JSON with no padding and with `+` / `/` replaced by `-` / `_`.
- `<base64url signature>` is the RSA-SHA256 PKCS#1 v1.5 signature over the ASCII bytes of
  `DE1.<base64url payload>`.
- Required payload fields: `LicenseId`, `DisplayName`, `Email`, `Product` (`DraftEngine`), `Tier`,
  `IssuedAt`, `ExpiresAt`.
- Optional payload fields: `Plan`, `UserId`, `SubscriptionId`, `MachineId`, `Nonce`, `Revoked`.
- `Tier` accepts `Free`, `Pro`, or `Max` (case-insensitive). `Revoked = true` revokes the key.
- `IssuedAt` and `ExpiresAt` are ISO-8601 UTC timestamps. A missing `ExpiresAt` is treated as
  "never expires" only when the field parses as a valid date; the required-field check still
  requires the field name to be present.

The private signing key stays outside the desktop app. The release public key is embedded in
`DraftEngine.App/Services/Licensing/LicensePublicKey.cs`. Key issuance for paid plans is done by
the website's license service in the same DE1 format (see `draftengine-site`).

## Verification states

`LicenseKeyVerifier` returns one of these `LicenseStatus` values:

| Status | Meaning | Usable |
| --- | --- | --- |
| `Disabled` | `Features:LicensingEnabled` is false; the license file is not read | No |
| `Missing` | No key installed, or the key is empty | No |
| `Malformed` | Not DE1 or bad base64url | No |
| `InvalidSignature` | Signature does not match the embedded public key | No |
| `InvalidPayload` | Missing/invalid required fields, wrong product, or unsupported tier | No |
| `NotYetValid` | Clock is earlier than `IssuedAt` (5-minute skew allowed) | No |
| `Revoked` | Signed payload has `Revoked = true` | No |
| `MachineMismatch` | Signed `MachineId` does not match this computer | No |
| `ClockRollback` | System clock moved back by more than one day since the last good check | No |
| `Expired` | Past `ExpiresAt` and past the grace period | No |
| `InGrace` | Past `ExpiresAt` but inside the grace period | Yes |
| `Valid` | Inside the validity period | Yes |

Verification is pure local cryptography. `LicenseService` stores the activated key in
`%APPDATA%\DraftEngine\license.dat`, protected with Windows DPAPI for the current Windows user.
`LoadAsync` reads and verifies that file. `ActivateAsync` verifies a pasted key, persists it, and
mirrors the tier into the local user row. Neither method performs network I/O.

## Plan gating matrix

`PlanMatrix` is the single source of truth. `PlanService` maps the license state to a
`PlanState`:

- `Valid` + `Pro` / `Max` tier -> `Pro` / `Max`
- `Valid` + `Free` tier or unknown tier -> `Free`
- `InGrace` -> `Grace` (paid entitlements remain available)
- `Expired` -> `Expired` (Free entitlements)
- `Revoked` -> `Revoked` (Free entitlements)
- `Missing`, `Malformed`, `InvalidSignature`, `InvalidPayload`, `NotYetValid`,
  `MachineMismatch`, `ClockRollback`, `Disabled` -> `Free`

Paid states are `Pro`, `Max`, and `Grace`.

| Feature | Free / Expired / Revoked | Pro / Max / Grace |
| --- | --- | --- |
| Contract type (create) | Mutual NDA only (`MutualNda`) | All four types |
| Generate contract | Yes | Yes |
| Deterministic Analyze | Mutual NDA playbook | All playbooks |
| Clause library read | Yes | Yes |
| AI polish / AI assistant / AI Analyze | No | Yes (BYOK) |
| Analysis report export | No | Yes |
| Clause Manager write / custom clauses | No | Yes |
| Encrypted backup / restore | No | Yes |
| Plain data export | No | Yes |
| Version restore | No | Yes |
| Duplicate contract | No | Yes |
| Clean DOCX/PDF export (no watermark) | No (watermarked) | Yes |

Gated features show an upgrade prompt instead of crashing. When `Features:LicensingEnabled` is
false, `PlanService` skips enforcement and all features are allowed, matching the pre-licensing
behaviour.

## Grace period

- Configured by `Features:LicenseGracePeriodDays` (default `14`).
- Applies only to an expired paid license. Free has no paid features to extend, and revoked or
  malformed keys never enter grace.
- During grace the plan state is `Grace`, which allows paid features. After grace ends the state
  becomes `Expired` and paid features are gated.
- Grace is evaluated offline at each load/activation with the system clock. Clock rollback beyond
  one day is rejected to protect expiry.

## Refresh protocol

License refresh is offline in this build:

1. The user signs in on the website, refreshes the license for the active paid subscription, and
   copies the new DE1 key.
2. The user pastes the new key in Settings or About (or `LicenseActivationWindow`). The desktop
   app verifies and stores it locally.
3. Revocation, cancellation, and renewal changes reach the desktop app only when a new key is
   installed. The desktop app does not contact the website and does not send the machine binding.

`Licensing:RefreshUrl` and `Licensing:RefreshIntervalHours` are reserved configuration keys. No
desktop network refresh call exists in this build. If a future build adds refresh, it may call
`Licensing:RefreshUrl` only when that URL is configured and the stored subscription is active; it
must not send contract data and must remain opt-in.

## Activation window entry points

Settings and About each have inline activation (paste key, press Activate). They also have a `Change license key` button that opens `LicenseActivationWindow` as a modal dialog owned by the main window. When the dialog returns true, the view model calls `ILicenseService.LoadAsync()` and updates the plan and status text immediately; no app restart is needed. The dialog service is `ILicenseActivationDialogService` (WPF implementation `LicenseActivationDialogService`).

## Privacy

- No telemetry, analytics, or background upload for licensing.
- The activation file is DPAPI-encrypted under the current Windows user profile.
- Logs never contain license keys, API keys, or contract text.
- The embedded public key is not a secret. The private signing key is never shipped, logged, or
  committed.

## Configuration keys

| Key | Location | Status in this build |
| --- | --- | --- |
| `Features:LicensingEnabled` | `appsettings.json` | Active; default `true`. `false` disables gating. |
| `Features:LicenseGracePeriodDays` | `appsettings.json` | Active; default `14`. |
| `Licensing:PublicKey` | reserved | The release public key is embedded in `LicensePublicKey.Pem`; this key is documented for external/issuer configuration. |
| `Licensing:RefreshUrl` | reserved | Not called by this build; see Refresh protocol. |
| `Licensing:RefreshIntervalHours` | reserved | Not used by this build. |
| `Licensing:GraceDays` | reserved | Use `Features:LicenseGracePeriodDays` in this build. |
| `Licensing:MaxDevices` | reserved | Device limit is enforced by the signed `MachineId` binding, not a local counter. |
| `Website:PricingUrl` | reserved | Website link target for upgrade prompts. |
| `Website:AccountUrl` | reserved | Website account link for license refresh. |
| `Updates:PublicKey` | `appsettings.json` | Active; empty means update checks are disabled in this build. See `docs/UPDATES.md`. |

Current embedded public key: `DraftEngine.App/Services/Licensing/LicensePublicKey.cs`.
