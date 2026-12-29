# C# examples for Google Health

[HealthData](../README.md) · [All guides](README.md)

Choose a credential for the [operation you call](operations.md). The profile
example requires `HealthDataScopes.ProfileReadonly`. The steps example uses
`HealthDataScopes.ActivityAndFitnessReadonly`. For the snippets below, supply
`accessToken` and a `CancellationToken` named `cancellationToken`.

| Package | Purpose |
| --- | --- |
| `Kkdev92.HealthData` | REST client, generated contract, serialization, errors, pagination |
| `Kkdev92.HealthData.Authentication` | OAuth helpers and the per-request token provider |
| `Kkdev92.HealthData.DependencyInjection` | `IServiceCollection` and `IHttpClientFactory` wiring |
| `Kkdev92.HealthData.Webhooks` | Webhook signature verification and receiver helpers |

Take only what you need. The core package has no dependency on the other three.

## Quick Start

```csharp
using Kkdev92.HealthData;
using Kkdev92.HealthData.Authentication;
using Kkdev92.HealthData.Names;
using Kkdev92.HealthData.Requests;

// This handler uses a single user's token. Do not share it across users.
var authorization = new HealthDataAuthorizationHandler(new StaticAccessTokenProvider(accessToken))
{
    InnerHandler = new HttpClientHandler(),
};

using var httpClient = new HttpClient(authorization)
{
    BaseAddress = HealthDataApiMetadata.DefaultBaseAddress,
};

var client = new HealthDataClient(httpClient);

var profile = await client.Users.GetProfileAsync(
    new GetProfileRequest { Name = UserName.Me.Profile },
    cancellationToken);
```

## Dependency injection

Install `Kkdev92.HealthData.DependencyInjection`. In this service-registration
example, your application supplies the current user and the two token stores.
Each store returns a `HealthDataAccessToken` for the requested context.

```csharp
using Kkdev92.HealthData.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

services.AddHealthData();

// Scoped, so the delegate reads whatever per-request context the application already has.
// request carries the operation id, its scopes, and whether it needs project credentials.
services.AddHealthDataAccessToken(async (provider, request, cancellationToken) =>
    request.RequiresProjectCredentials
        ? await projectCredentials.GetAsync(cancellationToken)
        : await userTokens.GetAsync(provider.GetRequiredService<ICurrentUser>().Id, cancellationToken));
```

No token provider is registered by default. Resolving `HealthDataClient` without one throws while
the client is being composed, which points at the mistake instead of surfacing later as a 401.

## Usage

### Read a page, or stream across pages

```csharp
var page = await client.Users.DataPoints.ListAsync(
    new ListDataPointsRequest
    {
        Parent = UserName.Me.DataType("heart-rate"),
        // The resource name is kebab-case; the filter prefix is the type's snake_case filter
        // name, and heart rate is sample-timed rather than interval-timed.
        Filter = "heart_rate.sample_time.physical_time >= \"2026-08-01T00:00:00Z\"",
        PageSize = 1000,
    },
    cancellationToken);
```

Enumeration fetches pages as needed. Stopping early avoids subsequent requests.

```csharp
await foreach (var point in client.Users.DataPoints.EnumerateAsync(
    new ListDataPointsRequest { Parent = UserName.Me.DataType("heart-rate") },
    cancellationToken))
{
    if (point.HeartRate is { BeatsPerMinute: { } bpm })
    {
        Console.WriteLine(bpm);
    }
}
```

### Work with the `DataPoint` union

Import `Kkdev92.HealthData.Models` and call `GetKind()` on a data point inside
the loop. The helper distinguishes known measurements, unknown members and
records with no measurement.

```csharp
var value = point.GetKind() switch
{
    DataPointKind.HeartRate => $"{point.HeartRate!.BeatsPerMinute} bpm",
    DataPointKind.Steps     => $"{point.Steps!.Count} steps",
    DataPointKind.Unknown   => "(a member added after this contract was generated)",
    DataPointKind.None      => "(no measurement)",
    _                       => "(other)",
};
```

### Download a TCX export as a stream

Supply the exercise's `DataPointName` as `exerciseResourceName`. The export
contains personal data. Choose a private location and a new filename.

```csharp
await using var file = new FileStream("exercise.tcx", FileMode.CreateNew, FileAccess.Write);

await client.Users.DataPoints.ExportExerciseTcxAsync(
    new ExportExerciseTcxRequest { Name = exerciseResourceName },
    file,
    cancellationToken);
```

### Handle errors

```csharp
try
{
    _ = await client.Users.GetProfileAsync(
        new GetProfileRequest { Name = UserName.Me.Profile }, cancellationToken);
}
catch (HealthDataApiException ex) when (ex.Reason == HealthDataErrorReasons.MissingOauthScope)
{
    Console.Error.WriteLine("Check the profile read scope on the user token.");
}
catch (HealthDataApiException ex) when (ex.IsRateLimited)
{
    Console.Error.WriteLine($"Rate limited. Retry later. Suggested delay: {ex.RetryAfter}");
}
```

### Receive a webhook

See the [webhook guide](webhooks.md) to configure `HealthDataWebhookReceiver`.
This ASP.NET Core handler excerpt assumes a queue, the original request body
and headers, and a cancellation token named `ct`.

```csharp
using Kkdev92.HealthData.Webhooks;

// The raw bytes, before any model binding. Re-serializing changes whitespace and key order,
// and the signature will never match.
var result = await receiver.HandleAsync(rawBody, signatureHeader, authorizationHeader, ct);

if (result.Kind is WebhookRequestKind.Notification)
{
    // One request carries up to 99 notifications, and the status acknowledges all of them.
    await queue.EnqueueAsync(result.Notifications, ct);
}

return Results.StatusCode((int)result.StatusCode);
```
