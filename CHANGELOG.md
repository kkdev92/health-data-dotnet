# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
From 1.0.0 onward this project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Pre-1.0 releases follow it in spirit; their breaking changes are marked **Breaking**.

The Google Health API version and the package version are **independent axes**. A new Google API
version does not by itself cause a major bump — see
[docs/compatibility.md](docs/compatibility.md).

Each release records the Discovery revision it was generated from, because that is what actually
determines the wire contract.

Dates are UTC, taken from when the packages went to nuget.org.

## [Unreleased]

## [0.15.1-alpha] - 2027-01-01

Generated from Google Health API `v4`, Discovery revision `20261216`, as 0.15.0-alpha was. The
public API is the same, and no dependency of the shipped packages moves. Two values that were
accepted are refused now: an id of `.` or `..` in a resource name, and a `MaxErrorResponseBytes`
of zero or less.

### Fixed

- A failing response always surfaces as `HealthDataApiException` with its status, whatever its body
  holds. A body that is JSON of another shape than Google's error envelope — a gateway's bare
  string, `{"error":"invalid_token"}`, an array — threw `InvalidOperationException` instead, which
  carries no status and which a handler for `HealthDataApiException` does not catch. So did a body
  whose connection dropped part-way, with an `HttpIOException`, and one that did not decompress.
  `Error` is `null` in these cases, as it already was for a body that is not JSON.
- One field of an error envelope that cannot be read no longer costs the others. A `message` that is
  not valid text, or a `code` sent as a string, now leaves `Reason`, `Status` and the rest of `Error`
  in place.
- `HealthDataClientOptions.MaxErrorResponseBytes` refuses zero and negative values where they are
  set. They were accepted, and the first failing response then threw `ArgumentOutOfRangeException`
  in place of its status.
- A resource name refuses an id of `.` or `..`. A URL reads those as this level and the one above and
  drops them before the request is sent, so the request went to a different resource: deleting
  `projects/p/subscribers/s/subscriptions/..` sent the delete to the subscriber. `Parse` and the
  builders now throw `FormatException`, `TryParse` returns `false`, and `UriTemplate.Expand` throws
  `ArgumentException`. Dots anywhere else in an id are unaffected.
- **Webhooks**: keys that have gone unconfirmed past the stale limit are refused for every request.
  Only the request that tried to fetch the keyset was refused; the ones arriving in the following
  minute, before the next attempt is allowed, were still verified against the expired keys, so during
  a long outage nearly all of them were. They now throw as the first one does.
- **Webhooks**: a body with a malformed escape in a property name or in its `type` is answered like
  any other that is not a challenge. `IsVerificationChallenge` threw `InvalidOperationException` on
  it, before the credential or the signature had been looked at, so anyone who could reach the
  endpoint could make it answer `500`.
- `EnumerateAsync` starts at the page token its request carries, for all seven operations that have
  it. The token was dropped before the first request, so an enumeration meant to resume began again
  at the first page and returned records the caller already had.
- The activity of an operation covers reading and deserializing the response, as it was documented
  to. It ended when the headers arrived, so its duration left out the body, and a body that broke off
  or did not parse was reported as `Ok` with no `error.type`. A timeout and a redirect that was not
  followed are reported as errors too, and a call its caller cancelled is reported as neither.
- **Authentication**: `CreateAuthorizationUrl` keeps a query that `AuthorizationEndpoint` already
  has. It added a second `?` after it, so the last parameter of that query swallowed `client_id` and
  the consent page could not be opened.
- **Authentication**: `HealthDataAccessToken.IsExpired` answers for every expiry. A token restored
  with `default(DateTimeOffset)` for its expiry, which is what a stored value that is missing often
  becomes, threw `ArgumentOutOfRangeException` instead of being expired.

## [0.15.0-alpha] - 2026-12-18

Generated from Google Health API `v4`, Discovery revision `20261216`. Nothing is breaking: the
public API gains four authorization scope constants, which `HealthDataScopes.ReadOnly`, `WriteOnly`
and `All` include, so an application that asks for consent to one of those sets now asks for the
new scopes as well. No operation or schema changed, and no dependency of the shipped packages moves.

### Added

- `HealthDataScopes.PregnancyReadonly`, `PregnancyWriteonly`, `SexualHealthReadonly` and
  `SexualHealthWriteonly`, which `HealthDataScopes.ReadOnly`, `WriteOnly` and `All` now include.
  Discovery revision `20261216` declares these four. It accepts the two read scopes on every
  operation that reads data points, plus `users.getIdentity`, and the two write scopes on those and
  on `dataPoints.create`, `patch` and `batchDelete`. No Google documentation page mentions them yet
  — not the Scopes guide, not any per-method reference, not the release notes — and no data type on
  the data types page is available under them, so they are recorded as Discovery-only, on the same
  rule the package already applies: an accepted-scope list only causes harm when it is too small,
  because a provider cannot select a token it is not told about.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20261216`, up from `20261210`. No
  operation or schema was added or removed. Besides the constants listed under Added, the public
  API is unchanged.
- The descriptors of `GetAsync`, `ListAsync`, `ReconcileAsync`, `RollUpAsync`, `DailyRollUpAsync`
  and `GetIdentityAsync` now offer an `IHealthDataAccessTokenProvider` all four new scopes, and
  those of `CreateAsync`, `PatchAsync` and `BatchDeleteAsync` the two write scopes, so a grant
  holding nothing but a new scope an operation offers satisfies it. Whether the live service
  accepts such a token has not been checked.

## [0.14.0-alpha] - 2026-12-13

Generated from Google Health API `v4`, Discovery revision `20261210`. The contract and
public API gain one known symptom. No operations or authorization scopes changed.

### Added

- `Symptoms.Types.Symptoms.PainfulSex` represents the wire value `PAINFUL_SEX`.
  Unrecognized values still round-trip alongside known symptoms.

### Changed

- `Kkdev92.HealthData.DependencyInjection` raises the minimum versions of
  `Microsoft.Extensions.Http` and `Microsoft.Extensions.Options` from 10.0.15 to 10.0.16.

## [0.13.0-alpha] - 2026-12-07

Generated from Google Health API `v4`, Discovery revision `20261203`. Nothing is breaking: the
public API gains 193 known values on one existing open enum, and nothing else in it changed. No
dependency of the shipped packages moves.

### Added

- Known values on `Exercise.Types.ExerciseType` for 193 more exercise types, such as `Activity`,
  `Aerobatics`, `Afrobeats` and `Aikido`. Being an open enum, it already round-tripped these values
  as unrecognised ones; they now have names. Google's reference pages do not list them yet.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20261203`, up from `20261113`. No
  operation, schema or scope was added or removed. Besides the known values listed under Added,
  the public API is unchanged.
- The generated documentation for `UpdateSettingsAsync` now says that setting an enum field to its
  `*_UNSPECIFIED` value is not supported and fails with `INVALID_ARGUMENT`, and the documentation
  for `DataPoint.Name`, `ReconciledDataPoint.DataPointName` and `PatchDataPointsRequest.Name` now
  says the data point ID is system-generated, where it said a client could provide its own of 4 to
  63 lowercase letters, digits and hyphens. The SDK enforces neither.

## [0.12.0-alpha] - 2026-11-21

Generated from Google Health API `v4`, Discovery revision `20261113`, as 0.11.0-alpha was, and
nothing generated from it changed. One change is breaking, in the Webhooks package:
`WebhookRequestResult.Notification` is replaced by `WebhookRequestResult.Notifications`, because
the guide delivers every request body as an array of notifications. The public API otherwise gains
only `HealthDataNotificationData.RecordId`.

### Breaking

- `WebhookRequestResult.Notification` is replaced by `WebhookRequestResult.Notifications`, which
  holds every notification a request delivered, in the order they arrived. The Webhooks guide
  delivers a request body as a JSON array of 1 to 99 notifications, for any mix of users and data
  types, and the `204` acknowledges all of them at once, so a single property could only ever hand
  over part of a delivery. Code that reads `Notification` no longer compiles; capture every entry
  of `Notifications` before returning the status. Where the property was null — for anything but a
  verified notification — the list is empty.

### Added

- `HealthDataNotificationData.RecordId`, the identifier of the changed record, which the guide's
  examples carry for identifiable data such as a sleep session. Until now it was dropped as an
  unknown property.

### Fixed

- `HealthDataWebhookReceiver.HandleAsync` reads a body that is a JSON array of notifications, which
  is how the guide says every notification request is delivered, a single notification included.
  It read the body as one object and threw `JsonException` on an array after the signature had
  verified, so an endpoint built as documented answered `500`, which Google retries until the
  batch expires. A bare object, which earlier versions of the guide showed for a lone
  notification, is still read, as a batch of one.
- The endpoint sample in the webhooks documentation allows a request body of 1 MiB rather than
  64 KiB. The guide states no size limit, a full batch can pass the old ceiling, and the `413` the
  sample answers past its limit is one of the responses Google discards a batch on without
  retrying. An endpoint copied from the sample should raise its limit the same way.

## [0.11.0-alpha] - 2026-11-19

Generated from Google Health API `v4`, Discovery revision `20261113`. Nothing is breaking: the
public API gains `OvulationTest.TestType` and its open enum, four known values on two existing open
enums, and the two `HealthDataJsonContext` properties for the new enum, and nothing else in it
changed. A dependency floor also moves.

### Added

- `OvulationTest.TestType`, typed as the new open enum `OvulationTest.Types.TestType` with the
  known values `TestTypeUnspecified`, `Strip`, `Digital` and `OwnMethod`. Discovery revision
  `20261113` declares the property as optional; Google's reference page for the data point
  resource does not list it yet. Until now a `testType` in a response was dropped as an unknown
  property, and a request could not carry one.
- Known values on two open enums: `OwnMethod` on `OvulationTest.Types.Result`, for an ovulation
  day the user identified by their own method rather than with a test kit, and `LimbsSwelling`,
  `FaceSwelling` and `NasalCongestion` on `Symptoms.Types.Symptoms`. Being open enums, they
  already round-tripped these values as unrecognised ones; they now have names. The reference
  page does not list them yet either.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20261113`, up from `20261012`. No
  operation, schema or scope was added or removed. Besides the members listed under Added, the
  public API gains only the two `HealthDataJsonContext` properties that carry the type
  information for `OvulationTest.Types.TestType`.
- `GetIdentityAsync` accepts every end-user scope, read or write. Discovery revision `20261030` added
  `location.readonly` and all nine `.writeonly` scopes to `users.getIdentity`, so the scopes its
  descriptor offers an `IHealthDataAccessTokenProvider` grow from eleven to twenty-one, and a grant
  holding only write scopes now satisfies it. The per-method reference page does not list those ten
  yet, and whether the live service accepts a write-only token there has not been checked.
- The generated documentation for `DailyRollUpDataPointsRequest.PageSize` now gives 90 as the
  default and the maximum, and 14 for `calories-in-heart-rate-zone`, `heart-rate`, `active-minutes`
  and `total-calories`, instead of repeating the figures `RollUpDataPointsRequest` documents. The
  SDK sends `PageSize` as set and enforces neither.
- `Kkdev92.HealthData.DependencyInjection` depends on `Microsoft.Extensions.Http` and
  `Microsoft.Extensions.Options` 10.0.15 or later, up from 10.0.13.

## [0.10.1-alpha] - 2026-10-24

Generated from Google Health API `v4`, Discovery revision `20261012` — the same contract and the
same public surface as 0.10.0-alpha. Only a dependency floor moves.

### Changed

- `Kkdev92.HealthData.DependencyInjection` depends on `Microsoft.Extensions.Http` and
  `Microsoft.Extensions.Options` 10.0.13 or later, up from 10.0.12.

## [0.10.0-alpha] - 2026-10-13

Generated from Google Health API `v4`, Discovery revision `20261012`. Nothing is breaking: the
public API gains `DataPointsResource.EnumerateAsync(DailyRollUpRequest)` and the three members it
is built from, and nothing else in it changed.

### Added

- `DataPointsResource.EnumerateAsync(DailyRollUpRequest)`, which streams the days of a daily
  roll-up across pages, and the members it is built from:
  `DailyRollUpDataPointsResponse.NextPageToken`, and `WithPageToken` on `DailyRollUpRequest` and
  `DailyRollUpDataPointsRequest`. Discovery revision `20261002` gave the `dailyRollUp` response a
  next page token; until then the operation accepted a page token and returned none, so it had no
  enumeration helper. The per-method reference page does not show the token yet, and whether the
  live service returns one has not been checked. If it never does, enumeration returns the one page.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20261012`, up from `20261001`. The
  public API gains the four members above and nothing else; no operation, schema or scope was added
  or removed.
- The generated documentation for the parent or name of every data point operation now says the
  user segment may be either the alias `me` or the user's numeric Health User ID, with an example of
  each. When measured, five of the six data point collection operations refused a parent carrying
  the numeric id. That has not been measured again, so the advice to build parents from
  `UserName.Me` stands; `me` is accepted either way.

## [0.9.0-alpha] - 2026-10-02

Generated from Google Health API `v4`, Discovery revision `20261001`. One change is breaking:
`HealthDataScopes.LocationWriteonly` is removed, because no Google source documents the scope any
more. Otherwise the public API is unchanged, and four read operations accept two more scopes.

### Breaking

- `HealthDataScopes.LocationWriteonly` is removed, and `HealthDataScopes.All` and
  `HealthDataScopes.WriteOnly` no longer include `googlehealth.location.writeonly`. No operation
  accepts it any more: `dataPoints.create`, `patch` and `batchDelete` no longer list it. Discovery
  withdrew the scope at revision `20260826`, but the reference pages for those three operations
  went on listing it, which is why 0.3.0-alpha kept the constant and said the decision would be
  revisited if they stopped. They stopped when they were updated on 2026-10-01, and the Scopes guide
  does not list it, so no Google source documents it as accepted. Code that names the constant no
  longer compiles. For GPS routes and location tracking, Google's Workouts guide lists
  `activity_and_fitness.writeonly` (`HealthDataScopes.ActivityAndFitnessWriteonly`) as the scope to
  write with.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20261001`, up from `20260928`. No
  operation, schema or property changed.
- `dataPoints.get`, `rollUp`, `dailyRollUp` and `reconcile` accept `ecg.readonly` and
  `irn.readonly`, which Discovery revision `20260929` added to them and their reference pages now
  list. `dataPoints.list` already accepted both. The scopes a token provider is given for those four
  operations now include them.

## [0.8.0-alpha] - 2026-09-29

Generated from Google Health API `v4`, Discovery revision `20260928`. The public API gains
`ListDataPointsRequest.DataSourceFamily` and nothing else, and a listing that leaves it unset sends
the same request as before.

### Added

- `ListDataPointsRequest.DataSourceFamily`, sent as the `dataSourceFamily` query parameter that
  Discovery revision `20260928` adds to `dataPoints.list`. It restricts a listing to one data
  source family, given as a full resource name such as
  `users/me/dataSourceFamilies/google-wearables`; the families are `all-sources` (the default),
  `google-wearables`, `google-sources` and `self-sources`. `EnumerateAsync` keeps it on every page.
  Left unset, nothing is sent, so existing calls are unchanged. Only Discovery documents the
  parameter on `list` so far: the per-method reference page does not list it, and the Filters
  guide names `reconcile`, `rollUp` and `dailyRollUp` as the operations that take a family.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20260928`, up from `20260923`. The
  public API gains `ListDataPointsRequest.DataSourceFamily` and nothing else; no operation, schema
  or scope was added, removed or altered.
- The generated documentation carries Google's rules for the new parameter. `list` now says what
  `reconcile`, `rollUp` and `dailyRollUp` already did: a caller holding only a `.writeonly` scope
  for the data type reads only the data it wrote itself. On the `sleep`, `food` and
  `food-measurement-unit` data types, `list` cannot filter by family: a request that names one
  fails with `INVALID_ARGUMENT`, and one that is restricted only by the caller's scopes fails with
  `PERMISSION_DENIED`. These are the service's rules; this package does not check them before
  sending a request.
- `HeartRateVariability.Metadata` is no longer described as metadata used in first-party surfaces;
  its documentation now reads "Additional information about the heart rate variability
  measurement". The 0.5.0-alpha entry's expectation that a third-party token would not populate it
  rested on the earlier wording.

## [0.7.0-alpha] - 2026-09-27

Generated from Google Health API `v4`, Discovery revision `20260923`. The public API gains the
twelve `Moods.Types.Moods` values below and nothing else, and no behaviour of this package
changed: the rest of the revision is Google's descriptions, which the generated documentation now
carries.

### Added

- Twelve known values on the open enum `Moods.Types.Moods`: `Depressed`, `Good`, `LowEnergy`,
  `ObsessiveThoughts`, `Panic`, `Playful`, `Pleased`, `Sensitive`, `Sleepy`, `Swings`, `Unhappy`
  and `VerySelfCritical`. Discovery revision `20260923` declares them. Being an open enum, it
  already round-tripped these values as unrecognised ones; they now have names. The per-method
  reference page does not list them yet.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20260923`, up from `20260909`. No
  operation, schema, property or scope was added, removed or altered, and the public API gains the
  twelve `Moods.Types.Moods` values and nothing else.
- The generated documentation carries what the revision adds to Google's descriptions: the range
  a value must fall in, on the measurement fields Google now bounds (for example
  `HeartRate.BeatsPerMinute`, `[1, 300]`); that `Profile.Name` and `Settings.Name` are read-only;
  and the `users/me/dataSourceFamilies/self-sources` family on `ReconcileRequest`,
  `RollUpDataPointsRequest` and `DailyRollUpDataPointsRequest`. That last one matters to a caller
  holding only a `.writeonly` scope for a data type: those reads are implicitly restricted to the
  data it wrote itself, and naming any other family fails with `PERMISSION_DENIED`. These are the
  service's rules; this package does not check them before sending a request.

## [0.6.0-alpha] - 2026-09-24

Generated from Google Health API `v4`, Discovery revision `20260909` — the same contract and the
same public API as 0.5.0-alpha. What changed is behaviour, and three of the changes are breaking.

### Breaking

- `GoogleTimestamp.Parse` and `TryParse` read an RFC 3339 date-time and nothing wider: a date, `T`,
  a time with seconds, an optional fraction, and an offset — `Z`, or `+hh:mm` / `-hh:mm` up to the
  `23:59` the grammar allows. `t` and `z` are read in lower case too, as RFC 3339 permits. They used
  to accept whatever `DateTimeOffset.TryParse` does, which reads a time of day on its own as that
  time on the current date, a date as midnight, and a date-time without an offset as UTC. Code
  relying on one of those now gets `false`, or a `FormatException`, instead of a guess. Timestamps
  in responses and webhook notifications are read by the same rule; the service sends RFC 3339, so
  those read as before.
- `HealthDataJson.ReadOptions` and `WriteOptions` are read-only from the start. The serializer
  locks options on their first use, but code that reached these first could change them — how
  nulls are written, for one — and so change every request the process sent. Such a change now
  throws `InvalidOperationException`. `HealthDataOutputOnlyProperties.ByType` and
  `HealthDataUnionMembers.ByType` are frozen, and the write contract no longer reads them: it reads
  its own copy of the names, taken as each table is initialized. Declared read-only, the tables
  could be changed through a cast to `Dictionary`, and an element of their arrays can always be
  assigned. Either, done before the SDK first wrote a type, would have switched off the output-only
  rule or the one-measurement rule for that type in every request the process sent.
- `GoogleDuration` holds what a protobuf `Duration` can: seconds from -315,576,000,000 to
  315,576,000,000, about ten thousand years either way. The constructor and `FromTimeSpan` throw
  `ArgumentOutOfRangeException` past that, and `Parse` and `TryParse` refuse it, as protobuf's own
  JSON parsers do — the service could never have accepted such a value. It used to hold any `long`,
  and a value that large was not harmless: `ToTimeSpan` wrapped its tick count around into a wrong
  answer, and `ToString` threw for `long.MinValue`. The constructor's range errors no longer quote
  the value, which can be part of a health record.

### Changed

- Reading a response no longer allocates a string for each int64, timestamp and duration value in
  it. Each value was turned into a string only to be parsed and dropped; its characters are now
  unescaped into a buffer on the stack instead, and the parser reads them exactly as it read the
  string.
- A request body is serialized straight to UTF-8. It was serialized to a string and then encoded,
  a second copy of the whole body that the wire never saw. The bytes sent, the `Content-Type` and
  the `Content-Length` are unchanged.
- Building a request URL no longer splits a resource name into segments and joins them back when
  nothing in it needs escaping, which is the usual case.
- Writing a data point no longer allocates to check that it carries one measurement. The check
  gathered the name of every measurement it found into a list that only a refusal reads; it now
  counts them, and names them only when it refuses the request.
- `Kkdev92.HealthData.DependencyInjection` depends on `Microsoft.Extensions.Http` and
  `Microsoft.Extensions.Options` 10.0.12 or later, up from 10.0.10.

### Fixed

- A timestamp with 100-nanosecond precision is written with nine fractional digits, the last two
  zero. It was written with six, so the seventh digit was dropped from every request that carried
  one — including a value that had just been read from the service. A fraction longer than seven
  digits is now read when the digits past the seventh are zeros, so every timestamp reads back what
  it wrote; a non-zero digit there is still refused rather than truncated.

## [0.5.0-alpha] - 2026-09-18

### Added

- `HealthDataScopes.LoggedSymptomsReadonly`, `MindfulnessReadonly` and
  `ReproductiveHealthReadonly`. Discovery revision `20260909` declares these three and accepts them
  on every operation that reads data points, plus `users.getIdentity`. They are the read half of the
  Women's Health scopes whose write-only counterparts shipped on 2026-08-17. No Google documentation
  page lists them yet — not the Scopes guide, not any per-method reference — so they are recorded as
  Discovery-only, on the same rule the package already applies: an accepted-scope list only causes
  harm when it is too small, because a provider cannot select a token it is not told about.
- `HeartRateVariabilityMetadata`, carrying `HighFrequencyPower` and `LowFrequencyPower`, reachable
  through the new `HeartRateVariability.Metadata` property. Google describes the property as
  metadata used in first-party surfaces, so a third-party token is not expected to populate it; it
  is generated because it is reachable, and omitting a reachable schema would make the model
  incomplete against the wire.

### Changed

- Generated from Google Health API `v4`, Discovery revision `20260909`, up from `20260826`. The
  change is additive throughout: no operation, schema, property or scope was removed or altered.
- `RollUpDataPointsRequest.WindowSize` and `DailyRollUpDataPointsRequest.WindowSizeDays` now
  document what happens when the requested range is not an exact multiple of the window: the final
  bucket is truncated at the upper endpoint of the range and covers a shorter duration. This is a
  clarification Google added to the contract, not a behaviour change in this package — but it is
  the kind of thing a caller bucketing results needs to know.
- `Profile` no longer lists `googlehealth.activity_and_fitness` alongside its `.readonly` form in
  the per-property scope notes. Google dropped the bare form from the descriptions; it was never a
  declared scope.

## [0.4.0-alpha] - 2026-08-31

Generated from Google Health API `v4`, Discovery revision `20260826` — the same contract and the
same generated surface as 0.3.0-alpha. What changed is inside.

### Added

- `HealthDataClientOptions.TimeProvider`. One thing reads it: a `Retry-After` sent as an HTTP-date
  has to be turned into a duration, and that subtraction needs a now. It used to be
  `DateTimeOffset.UtcNow`, which left the arithmetic with no way to be tested — the same defect the
  retry handler fixed long ago.

### Changed

- Reading a response no longer resumes on the caller's synchronization context. Every explicit
  `await` in the transport already declined to, but the disposal at the end of an `await using`
  declaration did not, so one step of each read came back to a UI or classic ASP.NET context that a
  library has no business returning to.
- An access token refused for an address that is not absolute now says `(not an absolute address)`
  where it said `(no address)`. The four places that describe an address to complain about it share
  one implementation, and this was the wording the other three used. Every other message is
  unchanged, character for character.

### Fixed

- An error response and a fetched keyset were each copied a second time on the way in, because the
  JSON reader has no overload for the form they already had. The error path did it on every failed
  request, up to its size limit.

## [0.3.0-alpha] - 2026-08-31

Regenerated from Google Health API `v4`, Discovery revision `20260826`.

### Added

- 36 values on `Symptoms.Types.Symptoms`, from `ABDOMINAL_PAIN` to `VOMITING`. Additive: the type
  is an open enum, so a value Google adds is already readable without them — the constants only
  save callers from writing the wire string themselves.
- The read operations on `dataPoints` — `list`, `get`, `rollUp` and `dailyRollUp` — now list the
  seven writeonly scopes Google added to them, so a token provider is told about a scope that
  would work rather than being left to discover it.

### Changed

- `dataPoints.reconcile` no longer lists `googlehealth.location.writeonly`. Google withdrew it from
  Discovery and the method's reference page has never carried it, so no source documents it as
  accepted there.

### Notes

`HealthDataScopes.LocationWriteonly` stays. Discovery withdrew the scope, but the reference pages
for `dataPoints.create`, `patch` and `batchDelete` still document it as accepted, and this SDK gives
the per-method reference precedence over Discovery — removing the constant would be a breaking
change made on one source of two. Those three pages are now watched by the scheduled check, so if
they stop listing it the decision gets revisited rather than quietly outliving its evidence.

Confirmed against Google's authorization server on 2026-08-31: a consent request that includes the
scope is still granted it.

## [0.2.3-alpha] - 2026-08-20

Generated from Google Health API `v4`, Discovery revision `20260805` — the same contract and the
same public surface as 0.2.2-alpha. One reading defect, found by pointing the SDK at five years of
a real account.

### Fixed

- A response carrying `"NaN"` for a `double` is now readable. The service sends the named
  floating-point literals as JSON strings, which is what the protobuf JSON mapping prescribes and
  what `System.Text.Json` rejects by default, so a single such value failed the whole response.
  Measured on `daily-sleep-temperature-derivations`: six points out of 1,719 carried
  `"baselineTemperatureCelsius": "NaN"`, and the first of them cost the other 1,713. Writing
  accepts them too — this API has no field mask, so an update is a read, a change and a send of
  the whole point, and a value that could be read but not sent back would make the point
  uneditable.

### Changed

- `PackageProjectUrl` now points at <https://kkdev92.dev/> rather than repeating the repository
  URL. nuget.org shows "Project website" and "Source repository" as separate links, and both led
  to the same place. The repository stays where the code, the docs and the issues are.

## [0.2.2-alpha] - 2026-08-16

Generated from Google Health API `v4`, Discovery revision `20260805` — the same contract and the
same public surface as 0.2.1-alpha. **No code changed in this release.** What ships is the readme
on nuget.org and the documentation comments the package carries, both of which now describe a
contract that has been exercised end to end rather than one that mostly had not.

### Changed

- **The readme no longer says eight operations have never been run, or that webhook delivery is
  unverified.** Both were true when written and are not now.

### Added

- **`ReleaseVersionTests`.** Five values a release has to move — `VersionPrefix`, the newest
  changelog entry, its date, `PackageValidationBaselineVersion`, and the readme's status line —
  are each only correct relative to the others, and nothing was comparing them. That is how the
  changelog said `unreleased` for a version already on nuget.org, and how the readme's status line
  went a release stale. The tests read what is already written down rather than asking the network,
  so getting one wrong fails the build.

### Notes

- **The eight project operations have now been run against the live service**, so every operation
  in the contract has been. Seven of the eight succeed; `subscriptions.patch` is answered
  `400 INVALID_ARGUMENT` with no details for every body tried, including an empty one, and the
  same is true of patching a subscriber's `subscriberConfigs` — patching its `endpointUri` works.
  What they turned up is documented rather than worked around:

  - **A token cannot carry both scope families.** A grant that includes `cloud-platform` beside the
    `googlehealth.*` scopes is refused by every user-facing operation with
    `403 DISALLOWED_OAUTH_SCOPES`. The two credential contexts this SDK has always modelled are not
    a tidiness preference; the service enforces them. See
    [docs/authentication.md](docs/authentication.md#two-credential-contexts-not-one).
  - **`ProjectName` must be the project number.** The project id string is answered
    `403 PERMISSION_DENIED`, and the pattern cannot tell them apart.
  - **`Subscription.User` is `users/{healthUserId}`**, not the bare id `getIdentity` returns.
  - **Two more reasons that are not in the catalogue**: `IAM_PERMISSION_DENIED` when the scope is
    right and the caller has no role on the project, joining
    `ACCESS_TOKEN_SCOPE_INSUFFICIENT`. Both are refused before the Health service sees the request,
    which is why neither is in its error list. See
    [docs/runtime.md](docs/runtime.md#a-missing-scope-is-refused-in-two-places-and-only-one-of-them-is-in-the-catalogue).

- **Webhook delivery is verified end to end.** Creating a subscriber makes Google send the two
  verification challenges to the endpoint, and the receiver in `Kkdev92.HealthData.Webhooks`
  answered them `201` and `401` as the guide requires. Updating the endpoint verifies again.

## [0.2.1-alpha] - 2026-08-16

Generated from Google Health API `v4`, Discovery revision `20260805` — the same contract as
0.2.0-alpha, and the same public surface. **No code changed in this release.** What ships is the
readme on nuget.org, the documentation comments the package carries, and one thing about how the
package is built.

### Changed

- **The package-validation baseline is back on**, pointing at `0.2.0-alpha`, so a binary breaking
  change now fails the pack again. It was left out of 0.2.0-alpha because that release reshaped
  the whole surface deliberately; this is the release to restore it in, because the surface here is
  identical and the comparison came back clean without a single suppression. Restoring it during a
  release that does change the surface would mean separating real breaks from the noise of turning
  the validator on, at the same time.

- **`HealthDataErrorDetail.Metadata` no longer claims to name the missing scope.** It said the
  metadata answers "which scope", which was asserted rather than measured. What a real refusal
  carries is `service` and `method`, naming the RPC. The remark now says the metadata narrows the
  reason without promising any particular key.

### Notes

Everything below is about the service rather than about this package. None of it is fixable here,
which is why it is written down.

- **A missing scope is refused in two places, and only one of them is in the catalogue.**
  `MISSING_OAUTH_SCOPE` is the service's and is documented. A token carrying none of an
  operation's accepted scopes never reaches the service: Google's front end refuses it with
  `PERMISSION_DENIED` and the reason `ACCESS_TOKEN_SCOPE_INSUFFICIENT`, which is not in the
  catalogue — so it is not a constant on `HealthDataErrorReasons` and does not reach the exception
  message. It does reach `Reason`, which is unfiltered on purpose. The catch clause in
  [docs/runtime.md](docs/runtime.md#a-missing-scope-is-refused-in-two-places-and-only-one-of-them-is-in-the-catalogue)
  compares both; the one printed there before this release compared only the first and matched
  neither refusal in practice.

- **Five of the thirteen operations 0.2.0-alpha recorded as never run have now been run.** All of
  the writes: a data point created, patched and deleted in a real account, and the two profile
  patches sent with the values they had just read back. Seventeen of the twenty-five have now been
  exercised against the live service. The eight that remain are the project operations, which need
  `cloud-platform`. Nothing in the package changed — the note in 0.2.0-alpha was true when it
  shipped and is left as it was.

- **A name the service returns is refused as a `parent` by most of the data point collection.**
  `list` returns names carrying the numeric user id, and `list`, `reconcile`, `rollUp`,
  `dailyRollUp` and `batchDelete` answer `400 INVALID_ARGUMENT` to that form, while `create` and
  `pairedDevices.list` accept it. Build parents from `UserName.Me`; a name inside a request body is
  fine as it arrived. Measured, not derivable from Discovery, and not something this SDK can
  paper over — `users/{id}` is correct when a subscription names a user other than the caller. See
  [docs/data-points.md](docs/data-points.md#use-usernameme-for-a-parent-even-when-you-have-a-name-from-the-service).

- **Following the cursor can return fewer records than exist.** The service drops records that
  share a timestamp with the last record of a page: no error, no duplicate, the enumeration simply
  ends short. How exposed you are depends on how tied the timestamps are rather than on how small
  the page is, so a data type whose entries all carry the same instant each day is the one to
  watch. `EnumerateAsync` returns exactly what the same cursor returns when it is walked by hand —
  the same records in the same order — so there is nothing in this package to fix. See
  [docs/operations.md](docs/operations.md#following-the-cursor-can-return-fewer-records-than-exist).

## [0.2.0-alpha] - 2026-08-15

Generated from Google Health API `v4`, Discovery revision `20260805` — the same contract as
0.1.0-alpha. Everything here is a change to the shape of the SDK, not to what it talks to.

The reason for all of it is one thing: 0.1.0-alpha was built without a consumer, and then an
application was built on it. Eleven pieces of friction came back, and this release is those eleven
answered. **Every one of them is breaking**, which is what an alpha is for.

### Breaking

- **Resource names are types.** `Name` and `Parent` no longer take `string`. Each of the eleven
  name shapes in the contract is a generated type in `Kkdev92.HealthData.Names`, built from the
  regular expression Discovery already states for that parameter — which the generator was reading
  and rendering as a doc comment above a `string`.

  ```csharp
  // before: compiles, is sent, answers 400
  new GetPairedDevicesRequest { Name = "users/me/dataTypes/steps/dataPoints/abc" }

  // now
  new GetPairedDevicesRequest { Name = UserName.Me.PairedDevice("abc") }
  ```

  Build a name from its parts — `UserName.Me.DataType("steps").DataPoint(id)` — or parse one that
  came from a response with `PairedDeviceName.Parse(point.Name!)`. There is no implicit conversion
  in either direction, deliberately.

- **Models moved to `Kkdev92.HealthData.Models`, request envelopes to `.Requests`.** 249 of the
  core assembly's 270 public types were in one namespace; typing `Kkdev92.HealthData.` offered every
  measurement, request, response and enum at once.

- **Open enums are nested inside the model that declares them.** `SettingsDistanceUnit` is
  `Settings.Types.DistanceUnit`, protobuf style — the same shape anyone who has consumed a Google
  API from C# has seen. They are still not C# enums, and their documentation now says so:
  `Enum.TryParse` compiles against them and throws at run time. Use `FromValue`.

- **Requests are records**, so `with` covers "the same call, one page on". `WithPageToken` is public
  rather than internal for the same reason. Every request overrides `ToString` to return its type
  name: a record prints every property, and a request's properties are whose record it is and what
  is being asked of it.

- **`ScopeCombination` exists once.** The duplicate in `Kkdev92.HealthData.Authentication` is gone;
  `Kkdev92.HealthData.Http.HealthDataScopeCombination` is the one. `ScopeRequirement.For(descriptor)`
  replaces the two-arm switch every caller was writing.

- **`CreateAuthorizationUrl` takes `GoogleAuthorizationUrlOptions`** instead of six parameters, two
  of them `bool` — the pair that decides whether the grant comes back with a refresh token.

- **An empty field mask is refused**, by `GoogleFieldMask.Parse("")` and by the request builder. Its
  wire meaning is undefined — `field_mask.proto` says implementations differ — and it used to be
  silently converted into "no mask", which AIP-134 defines as "replace the fields present in the
  body". `Parse` also stopped dropping empty segments (`"a,,b"` was becoming two paths) and now
  rejects anything that is not a field path, `*` excepted.

- **A union carrying two measurements is refused when the request is written.** `DataPoint` is a
  name plus forty-two mutually exclusive members and nothing stopped setting two; the service
  refuses it and says which operation failed, not which pair. The message names both. Reading two
  still works — refusing a response would drop a person's data over a client-side rule.

### Added

- **`HealthDataScopes.ReadOnly` / `.WriteOnly` / `.Project` / `.All`.** An application that reads
  and gates writes had no way to ask which scopes are which, and the first one built on this SDK
  matched on the string `".writeonly"`. The classification is declared in `semantics.json`: deriving
  it from the HTTP method is wrong, because `rollUp`, `dailyRollUp` and `reconcile` are POSTs that
  read — measured, the method disagrees with the scope in 5 of 19 cases.

- **`HealthDataGeneratedDataTypes`** — all 43 data types with the operations Google documents for
  each, and the snake_case name filters are written against. None of this is in Discovery, which is
  why asking `steps` for a `get` answers `400 UNSUPPORTED_DATA_TYPE_ACTION`. It is metadata and the
  SDK never consults it before sending: `Find` returning null means "not in the table", not "not
  supported".

- **`AddHealthDataWebhooks()`** in the dependency-injection package, which fixes the lifetimes the
  webhook constructors do not state — the key provider holds the cache, so it is a singleton, and
  its `HttpClient` has to outlive a request. No receiver is registered when no secret is configured,
  because one without a secret answers 401 to Google's verification challenge.

- **`HealthDataErrorDetail.Metadata`**, typed. It holds which scope is missing when the reason only
  says `MISSING_OAUTH_SCOPE`, and reaching it meant walking `Raw`. Still out of exception messages.

- **`HealthDataWebhookReceiver.VerificationChallengeBody`** — the body was documented in prose and
  nowhere reachable, so every test that posted one wrote the literal again.

- **`EnumerateAsync` for `dataPoints.rollUp`.** It pages through its body rather than the query and
  was excluded for that reason alone; what decides whether enumeration is possible is the response,
  and its response returns a cursor. `dailyRollUp` is still the one operation without one — it
  accepts a page token and returns none — and now says so on the property.

### Fixed

- The packaged XML documentation no longer describes private members. 134 entries, private fields
  included, were being shipped; Microsoft's own guidance on the switch is that documenting private
  members "exposes the inner (potentially confidential) workings of your library", and there is no
  compiler option for it.

### Notes

- **The package-validation baseline is absent for this release**, and for this release only.
  Comparing this surface against 0.1.0-alpha would produce hundreds of intentional CP0002s. The
  build now refuses to go past 0.2.0 without one, so the exemption cannot be inherited.

- **Thirteen of the twenty-five operations have never been run against the live service.** Five are
  writes, which need a write scope and would change a real person's health record; eight are the
  project operations, which need `cloud-platform`. Both are refused before a request is built when
  the corresponding gate is off. The other twelve were exercised end to end against Google.

- Webhook signature verification has been tested against crafted requests, not against a real
  delivery from Google — that needs a subscriber, which needs `cloud-platform`.

## [0.1.0-alpha] - 2026-08-12

First public build. Generated from Google Health API `v4`, Discovery revision `20260805`.

### Added

- **`Kkdev92.HealthData`** — resource clients for 25 of the 27 operations Discovery declares, 138
  generated models, 58 open enums, 19 scope constants and 58 error reasons. Zero third-party
  runtime dependencies.
- **`Kkdev92.HealthData.Authentication`** — authorization URL, authorization-code and refresh
  exchange, PKCE (S256), scope model, and the token provider abstraction the client resolves per
  request. No token storage; that stays with the application.
- **`Kkdev92.HealthData.DependencyInjection`** — `AddHealthData()`, `IHttpClientFactory` wiring and
  handler composition. The only package that references `Microsoft.Extensions.*`.
- **`Kkdev92.HealthData.Webhooks`** — Tink-format ECDSA signature verification against the raw
  request bytes, keyset fetch and cache, and endpoint verification. No Tink dependency.
- Pagination helpers (`EnumerateAsync`) for every operation whose response carries a page token.
- Opt-in retry with a classification per operation, full jitter, and `Retry-After` taking priority.
- `ActivitySource` diagnostics under `Kkdev92.HealthData`, with a tag list that carries no
  identifier.
- `NOTICE`, packed into every package, recording the CC BY 4.0 attribution for documentation text
  reproduced from Google's Discovery document.

### Notes

- Targets `net10.0` only.
- Retry is **off** unless a retry handler is added. A client that silently re-sends writes is a
  liability on an API that stores health data.
- Google's errors catalogue defines `API_PRIVATE_PREVIEW_ACCESS_DENIED`, so calling the live API
  may require access to be granted on Google's side regardless of OAuth setup.
- **Verified against the live service:** the full OAuth authorization flow, and
  `dataPoints.list` reading back thousands of real points with pagination following the cursor.
  The remaining operations are checked against the committed specification and fixtures only.
- Two bugs were found by using it against real data rather than fixtures, and are fixed here:
  `DataPoint.GetKind()` resolving every real data point to `DataSource` — `dataSource` is metadata
  carried by every point, not one of the things a point can be — and token-endpoint failures being
  reported as a bare status with the RFC 6749 reason discarded, which made the seven-day refresh
  expiry indistinguishable from a malformed request. Both were invisible to fixtures.

[Unreleased]: https://github.com/kkdev92/health-data-dotnet/compare/v0.15.1-alpha...HEAD
[0.15.1-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.15.1-alpha
[0.15.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.15.0-alpha
[0.14.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.14.0-alpha
[0.13.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.13.0-alpha
[0.12.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.12.0-alpha
[0.11.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.11.0-alpha
[0.10.1-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.10.1-alpha
[0.10.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.10.0-alpha
[0.9.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.9.0-alpha
[0.8.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.8.0-alpha
[0.7.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.7.0-alpha
[0.6.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.6.0-alpha
[0.5.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.5.0-alpha
[0.4.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.4.0-alpha
[0.3.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.3.0-alpha
[0.2.3-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.2.3-alpha
[0.2.2-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.2.2-alpha
[0.2.1-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.2.1-alpha
[0.2.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.2.0-alpha
[0.1.0-alpha]: https://github.com/kkdev92/health-data-dotnet/releases/tag/v0.1.0-alpha
