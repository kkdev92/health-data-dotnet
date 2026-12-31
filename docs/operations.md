# Operations

The 25 operations this SDK exposes from Google Health API `v4`, Discovery revision `20261216`.

This table is maintained by hand from the committed snapshot. The descriptors it describes are
generated — they are available at runtime on `HealthDataGeneratedOperations`, and those cannot
drift from the contract — but nothing regenerates or checks this page, so treat the code as the
answer where the two disagree.

**Retry** is a design decision of this SDK, not something Google publishes:

| Classification | Meaning |
|---|---|
| `Safe` | Read-only. Retried when retry is enabled |
| `Idempotent` | Repeating it converges on the same state |
| `SemanticallySafe` | Computes a projection without storing anything |
| `Never` | A write that must not be resent automatically |

Retry is opt-in in all cases; how to turn it on is in [runtime.md](runtime.md#retry). What a
change to any of this means for the package version is in
[compatibility.md](compatibility.md).

```mermaid
flowchart LR
    C["HealthDataClient"]
    C --> U["Users"]
    C --> P["Projects"]
    U --> UD["DataPoints"]
    U --> UP["PairedDevices"]
    P --> PS["Subscribers"]
    PS --> PSS["Subscriptions"]

    U -.- UN["6 operations<br/>end-user OAuth"]
    UD -.- UDN["9 operations<br/>end-user OAuth"]
    UP -.- UPN["2 operations<br/>end-user OAuth"]
    PS -.- PSN["4 operations<br/>cloud-platform"]
    PSS -.- PSSN["4 operations<br/>cloud-platform"]
```

## `client.Users`

Scope names are shown without the `https://www.googleapis.com/auth/googlehealth.` prefix.

| Method | HTTP | Path | Returns | Scope | Retry |
|---|---|---|---|---|---|
| `GetProfileAsync` | GET | `v4/{+name}` | `Profile` | `profile.readonly` | `Safe` |
| `GetSettingsAsync` | GET | `v4/{+name}` | `Settings` | `settings.readonly` | `Safe` |
| `GetIdentityAsync` | GET | `v4/{+name}` | `Identity` | any end-user scope, read or write | `Safe` |
| `GetIrnProfileAsync` | GET | `v4/{+name}` | `IrnProfile` | `irn.readonly` | `Safe` |
| `UpdateProfileAsync` | PATCH | `v4/{+name}` | `Profile` | `profile.writeonly` | `Never` |
| `UpdateSettingsAsync` | PATCH | `v4/{+name}` | `Settings` | `settings.writeonly` | `Never` |

The resource names are fixed by Discovery: `users/{user}/profile`, `.../settings`,
`.../identity`, `.../irnProfile`.

`GetIdentityAsync` accepts any of the twenty-five end-user scopes, `.writeonly` ones included, so a
token provider may answer it with a grant that holds only write scopes. Discovery added
`location.readonly` and the nine `.writeonly` scopes at revision `20261030`, and the per-method
reference has listed those ten since it was updated on 2026-11-23. Revision `20261216` added the
`pregnancy` and `sexual_health` scopes, read and write, which the reference does not list yet. The
reference also lists `nutrition.readonly`, which Discovery omits. Whether the service accepts a
write-only token here has not been checked.

## `client.Users.DataPoints`

The `dataTypes` path segment is flattened away in C#, because it declares no methods of its own —
the data type is selected through the parent resource name, for example
`users/me/dataTypes/heart-rate`. The measurement model itself, filters, timestamps and the data
type catalogue are in [data-points.md](data-points.md).

| Method | HTTP | Path | Returns | Retry |
|---|---|---|---|---|
| `GetAsync` | GET | `v4/{+name}` | `DataPoint` | `Safe` |
| `ListAsync` | GET | `v4/{+parent}/dataPoints` | `ListDataPointsResponse` | `Safe` |
| `ReconcileAsync` | GET | `v4/{+parent}/dataPoints:reconcile` | `ReconcileDataPointsResponse` | `Safe` |
| `RollUpAsync` | POST | `v4/{+parent}/dataPoints:rollUp` | `RollUpDataPointsResponse` | `SemanticallySafe` |
| `DailyRollUpAsync` | POST | `v4/{+parent}/dataPoints:dailyRollUp` | `DailyRollUpDataPointsResponse` | `SemanticallySafe` |
| `ExportExerciseTcxAsync` | GET | `v4/{+name}:exportExerciseTcx` | `ExportExerciseTcxResponse` or a stream | `Safe` |
| `CreateAsync` | POST | `v4/{+parent}/dataPoints` | `Operation` | `Never` |
| `PatchAsync` | PATCH | `v4/{+name}` | `Operation` | `Never` |
| `BatchDeleteAsync` | POST | `v4/{+parent}/dataPoints:batchDelete` | `Operation` | `Never` |

Scope groups:

| Group | Scopes | Used by |
|---|---|---|
| read | the twelve `.readonly` scopes for data — `activity_and_fitness` · `ecg` · `health_metrics_and_measurements` · `irn` · `location` · `logged_symptoms` · `mindfulness` · `nutrition` · `pregnancy` · `reproductive_health` · `sexual_health` · `sleep` — and the nine `.writeonly` scopes of the write group; twenty-one in all | `Get`, `List`, `RollUp`, `DailyRollUp`, `Reconcile` |
| write | `activity_and_fitness` · `health_metrics_and_measurements` · `logged_symptoms` · `mindfulness` · `nutrition` · `pregnancy` · `reproductive_health` · `sexual_health` · `sleep`, all `.writeonly` | `Create`, `Patch`, `BatchDelete` |
| TCX | `activity_and_fitness.readonly` **and** `location.readonly` | `ExportExerciseTcx` |

Read operations accept the `.writeonly` scopes as well — Discovery added them at revision
`20260826` — the three Women's Health `.readonly` scopes arrived at revision `20260909`, and
`ecg.readonly` and `irn.readonly`, which `List` already accepted, reached the other four at
revision `20260929`. The per-method reference pages have listed all of them since they were
updated on 2026-10-01. Revision `20261216` added the `pregnancy` and `sexual_health` scopes, the
`.readonly` pair to the read group and the `.writeonly` pair to both groups; the reference pages do
not list them yet. No operation accepts `location.writeonly` any more;
[authentication.md](authentication.md#scopes) says why.

On `List`, `Reconcile`, `RollUp` and `DailyRollUp`, a caller that holds only a `.writeonly` scope
for the data type reads only the data it wrote itself. Discovery says so on their
`dataSourceFamily` (revision `20260923`; `List` gained the parameter at `20260928`): the request
is implicitly restricted to `users/me/dataSourceFamilies/self-sources` — data points whose data
source was registered through this API with the caller's OAuth client ID — and naming any other
family fails with `PERMISSION_DENIED`. A family that matches no data points returns an empty list,
not an error. The per-method reference pages have said so too since they were updated on
2026-10-01.

`List` cannot filter by family on the `sleep`, `food` and `food-measurement-unit` data types: the
request fails with `INVALID_ARGUMENT` when it names a family, and with `PERMISSION_DENIED` when the
restriction is only implied by the caller's scopes, so a caller that holds only the `.writeonly`
scope for one of them cannot list it at all. For `sleep`, Discovery points to `Reconcile` instead.
The per-method reference page has documented the parameter on `List`, these rules included, since
it was updated on 2026-10-01, and the [Filters guide](https://developers.google.com/health/filters)
has named `List` beside `Reconcile`, `RollUp` and `DailyRollUp` since it was updated on 2026-10-02.

A Discovery `scopes` array means **any one** of the listed scopes is accepted, not all of them —
with a single documented exception. `ExportExerciseTcx` needs both of its scopes together, which
its [per-method reference](https://developers.google.com/health/reference/rest/v4/users.dataTypes.dataPoints/exportExerciseTcx)
states and Discovery cannot express. See
[authentication.md](authentication.md#one-operation-needs-two-scopes-at-once).

Things worth knowing, each verified against Discovery rather than a guide:

- `Reconcile` is a **GET**. It is a merge view with no side effects, despite the `:reconcile` verb.
- `Patch` has **no** `updateMask` parameter, unlike every other patch in this API.
- A `GoogleFieldMask` that names no fields is **refused**, both by `Parse("")` and when a request
  carrying one is built. Omitting the mask is a documented request under
  [AIP-134](https://google.aip.dev/134) — "replace fields which are present" — while the wire
  meaning of an empty mask is undefined: `field_mask.proto` says implementations differ and tells
  service authors to special-case it. Converting one into the other silently is what this used to
  do.
- `ExportExerciseTcx` is dual-natured: it returns JSON, or the TCX document itself when the
  request asks for media. Both overloads are generated.
- `RollUp` carries its page size and token **inside the request body** rather than the query. It
  still gets an `EnumerateAsync` helper: where the cursor travels is a detail of the request, and
  its response returns a next page token like any other list.
- `DailyRollUp` pages the same way, inside the request body, and gets an `EnumerateAsync` helper
  too. Its response has declared a next page token since revision `20261002`; before then it
  declared none and there was no helper. The per-method reference has shown it since it was
  updated on 2026-12-03.

## `client.Users.PairedDevices`

| Method | HTTP | Path | Returns | Scope | Retry |
|---|---|---|---|---|---|
| `GetAsync` | GET | `v4/{+name}` | `PairedDevice` | `settings.readonly` | `Safe` |
| `ListAsync` | GET | `v4/{+parent}/pairedDevices` | `ListPairedDevicesResponse` | `settings.readonly` | `Safe` |

## `client.Projects.Subscribers`

These use project or IAM credentials — `https://www.googleapis.com/auth/cloud-platform` — not an
end-user OAuth grant. A provider that returns a user token here gets a 403.

| Method | HTTP | Path | Returns | Retry |
|---|---|---|---|---|
| `ListAsync` | GET | `v4/{+parent}/subscribers` | `ListSubscribersResponse` | `Safe` |
| `CreateAsync` | POST | `v4/{+parent}/subscribers` | `Operation` | `Never` |
| `PatchAsync` | PATCH | `v4/{+name}` | `Operation` | `Never` |
| `DeleteAsync` | DELETE | `v4/{+name}` | `Operation` | `Idempotent` |

Subscriber writes return an `Operation`, even though the Webhooks guide shows a `Subscriber`
coming back directly. Discovery and the per-method reference agree on `Operation`, and Discovery
is the contract the service enforces — one of the recorded
[documentation conflicts](architecture.md#known-documentation-conflicts).

**`ProjectName` takes the project number, not the project id.** The pattern accepts either, because
the pattern is `projects/{project}` and both are projects; the service accepts only the number and
answers `403 PERMISSION_DENIED` to the id. Google's webhook guide says as much — "the project
number" — but nothing in the contract does, so nothing here can check it for you.

`CreateAsync` verifies the endpoint before it returns. The endpoint must be HTTPS and reachable
from the internet, and it has to answer two challenges correctly — see
[webhooks.md](webhooks.md#endpoint-verification). `PatchAsync` verifies again whenever it changes
the endpoint. Both fail outright if verification does, so neither is a call you can make against a
development machine.

## `client.Projects.Subscribers.Subscriptions`

Also `cloud-platform`.

| Method | HTTP | Path | Returns | Retry |
|---|---|---|---|---|
| `ListAsync` | GET | `v4/{+parent}/subscriptions` | `ListSubscriptionsResponse` | `Safe` |
| `CreateAsync` | POST | `v4/{+parent}/subscriptions` | `Subscription` | `Never` |
| `PatchAsync` | PATCH | `v4/{+name}` | `Subscription` | `Never` |
| `DeleteAsync` | DELETE | `v4/{+name}` | *(no content)* | `Idempotent` |

Subscription writes do **not** return an `Operation`, unlike subscriber writes. The asymmetry is
Google's, and it is reproduced rather than smoothed over.

**`Subscription.User` is `users/{healthUserId}`, not the bare id.** `getIdentity` answers with the
bare id and the field is called `user`, so passing the id is the obvious move and it is answered
`400 INVALID_USER_RESOURCE_NAME`. The generated property says the right thing; it is worth reading
before assuming. Note also that `getIdentity` is a user operation, so the credential that may
create the subscription is not the one that may look the id up — see
[authentication.md](authentication.md#two-credential-contexts-not-one).

`CreateAsync` additionally needs the subscriber to have been created with
`SubscriptionCreatePolicy.Manual` for those data types; that is Google's documented precondition
for creating a subscription by hand rather than letting the subscriber create them itself.

## Pagination

Every operation whose response carries `nextPageToken` gets an `EnumerateAsync` overload that
follows the cursor:

```csharp
await foreach (var point in client.Users.DataPoints.EnumerateAsync(
    new ListDataPointsRequest { Parent = UserName.Me.DataType("heart-rate") },
    cancellationToken))
{
    // one page is held in memory at a time
}
```

A page token already on the request is where the enumeration starts. Keep the `NextPageToken` of the
last page you finished, and a later run can resume from it instead of from the first page.

`ListAsync` remains available for callers that want to drive the cursor themselves; enumeration
is purely additive and costs effectively nothing over it. See
[runtime.md](runtime.md#performance-baseline).

### Following the cursor can return fewer records than exist

**The service drops records that share a timestamp with the last record of a page.** When a page
boundary falls inside a group of records stamped at the same instant, the rest of that group is
skipped and never sent. Enumeration ends normally — `nextPageToken` simply stops arriving — and no
duplicate is ever returned, so nothing about the result says it is short.

**What decides your exposure is how tied the data is, not how small the page is.** A type recorded
through the day seldom has two records on the same instant, so few boundaries can land on a tie —
less exposed, not immune. A type whose entries are all stamped at the same time each day, which is
how some sources record a daily total, ties constantly, and then almost any boundary lands on one.
A larger page is not a guarantee either: it moves where the boundaries fall rather than removing
them.

This SDK cannot repair it. `EnumerateAsync` returns exactly what the same cursor returns when it is
walked by hand — the same records, in the same order. A record the service does not send cannot be
recovered by de-duplicating or retrying, and raising `PageSize` behind the caller's back would
ignore what they asked for without fixing anything.

If completeness matters — reconciling a person's record, or anything a number is computed from —
narrow the range until `ListAsync` answers with an empty `NextPageToken`, and take that page. A
result that needed no second page cannot have lost anything at a boundary, because it had none.

## Not exposed

Two Discovery operations are deliberately excluded, recorded with a reason in
`spec/v4/public-surface.json`:

| Operation | Why |
|---|---|
| `health.shl.m.getShlManifest` | SMART Health Links. Absent from the public REST reference, declares no OAuth scope, and FHIR-adjacent surface is an explicit non-goal |
| `health.shl.r.get` | Same |

An operation appearing in Discovery is not sufficient reason to make it public. If Google adds one
that the allowlist does not classify, generation warns and a test fails, so the decision happens
in review rather than by default.
