using System.Diagnostics;
using System.Net;
using Kkdev92.HealthData.Diagnostics;
using Kkdev92.HealthData.Http;
using Kkdev92.HealthData.Models;
using Kkdev92.HealthData.Names;
using Kkdev92.HealthData.Requests;

using Kkdev92.HealthData.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace Kkdev92.HealthData.ContractTests;

/// <summary>
/// Exercises pagination, diagnostics, cancellation and error surfacing through the real client.
/// </summary>
public sealed class RuntimeBehaviourTests
{
    private static HealthDataClient CreateClient(HttpMessageHandler handler)
        => new(new HttpClient(handler) { BaseAddress = HealthDataApiMetadata.DefaultBaseAddress });

    /// <summary>
    /// Captures the activities produced by the calls made inside this scope, and only those.
    /// </summary>
    /// <remarks>
    /// <see cref="ActivityListener"/> is process-wide, so a listener registered by one test also
    /// sees activities from test classes running in parallel. Correlating on the parent span
    /// isolates the capture without having to serialize the whole assembly:
    /// <see cref="Activity.Current"/> flows with the async context, so an SDK activity started by
    /// another test has a different parent.
    /// </remarks>
    private sealed class ActivityScope : IDisposable
    {
        // A literal, not ScopeSource.Name. Constructing an ActivitySource notifies every
        // registered listener, so a ShouldListenTo that reads ScopeSource would dereference the
        // field while its own static initializer is still running.
        private const string ScopeSourceName = "Kkdev92.HealthData.ContractTests.Scope";

        private static readonly ActivitySource ScopeSource = new(ScopeSourceName);

        private readonly ActivityListener _scopeListener;
        private readonly ActivityListener _sdkListener;
        private readonly Activity? _scope;

        public ActivityScope()
        {
            _scopeListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == ScopeSourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            };

            ActivitySource.AddActivityListener(_scopeListener);
            _scope = ScopeSource.StartActivity("test-scope");

            _sdkListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == HealthDataDiagnostics.SourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    if (activity.Parent?.Id == _scope?.Id)
                    {
                        lock (Captured)
                        {
                            Captured.Add(activity);
                        }
                    }
                },
            };

            ActivitySource.AddActivityListener(_sdkListener);
        }

        public List<Activity> Captured { get; } = [];

        public void Dispose()
        {
            _scope?.Dispose();
            _sdkListener.Dispose();
            _scopeListener.Dispose();
        }
    }

    /// <summary>Serves a canned sequence of responses, one per request.</summary>
    private sealed class SequenceHandler(params string[] bodies) : HttpMessageHandler
    {
        private int _index;

        public List<string> RequestedUrls { get; } = [];

        /// <summary>What was sent, for the operations whose cursor travels in the body.</summary>
        public List<string> RequestedBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrls.Add(request.RequestUri!.PathAndQuery);

            if (request.Content is { } content)
            {
                RequestedBodies.Add(await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            }

            var body = bodies[Math.Min(_index++, bodies.Length - 1)];

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Of(body),
            };
        }
    }

    [Fact]
    public async Task EnumerateFollowsPageTokensAndStops()
    {
        using var handler = new SequenceHandler(
            """{"dataPoints":[{"name":"a"},{"name":"b"}],"nextPageToken":"T2"}""",
            """{"dataPoints":[{"name":"c"}],"nextPageToken":"T3"}""",
            """{"dataPoints":[{"name":"d"}]}""");

        var client = CreateClient(handler);

        var names = new List<string>();

        await foreach (var point in client.Users.DataPoints.EnumerateAsync(
            new ListDataPointsRequest
            {
                Parent = UserName.Me.DataType("steps"),
                DataSourceFamily = "users/me/dataSourceFamilies/google-wearables",
                PageSize = 2,
            },
            TestContext.Current.CancellationToken))
        {
            names.Add(point.Name!);
        }

        Assert.Equal(["a", "b", "c", "d"], names);
        Assert.Equal(3, handler.RequestedUrls.Count);

        // The first request carries no token; later requests carry the one the service returned,
        // and every request keeps the caller's page size and data source family.
        Assert.DoesNotContain("pageToken", handler.RequestedUrls[0], StringComparison.Ordinal);
        Assert.Contains("pageToken=T2", handler.RequestedUrls[1], StringComparison.Ordinal);
        Assert.Contains("pageToken=T3", handler.RequestedUrls[2], StringComparison.Ordinal);
        Assert.All(handler.RequestedUrls, url => Assert.Contains("pageSize=2", url, StringComparison.Ordinal));
        Assert.All(
            handler.RequestedUrls,
            url => Assert.Contains(
                "dataSourceFamily=users%2Fme%2FdataSourceFamilies%2Fgoogle-wearables",
                url,
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnumerateFollowsACursorThatTravelsInTheBody()
    {
        // rollUp is the one operation that pages this way. It had no streaming overload for that
        // reason alone — the generator only handled query cursors — so a caller who wanted every
        // rolled-up point wrote the loop, rebuilt the body each time, and had to know that the
        // token went inside it. Nothing about the response made that discoverable.
        using var handler = new SequenceHandler(
            """{"rollupDataPoints":[{"steps":{"countSum":"11"}}],"nextPageToken":"T2"}""",
            """{"rollupDataPoints":[{"steps":{"countSum":"22"}}]}""");

        var client = CreateClient(handler);

        var counts = new List<long?>();

        await foreach (var point in client.Users.DataPoints.EnumerateAsync(
            new RollUpRequest
            {
                Parent = UserName.Me.DataType("steps"),
                Body = new RollUpDataPointsRequest { PageSize = 1 },
            },
            TestContext.Current.CancellationToken))
        {
            counts.Add(point.Steps?.CountSum);
        }

        Assert.Equal([11L, 22L], counts);
        Assert.Equal(2, handler.RequestedBodies.Count);

        // The cursor is in the body, and everything else the caller set survives the copy.
        Assert.DoesNotContain("pageToken", handler.RequestedBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"pageToken\":\"T2\"", handler.RequestedBodies[1], StringComparison.Ordinal);
        Assert.All(handler.RequestedBodies, body => Assert.Contains("\"pageSize\":1", body, StringComparison.Ordinal));

        // And it is not smuggled into the query as well, which would be a second cursor the
        // service never asked for.
        Assert.All(handler.RequestedUrls, url => Assert.DoesNotContain("pageToken", url, StringComparison.Ordinal));
    }

    /// <summary>
    /// An enumeration starts at the page its request names, wherever the cursor travels.
    /// </summary>
    /// <remarks>
    /// A token kept from an earlier run is how a caller resumes one. It was replaced with nothing
    /// before the first request, so the enumeration began at the first page again, and nothing in
    /// what came back said so.
    /// </remarks>
    [Fact]
    public async Task EnumerateStartsAtThePageTheRequestNames()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        using var listed = new SequenceHandler(
            """{"dataPoints":[{"name":"b"}],"nextPageToken":"T3"}""",
            """{"dataPoints":[{"name":"c"}]}""");

        var names = await CreateClient(listed).Users.DataPoints
            .EnumerateAsync(
                new ListDataPointsRequest { Parent = UserName.Me.DataType("steps"), PageToken = "T2" },
                cancellationToken)
            .Select(point => point.Name)
            .ToListAsync(cancellationToken);

        Assert.Equal(["b", "c"], names);
        Assert.Contains("pageToken=T2", listed.RequestedUrls[0], StringComparison.Ordinal);
        Assert.Contains("pageToken=T3", listed.RequestedUrls[1], StringComparison.Ordinal);

        using var rolledUp = new SequenceHandler(
            """{"rollupDataPoints":[{"steps":{"countSum":"22"}}],"nextPageToken":"T3"}""",
            """{"rollupDataPoints":[{"steps":{"countSum":"33"}}]}""");

        var counts = await CreateClient(rolledUp).Users.DataPoints
            .EnumerateAsync(
                new RollUpRequest
                {
                    Parent = UserName.Me.DataType("steps"),
                    Body = new RollUpDataPointsRequest { PageSize = 1, PageToken = "T2" },
                },
                cancellationToken)
            .Select(point => point.Steps?.CountSum)
            .ToListAsync(cancellationToken);

        Assert.Equal([22L, 33L], counts);
        Assert.Contains("\"pageToken\":\"T2\"", rolledUp.RequestedBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"pageToken\":\"T3\"", rolledUp.RequestedBodies[1], StringComparison.Ordinal);
        Assert.All(rolledUp.RequestedBodies, body => Assert.Contains("\"pageSize\":1", body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnumerateIsLazyAndStopsWhenTheCallerStops()
    {
        using var handler = new SequenceHandler(
            """{"dataPoints":[{"name":"a"}],"nextPageToken":"T2"}""",
            """{"dataPoints":[{"name":"b"}],"nextPageToken":"T3"}""");

        var client = CreateClient(handler);

        await foreach (var point in client.Users.DataPoints.EnumerateAsync(
            new ListDataPointsRequest { Parent = UserName.Me.DataType("steps") },
            TestContext.Current.CancellationToken))
        {
            Assert.Equal("a", point.Name);
            break;
        }

        // Breaking out must not have prefetched. A user's history is unbounded, so eager paging
        // would spend their quota for results nobody asked for.
        Assert.Single(handler.RequestedUrls);
    }

    [Fact]
    public async Task EnumerateStopsIfTheServiceEchoesTheSameToken()
    {
        // A service that returns the token it was given would otherwise loop forever.
        using var handler = new SequenceHandler(
            """{"dataPoints":[{"name":"a"}],"nextPageToken":"SAME"}""",
            """{"dataPoints":[{"name":"b"}],"nextPageToken":"SAME"}""");

        var client = CreateClient(handler);
        var count = 0;

        await foreach (var _ in client.Users.DataPoints.EnumerateAsync(
            new ListDataPointsRequest { Parent = UserName.Me.DataType("steps") },
            TestContext.Current.CancellationToken))
        {
            count++;
        }

        Assert.Equal(2, count);
        Assert.Equal(2, handler.RequestedUrls.Count);
    }

    [Fact]
    public async Task EnumerateFollowsTheDailyRollUpCursorInTheBody()
    {
        // dailyRollUp pages the way rollUp does: the cursor goes out in the body and comes back in
        // the response. The service requires every other field to match the first request, so the
        // window and page size the caller set have to reach every page unchanged.
        using var handler = new SequenceHandler(
            """{"rollupDataPoints":[{"steps":{"countSum":"11"}}],"nextPageToken":"T2"}""",
            """{"rollupDataPoints":[{"steps":{"countSum":"22"}}]}""");

        var client = CreateClient(handler);

        var counts = new List<long?>();

        await foreach (var day in client.Users.DataPoints.EnumerateAsync(
            new DailyRollUpRequest
            {
                Parent = UserName.Me.DataType("steps"),
                Body = new DailyRollUpDataPointsRequest { WindowSizeDays = 7, PageSize = 2 },
            },
            TestContext.Current.CancellationToken))
        {
            counts.Add(day.Steps?.CountSum);
        }

        Assert.Equal([11L, 22L], counts);
        Assert.Equal(2, handler.RequestedBodies.Count);

        Assert.DoesNotContain("pageToken", handler.RequestedBodies[0], StringComparison.Ordinal);
        Assert.Contains("\"pageToken\":\"T2\"", handler.RequestedBodies[1], StringComparison.Ordinal);
        Assert.All(handler.RequestedBodies, body => Assert.Contains("\"windowSizeDays\":7", body, StringComparison.Ordinal));
        Assert.All(handler.RequestedBodies, body => Assert.Contains("\"pageSize\":2", body, StringComparison.Ordinal));
        Assert.All(handler.RequestedUrls, url => Assert.DoesNotContain("pageToken", url, StringComparison.Ordinal));
    }

    [Fact]
    public void EveryOperationWhoseResponseReturnsACursorHasAnEnumerateOverload()
    {
        Assert.Equal(PaginationKind.Body,
            HealthDataGeneratedOperations.UsersDataTypesDataPointsDailyRollUp.Pagination);

        // Seven: the five that page by query parameter, and rollUp and dailyRollUp, which page
        // inside their bodies. Where the cursor travels is not a reason to withhold enumeration —
        // whether the response returns one is.
        var enumerateCount = new[]
            {
                typeof(DataPointsResource), typeof(PairedDevicesResource),
                typeof(SubscribersResource), typeof(SubscriptionsResource),
            }
                .Sum(t => t.GetMethods().Count(m => m.Name == "EnumerateAsync"));

        Assert.Equal(7, enumerateCount);

        // The two that page in the body, named rather than counted: a count stays green if one
        // overload goes missing while an extra one appears somewhere else.
        var dataPoints = typeof(DataPointsResource)
            .GetMethods()
            .Where(m => m.Name == "EnumerateAsync")
            .Select(m => m.GetParameters()[0].ParameterType.Name)
            .ToArray();

        Assert.Contains("DailyRollUpRequest", dataPoints);
        Assert.Contains("RollUpRequest", dataPoints);
    }

    [Fact]
    public async Task SuppressesServerSidePrettyPrintingByDefault()
    {
        // Measured 2026-08-10 against the Google Health Discovery endpoint: prettyPrint=false
        // cut the payload from 282,943 to 207,058 bytes, a 26.8% reduction. The difference is
        // whitespace only.
        using var handler = new SequenceHandler("{}");
        var client = CreateClient(handler);

        await client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken);

        Assert.Equal("/v4/users/me/profile?prettyPrint=false", handler.RequestedUrls[0]);
    }

    [Fact]
    public async Task AppendsPrettyPrintAfterAnExistingQueryString()
    {
        using var handler = new SequenceHandler("{}");
        var client = CreateClient(handler);

        await client.Users.PairedDevices.ListAsync(
            new ListPairedDevicesRequest { Parent = UserName.Me, PageSize = 25 },
            TestContext.Current.CancellationToken);

        Assert.Equal("/v4/users/me/pairedDevices?pageSize=25&prettyPrint=false", handler.RequestedUrls[0]);
    }

    [Fact]
    public async Task SendsNothingWhenPrettyPrintingIsRequested()
    {
        using var handler = new SequenceHandler("{}");

        using var httpClient = new HttpClient(handler) { BaseAddress = HealthDataApiMetadata.DefaultBaseAddress };
        var client = new HealthDataClient(httpClient, new HealthDataClientOptions { PrettyPrintResponses = true });

        await client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken);

        // The service default is to indent, so opting in means sending no parameter at all.
        Assert.Equal("/v4/users/me/profile", handler.RequestedUrls[0]);
    }

    [Fact]
    public async Task ActivityCarriesOperationMetadataAndNeverTheUrl()
    {
        using var scope = new ActivityScope();
        using var handler = new SequenceHandler("""{"name":"users/1234/profile"}""");
        var client = CreateClient(handler);

        await client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.From("1234").Profile },
            TestContext.Current.CancellationToken);

        var activity = Assert.Single(scope.Captured);

        Assert.Equal("health.users.getProfile", activity.GetTagItem(HealthDataActivityTags.OperationId));
        Assert.Equal("v4", activity.GetTagItem(HealthDataActivityTags.ApiVersion));
        Assert.Equal("GET", activity.GetTagItem(HealthDataActivityTags.HttpRequestMethod));
        Assert.Equal("health.googleapis.com", activity.GetTagItem(HealthDataActivityTags.ServerAddress));
        Assert.Equal(200, activity.GetTagItem(HealthDataActivityTags.HttpResponseStatusCode));
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);

        // A resource name embeds the user id and the data type. It must never become a tag.
        foreach (var (key, value) in activity.Tags)
        {
            Assert.DoesNotContain("1234", value ?? string.Empty, StringComparison.Ordinal);
            Assert.NotEqual("url.full", key);
            Assert.NotEqual("url.path", key);
        }
    }

    [Fact]
    public async Task ActivityRecordsFailuresWithoutTheServiceMessage()
    {
        using var scope = new ActivityScope();
        using var handler = FakeHttpMessageHandler.Responding(
            HttpStatusCode.TooManyRequests,
            """{"error":{"code":429,"status":"RESOURCE_EXHAUSTED","message":"user 1234 exceeded quota"}}""");

        var client = CreateClient(handler);

        await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        var activity = Assert.Single(scope.Captured);

        Assert.Equal(429, activity.GetTagItem(HealthDataActivityTags.HttpResponseStatusCode));
        Assert.Equal("429", activity.GetTagItem(HealthDataActivityTags.ErrorType));
        Assert.Equal(ActivityStatusCode.Error, activity.Status);

        foreach (var (_, value) in activity.Tags)
        {
            Assert.DoesNotContain("1234", value ?? string.Empty, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The activity is still running while the body is being read, and ends when that does.
    /// </summary>
    /// <remarks>
    /// It ended with the headers, so the part of a call that grows with the size of the answer was
    /// the part no trace showed.
    /// </remarks>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheActivityCoversReadingTheBody(bool download)
    {
        using var scope = new ActivityScope();
        using var body = new GatedStream("{}"u8.ToArray());
        using var handler = FakeHttpMessageHandler.Responding(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(body),
        });

        var call = Call(CreateClient(handler), download, TestContext.Current.CancellationToken);

        await body.Reading.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Empty(scope.Captured);

        body.Release();
        await call;

        Assert.Equal(ActivityStatusCode.Ok, Assert.Single(scope.Captured).Status);
    }

    /// <summary>
    /// A response whose headers said 200 and whose body then failed is recorded as a failure.
    /// </summary>
    [Fact]
    public async Task TheActivityRecordsABodyThatFails()
    {
        await AssertRecorded<System.Text.Json.JsonException>(new MemoryStream("<html>"u8.ToArray()), download: false);
        await AssertRecorded<HttpIOException>(new DroppedStream(), download: false);
        await AssertRecorded<HttpIOException>(new DroppedStream(), download: true);

        // Literal null, which the transport refuses itself.
        await AssertRecorded<HealthDataApiException>(new MemoryStream("null"u8.ToArray()), download: false);

        static async Task AssertRecorded<TException>(Stream body, bool download)
            where TException : Exception
        {
            using var scope = new ActivityScope();
            using var handler = FakeHttpMessageHandler.Responding(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(body),
            });

            await Assert.ThrowsAsync<TException>(() =>
                Call(CreateClient(handler), download, TestContext.Current.CancellationToken));

            var activity = Assert.Single(scope.Captured);

            Assert.Equal(ActivityStatusCode.Error, activity.Status);
            Assert.Equal(typeof(TException).FullName, activity.GetTagItem(HealthDataActivityTags.ErrorType));

            // The status did arrive, and saying so is what tells this from a connection that failed.
            Assert.Equal(200, activity.GetTagItem(HealthDataActivityTags.HttpResponseStatusCode));
        }
    }

    /// <summary>
    /// A redirect nobody followed is an exception to the caller, so it is not a success in a trace.
    /// </summary>
    [Fact]
    public async Task TheActivityRecordsARedirectThatWasNotFollowed()
    {
        using var scope = new ActivityScope();
        using var handler = FakeHttpMessageHandler.Responding(HttpStatusCode.Found, string.Empty);

        await Assert.ThrowsAsync<HealthDataApiException>(() =>
            Call(CreateClient(handler), download: false, TestContext.Current.CancellationToken));

        var activity = Assert.Single(scope.Captured);

        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal("302", activity.GetTagItem(HealthDataActivityTags.ErrorType));
    }

    /// <summary>
    /// The caller giving up and the client giving up are the same exception type and not the same
    /// outcome.
    /// </summary>
    [Fact]
    public async Task TheActivityTellsATimeoutFromACancellation()
    {
        using (var scope = new ActivityScope())
        using (var cts = new CancellationTokenSource())
        using (var handler = FakeHttpMessageHandler.Responding(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new BlockingStream(cts)),
        }))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Call(CreateClient(handler), download: false, cts.Token));

            // Not a failure, and not the success the headers had announced.
            var activity = Assert.Single(scope.Captured);
            Assert.Equal(ActivityStatusCode.Unset, activity.Status);
            Assert.Null(activity.GetTagItem(HealthDataActivityTags.ErrorType));
        }

        using (var scope = new ActivityScope())
        using (var handler = new FakeHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }))
        using (var httpClient = new HttpClient(handler)
        {
            BaseAddress = HealthDataApiMetadata.DefaultBaseAddress,
            Timeout = TimeSpan.FromMilliseconds(50),
        })
        {
            await Assert.ThrowsAsync<TaskCanceledException>(() =>
                Call(new HealthDataClient(httpClient), download: false, TestContext.Current.CancellationToken));

            var activity = Assert.Single(scope.Captured);
            Assert.Equal(ActivityStatusCode.Error, activity.Status);
            Assert.Equal(typeof(TaskCanceledException).FullName, activity.GetTagItem(HealthDataActivityTags.ErrorType));
        }
    }

    /// <summary>One call that parses its response, or one that copies it.</summary>
    private static Task Call(HealthDataClient client, bool download, CancellationToken cancellationToken)
        => download
            ? client.Users.DataPoints.ExportExerciseTcxAsync(
                new ExportExerciseTcxRequest { Name = UserName.Me.DataType("exercise").DataPoint("abc") }, new MemoryStream(), cancellationToken)
            : client.Users.GetProfileAsync(new GetProfileRequest { Name = UserName.Me.Profile }, cancellationToken);

    /// <summary>A body whose first read waits until the test lets it go.</summary>
    private sealed class GatedStream(byte[] body) : MemoryStream(body)
    {
        private readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Reading => _reading.Task;

        public void Release() => _released.TrySetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _reading.TrySetResult();
            await _released.Task.WaitAsync(cancellationToken);
            return await base.ReadAsync(buffer, cancellationToken);
        }

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            _reading.TrySetResult();
            await _released.Task.WaitAsync(cancellationToken);
            await base.CopyToAsync(destination, bufferSize, cancellationToken);
        }
    }

    /// <summary>
    /// A <c>Retry-After</c> sent as an HTTP-date becomes a duration measured from now.
    /// </summary>
    /// <remarks>
    /// RFC 9110 allows either form and they land in different properties, so a client that reads
    /// only the delta silently ignores the date. The subtraction used to run against
    /// DateTimeOffset.UtcNow, which is why this test could not be written before: there was no
    /// now to fix.
    /// </remarks>
    [Fact]
    public async Task RateLimitExposesRetryAfterSentAsAnHttpDate()
    {
        var now = new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(now);

        using var handler = FakeHttpMessageHandler.Responding(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = JsonContent.Of("""{"error":{"code":429,"status":"RESOURCE_EXHAUSTED"}}"""),
            };

            response.Headers.RetryAfter =
                new System.Net.Http.Headers.RetryConditionHeaderValue(now.AddSeconds(90));

            return response;
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = HealthDataApiMetadata.DefaultBaseAddress };
        var client = new HealthDataClient(httpClient, new HealthDataClientOptions { TimeProvider = time });

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.Equal(TimeSpan.FromSeconds(90), exception.RetryAfter);
    }

    /// <summary>A date already in the past means "now", not a negative wait.</summary>
    [Fact]
    public async Task ARetryAfterDateInThePastIsZeroRatherThanNegative()
    {
        var now = new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(now);

        using var handler = FakeHttpMessageHandler.Responding(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = JsonContent.Of("""{"error":{"code":429,"status":"RESOURCE_EXHAUSTED"}}"""),
            };

            response.Headers.RetryAfter =
                new System.Net.Http.Headers.RetryConditionHeaderValue(now.AddMinutes(-5));

            return response;
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = HealthDataApiMetadata.DefaultBaseAddress };
        var client = new HealthDataClient(httpClient, new HealthDataClientOptions { TimeProvider = time });

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.Equal(TimeSpan.Zero, exception.RetryAfter);
    }

    [Fact]
    public async Task RateLimitExposesRetryAfterFromTheHeader()
    {
        using var handler = FakeHttpMessageHandler.Responding(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = JsonContent.Of("""{"error":{"code":429,"status":"RESOURCE_EXHAUSTED"}}"""),
            };

            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(42));
            return response;
        });

        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.True(exception.IsRateLimited);
        Assert.Equal(TimeSpan.FromSeconds(42), exception.RetryAfter);
    }

    [Fact]
    public async Task RateLimitFallsBackToRetryInfoWhenNoHeaderIsSent()
    {
        // The Google Health rate-limit documentation describes 429 but never promises a
        // Retry-After header, so the RetryInfo detail is the more likely source.
        using var handler = FakeHttpMessageHandler.Responding(
            HttpStatusCode.TooManyRequests,
            """
            {"error":{"code":429,"status":"RESOURCE_EXHAUSTED","details":[
              {"@type":"type.googleapis.com/google.rpc.RetryInfo","retryDelay":"12.500s"}]}}
            """);

        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.Equal(TimeSpan.FromSeconds(12.5), exception.RetryAfter);
    }

    /// <summary>
    /// A failing status is a <see cref="HealthDataApiException"/> whatever its body looks like.
    /// </summary>
    /// <remarks>
    /// The status is the part a caller can always act on. When the body took a shape the parser did
    /// not expect, what surfaced was the parser's own exception, which carries no status at all and
    /// is not the type every example here tells a caller to catch.
    /// </remarks>
    [Theory]
    [InlineData("")]
    [InlineData("<html>502 Bad Gateway</html>")]
    [InlineData("\"Bad Gateway\"")]
    [InlineData("null")]
    [InlineData("""[{"error":{"code":502}}]""")]
    [InlineData("""{"error":"invalid_token"}""")]
    public async Task AFailureWhoseBodyIsNotTheEnvelopeStillReportsItsStatus(string body)
    {
        using var handler = FakeHttpMessageHandler.Responding(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = JsonContent.Of(body) };
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return response;
        });

        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.BadGateway, exception.StatusCode);
        Assert.Equal("health.users.getProfile", exception.OperationId);
        Assert.Equal(TimeSpan.FromSeconds(7), exception.RetryAfter);
        Assert.Null(exception.Error);
        Assert.Null(exception.Reason);
    }

    /// <summary>So is one whose connection drops while the body is still arriving.</summary>
    [Fact]
    public async Task AFailureWhoseBodyStopsPartWayStillReportsItsStatus()
    {
        using var handler = FakeHttpMessageHandler.Responding(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StreamContent(new DroppedStream()),
        });

        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HealthDataApiException>(() => client.Users.GetProfileAsync(
            new GetProfileRequest { Name = UserName.Me.Profile },
            TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.Null(exception.Error);
    }

    /// <summary>A body whose connection is gone by the time it is read.</summary>
    private sealed class DroppedStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => throw new HttpIOException(HttpRequestError.ResponseEnded, "The response ended prematurely.");
    }

    [Fact]
    public async Task CancellationPropagatesIntoTheBodyRead()
    {
        // ResponseHeadersRead means HttpClient.Timeout no longer bounds the body, so the caller's
        // token has to.
        using var cts = new CancellationTokenSource();

        using var handler = FakeHttpMessageHandler.Responding(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new BlockingStream(cts)),
            };

            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            return response;
        });

        var client = CreateClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.Users.GetProfileAsync(new GetProfileRequest { Name = UserName.Me.Profile }, cts.Token));
    }

    /// <summary>A body that never completes until the test cancels it.</summary>
    private sealed class BlockingStream(CancellationTokenSource cts) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await cts.CancelAsync();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
