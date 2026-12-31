# Kkdev92.HealthData

<a name="features"></a><a name="why-kkdev92healthdata"></a>

**Read step counts, heart rate and other Google Health data from C#.**

This unofficial .NET 10 SDK provides a typed REST client for the Google Health API.
The optional Webhooks package can receive notifications without creating a
`HealthDataClient` or supplying a user OAuth token.

[![NuGet](https://img.shields.io/nuget/v/Kkdev92.HealthData)](https://www.nuget.org/packages/Kkdev92.HealthData)
[![CI](https://github.com/kkdev92/health-data-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/kkdev92/health-data-dotnet/actions)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/14038/badge)](https://www.bestpractices.dev/projects/14038)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

> **Status:** `0.15.1-alpha`. The public API may change before 1.0.
> Google may require access approval in addition to OAuth consent.

<a name="platform-requirements"></a>

## Quick Start

### Read step records

Use a checkout of this repository, the [.NET SDK specified in global.json](global.json)
and a test account with linked data. Follow the [OAuth guide](docs/authentication.md)
to obtain a user token with `HealthDataScopes.ActivityAndFitnessReadonly`
(`https://www.googleapis.com/auth/googlehealth.activity_and_fitness.readonly`).
Supply it to the sample through the `GOOGLEHEALTH_ACCESS_TOKEN` environment variable.
Keep credentials and personal measurements out of source control and issue reports.

From the repository root, run the [read-only sample](samples/ReadSteps.Console/Program.cs).

```bash
dotnet run --project samples/ReadSteps.Console
```

It prints the start time and step count for up to 20 records starting in the
last 24 hours. These are individual intervals. A daily total requires aggregation.
An empty result can simply mean there are no records in that time range.

<a name="installation"></a>

### Add the SDK to your app

From your own .NET 10 console project directory, install the two packages.

```bash
dotnet add package Kkdev92.HealthData --prerelease
dotnet add package Kkdev92.HealthData.Authentication --prerelease
```

The following `Program.cs` uses the same environment variable and time window.
It prints the first available step count, or a message if no counts are available.

```csharp
using Kkdev92.HealthData;
using Kkdev92.HealthData.Authentication;
using Kkdev92.HealthData.Names;
using Kkdev92.HealthData.Requests;

var accessToken = Environment.GetEnvironmentVariable("GOOGLEHEALTH_ACCESS_TOKEN");
if (string.IsNullOrWhiteSpace(accessToken))
{
    Console.Error.WriteLine("Set GOOGLEHEALTH_ACCESS_TOKEN before running this example.");
    return;
}

var authorization = new HealthDataAuthorizationHandler(new StaticAccessTokenProvider(accessToken))
{
    InnerHandler = new HttpClientHandler(),
};
using var httpClient = new HttpClient(authorization)
{
    BaseAddress = HealthDataApiMetadata.DefaultBaseAddress,
};
var client = new HealthDataClient(httpClient);
var since = new GoogleTimestamp(DateTimeOffset.UtcNow.AddDays(-1));
var request = new ListDataPointsRequest
{
    Parent = UserName.Me.DataType("steps"),
    Filter = $"steps.interval.start_time >= \"{since}\"",
    PageSize = 20,
};

await foreach (var point in client.Users.DataPoints.EnumerateAsync(request, CancellationToken.None))
{
    if (point.Steps is { Count: { } count })
    {
        Console.WriteLine($"{count} steps");
        return;
    }
}
Console.WriteLine("No step counts in this time range.");
```

The repository sample also handles cancellation and explains
missing scopes. For a multi-user service, resolve credentials per request
with [dependency injection](docs/recipes.md#dependency-injection).

<a name="table-of-contents"></a><a name="documentation"></a><a name="usage"></a>
<a name="read-a-page-or-stream-across-pages"></a><a name="work-with-the-datapoint-union"></a>
<a name="download-a-tcx-export-as-a-stream"></a><a name="handle-errors"></a><a name="receive-a-webhook"></a>

## Choose a task

| Task | Start here |
| --- | --- |
| Read measurements or build a filter | [Data points](docs/data-points.md) · [Paging](docs/recipes.md#read-a-page-or-stream-across-pages) · [Union types](docs/recipes.md#work-with-the-datapoint-union) |
| List operations and required scopes | [Operations](docs/operations.md) |
| Read a profile or export TCX | [Profile](docs/recipes.md#quick-start) · [TCX stream](docs/recipes.md#download-a-tcx-export-as-a-stream) |
| Receive notifications | [Webhooks](docs/webhooks.md) |
| Handle errors and retries | [Runtime](docs/runtime.md) |
| Evaluate the SDK for production | [Compatibility](docs/compatibility.md) · [Verification notes](docs/verification.md) |

<a name="what-is-guaranteed"></a><a name="how-it-works"></a>

## Known Limitations

- Subscriber operations need [separate project credentials](docs/authentication.md#two-credential-contexts-not-one).
  Keep them separate from the user token.
- Build data point parents with `UserName.Me`. Some operations have rejected
  numeric user IDs returned by the service.
- When records share a timestamp at a page boundary, [following the cursor can miss records](docs/operations.md#following-the-cursor-can-return-fewer-records-than-exist).
- The project has observed `subscriptions.patch` returning HTTP 400.
  See [service observations](docs/verification.md#known-limitations) for details.

<a name="security-and-privacy"></a>

[All documentation](docs/README.md) · [Privacy and diagnostics](docs/verification.md#security-and-privacy)

<a name="contributing"></a><a name="support--maintenance-policy"></a>

## Help and contributions

Read the [project guide](PROJECT_GUIDE.md) before opening an issue or working on a change.
It covers [bug reports](PROJECT_GUIDE.md#reporting-a-problem), [development](PROJECT_GUIDE.md#development-instructions) and [verification](PROJECT_GUIDE.md#verifying-a-change).
Report vulnerabilities [privately](SECURITY.md).

[Changes](CHANGELOG.md) · [Contributing](https://github.com/kkdev92/.github/blob/main/CONTRIBUTING.md) · [Best-effort support](https://github.com/kkdev92/.github/blob/main/SUPPORT.md)

<a name="acknowledgments"></a>

## License

Original code is [MIT licensed](LICENSE). API descriptions and derived material from
Google's Discovery document are covered by [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
Keep [NOTICE](NOTICE) with redistributions. See [source attribution](docs/references.md#licensing-of-the-material-used).

This independent project is unaffiliated with Google. Google and Google Health
are trademarks of Google LLC. Google's own client is [Google.Apis.GoogleHealthAPI.v4](https://www.nuget.org/packages/Google.Apis.GoogleHealthAPI.v4).
