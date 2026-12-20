# AI verification checklist

Manual and automated checks for the optional AI provider features. AI is never required for
template generation or deterministic analysis. All AI calls need explicit consent and a configured
profile in Settings.

## Automated coverage

`dotnet test DraftEngine.sln -c Release --nologo -v q` runs these offline suites (fake HTTP
handlers, no real keys, no network):

- `DraftEngine.Tests/AI/AiProviderClientTests.cs`
  - OpenAI-compatible model list parsing, sorting and de-duplication.
  - Ollama model list shape.
  - Azure OpenAI profile sends the `api-key` header and no `Authorization` header.
  - Local keyless profile (`http://localhost:11434/v1/`) sends no `Authorization` header.
  - Settings connection test error classes: `EndpointNotFound`, `ModelNotFound`, `InvalidKey`,
    `AccessDenied`, `QuotaExceeded`, `RateLimited`, `ServerError`, `Network`, `Unknown`.
  - Error messages never contain the API key.
  - Chat requests use the configured base URL and manual model id.
  - Keyless local endpoint is allowed; keyless remote endpoint throws
    `OpenAiApiKeyMissingException`.
- `DraftEngine.Tests/AI/OpenAiContractServiceTests.cs` and `OpenAiRetryTests.cs`: request shape,
  retries, timeouts and error mapping.
- `DraftEngine.App.Tests/AiConsentGateTests.cs`: AI calls are refused until consent is granted.
- `DraftEngine.Tests/Data/AiRedactionServiceTests.cs` and `AiRedactionRealValuesTests.cs`:
  redaction tokenizes party details and restores them locally.
- `DraftEngine.App.Tests/AiProfileSettingsTests.cs`: provider presets and profile defaults.

## Manual checklist

Run the desktop app with `DraftEngine.App` (WPF, Windows) and a test data folder. Do not use a
real contract or real personal data. Check each item and record pass/fail.

### Consent

- [ ] With AI consent off, AI polish, AI chat edit and AI review are disabled or show the
      localized consent-required message. No network request is sent. Check with a proxy or a
      local loopback provider that no request arrives.
- [ ] Granting consent enables AI actions. Revoking consent disables them again and the app
      stops sending requests.
- [ ] Consent state is shown in Settings and survives a restart.

### Provider presets

For each preset: choose a model, open Settings, click Test Connection, then run one AI polish or
chat edit and one Analyze AI review.

- [ ] OpenAI-compatible: base URL, Bearer API key, `/models`, `/chat/completions`.
- [ ] Azure OpenAI: deployment base URL, `api-key` header (no Bearer), deployment name as model.
- [ ] Ollama: local loopback URL (for example `http://localhost:11434/v1/`), no API key needed.
- [ ] LM Studio: local loopback URL (for example `http://localhost:1234/v1/`), no API key needed.
- [ ] Custom: arbitrary HTTPS OpenAI-compatible URL with its own key and model id.
- [ ] Wrong URL shows the endpoint-not-found message, not a crash.
- [ ] Wrong key shows the invalid-key message and not the key itself.
- [ ] Missing model shows the model-not-found message.
- [ ] Unreachable host shows the network message.
- [ ] 429 with quota text shows quota; plain 429 shows rate limited.
- [ ] 5xx shows provider unavailable.
- [ ] No error message or log line contains the API key or contract text.

### Redaction

- [ ] With "Hide party names and addresses from AI" on, the request payload replaces real party
      names and addresses with tokens, and the response is restored locally.
- [ ] With redaction off, the original text is sent as written, and the Settings warning is
      visible.
- [ ] Redaction only applies to the AI request; stored contract text is unchanged.

### Privacy and logs

- [ ] Disabling AI (consent off, no AI action) makes zero AI network calls.
- [ ] Log files contain no contract text, intake answers, chat content, API keys, or AI
      request/response bodies.
- [ ] Update checks and license activation remain offline/notify-only as described in
      `docs/NETWORK-CALLS.md`.

## Known limits

- Automated tests use fake handlers; real provider behavior must be checked manually.
- Hosted AI credits (Max plan) are not implemented. BYOK only.
- UI screens have not been visually checked in Arabic RTL; verify layout during the manual pass.
