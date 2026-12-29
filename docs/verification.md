# Service observations and SDK behavior

[HealthData](../README.md) · [All guides](README.md)

These are observations recorded by the project for this contract snapshot. Recheck an affected operation before relying on a workaround.

## Live service coverage

The project exercised 25 operations. Of those, 24 returned a response of the intended kind, including five writes. The project also checked the webhook challenge with a live endpoint. Read the observations below before implementing subscription updates or exporting complete histories.

## What Is Guaranteed

- **The checked-in generated sources match the specification.** `codegen verify` regenerates and
  compares byte for byte, on both Linux and Windows, so a hand-edit or a stale checkout fails CI
- **The public surface does not move by accident.** An approved API snapshot covers all four
  shipping assemblies; any addition, removal or rename shows up as a diff a reviewer has to accept
- **Unknown enum and union members round-trip.** An unknown enum value is the string it arrived
  as, so it costs nothing; an unknown union member is held in a dictionary and costs an
  allocation, which is the price of not deleting it from someone's record
- **Nothing is retried unless you ask.** Retry is opt-in, and even then a write is never resent
- **SDK activities omit request URLs.** The underlying .NET HTTP instrumentation can still record
  a URL containing the user and data type. [Review trace redaction](../PROJECT_GUIDE.md#traces-can-leak-resource-names--action-required) before exporting spans.
- **A published package contains only what it should.** Its entries are asserted against an
  allowlist, and scanned — binaries included — for local paths

---

## Known Limitations

- **Subscription updates.** The service returned `400 INVALID_ARGUMENT` without field violations
  for each tested `subscriptions.patch` request. Updating a subscriber's `subscriberConfigs` also failed,
  while updating `endpointUri` worked. Delete and recreate is the way through. Recheck current
  behavior before changing subscriptions.
- **Subscriber operations use a separate project credential.** User-facing requests failed with
  a token carrying `cloud-platform` alongside `googlehealth.*` scopes.
  See [authentication](authentication.md#two-credential-contexts-not-one).
- **A name from the service cannot always be used as a parent.** `list` returns names carrying the
  numeric user id, and five of the six data point collection operations refused it when measured —
  build parents from `UserName.Me`, which works either way. Discovery revision `20261216` describes
  the parent of each of those operations as taking either `me` or the numeric id; the refusals have
  not been measured again since. See
  [`docs/data-points.md`](data-points.md#use-usernameme-for-a-parent-even-when-you-have-a-name-from-the-service)
- **Pagination can miss records.** In the project's tests, records with the same timestamp
  as the last record of the previous page were sometimes absent from subsequent pages.
  Manual pagination and `EnumerateAsync` gave the same result.
  See [pagination observations](operations.md#following-the-cursor-can-return-fewer-records-than-exist).
- **Access may be gated.** `API_PRIVATE_PREVIEW_ACCESS_DENIED` exists in the errors catalogue
- **`net10.0` only.** There is no multi-targeting and none is planned
- **Two operations are not exposed.** The SMART Health Links pair is excluded on purpose; see
  [`docs/operations.md`](operations.md)
- **No long-running operation polling.** Google's API declares no operations resource, so this
  package does not invent one that would have to guess a URL
- **No token storage.** Persistence, encryption and key management stay with your application

---

## How It Works

The project records a reviewed, canonicalized Discovery snapshot in `spec/`.
A manual fetch updates the snapshot. Normal builds use the committed files.
The offline generator applies the operation allowlist and semantic overrides,
and CI compares its output to the checked-in C# byte for byte.
See [code generation](code-generation.md) for the update procedure.

## Platform Requirements

| Component | Requirement |
| --- | --- |
| .NET | `net10.0` — single target, no multi-targeting |
| Language | C# 14; `LangVersion` is never `latest` or `preview` |
| Runtime dependencies | Core, Authentication and Webhooks have no third-party runtime dependencies. `Microsoft.Extensions.*` in `.DependencyInjection` only |
| Native AOT | supported and exercised in CI on a real consumer application |
| Trimming | `IsAotCompatible`; the trim and AOT analyzers report no IL warnings |
| SDK (to build) | the floor in `global.json`; `rollForward: latestFeature` takes a newer one |
| Google Health API | `v4`, Discovery revision `20261216`, snapshot verified 2026-12-17 |

The Google Health API version and this package's version are **independent axes**. A new Google
API version does not by itself cause a major bump.

---

## Security and Privacy

- **No Telemetry**: the packages collect no usage data, and open no connection that a call of
  yours does not map to. They do make network requests — an API client is nothing else — but only
  these: the API request itself, Google's token endpoint when you call `GoogleOAuthClient`, and
  Google's published keyset when you verify a webhook signature. Nothing goes anywhere on a timer
- **Credential destinations.** The authorization handler allows the Google Health API and loopback
  by default. Additional origins and custom OAuth endpoints require explicit configuration.
  Review the [credential rules](authentication.md#where-credentials-are-allowed-to-go) before using a proxy.
- **Credential storage.** The SDK does not persist tokens. A static token provider and an
  OAuth client can retain their supplied credentials in memory for their lifetimes.
- **Payloads Stay Out of Diagnostics**: exception messages carry the operation id, HTTP status and
  machine-readable reason, and nothing else — the parsed envelope stays on `Error` for callers
  with somewhere safe to put it
- **Models Do Not Print Themselves**: they are classes rather than records precisely so that
  interpolating one does not spell out a person's measurements
- **Webhook Payloads Are Untrusted Input**: signatures are verified against the raw received
  bytes before parsing, and a notification is only ever populated after that succeeds
- **Bounded Reads**: an error body is read under a byte limit rather than buffered freely

Using this SDK does not by itself make an application compliant with Google's
[Health API Developer and User Data Policy](https://developers.google.com/health/policies/health-api-developer-user-data-policy).
Privacy policy, scope minimisation, encryption at rest and key management remain your
responsibility.

For vulnerability reporting, see [SECURITY.md](../SECURITY.md).

## Further reading

- Built against the [Google Health API](https://developers.google.com/health); this is a
  third-party project, not affiliated with, endorsed by or sponsored by Google. "Google" and
  "Google Health" are trademarks of Google LLC, used here only to identify the API this software
  interoperates with
- Google's own client for this API is
  [`Google.Apis.GoogleHealthAPI.v4`](https://www.nuget.org/packages/Google.Apis.GoogleHealthAPI.v4)
- Webhook signatures follow [Tink](https://github.com/tink-crypto/tink-java)'s format, verified
  against its source, though no Tink dependency is taken
- Tested with [xUnit](https://xunit.net/) and measured with
  [BenchmarkDotNet](https://benchmarkdotnet.org/)
