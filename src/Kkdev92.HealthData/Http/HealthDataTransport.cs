using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kkdev92.HealthData.Diagnostics;
using Kkdev92.HealthData.Serialization;

namespace Kkdev92.HealthData.Http;

/// <summary>
/// Sends generated requests and materializes their responses.
/// </summary>
/// <remarks>
/// <para>
/// Responses are read with <see cref="HttpCompletionOption.ResponseHeadersRead"/> so a large
/// history page is not buffered twice. That has a consequence
/// worth stating plainly: <see cref="HttpClient.Timeout"/> then covers only the headers, so the
/// caller's <see cref="CancellationToken"/> is propagated into the body read and the
/// deserialization. Nothing here relies on the client timeout to bound the whole exchange.
/// </para>
/// <para>
/// Failures are surfaced as <see cref="HealthDataApiException"/> with the parsed error
/// envelope attached. The error body is read under a byte bound, and the service's
/// human-readable message never reaches the exception message.
/// </para>
/// </remarks>
public sealed class HealthDataTransport(HttpClient httpClient, HealthDataClientOptions options)
{
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    private readonly HealthDataClientOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <summary>Sends a request and deserializes a typed JSON response.</summary>
    public async Task<TResponse> SendAsync<TResponse>(
        HealthDataOperationDescriptor descriptor,
        string relativeUri,
        HttpContent? content,
        JsonTypeInfo<TResponse> responseTypeInfo,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(responseTypeInfo);

        using var activity = StartOperation(descriptor);
        using var response = await SendCoreAsync(descriptor, relativeUri, content, activity, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

            TResponse? value;

            await using (stream.ConfigureAwait(false))
            {
                value = await JsonSerializer
                    .DeserializeAsync(stream, responseTypeInfo, cancellationToken)
                    .ConfigureAwait(false);
            }

            // A success status with a null body means the service sent literal `null`, which no
            // operation in this contract does. Surfacing it as an API exception is more useful than
            // returning null from a non-nullable signature.
            return value ?? throw new HealthDataApiException(response.StatusCode, descriptor.Id);
        }
        catch (Exception ex)
        {
            RecordFailure(activity, ex, cancellationToken);
            throw;
        }
    }

    /// <summary>Sends a request that returns no meaningful body.</summary>
    public async Task SendAsync(
        HealthDataOperationDescriptor descriptor,
        string relativeUri,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var activity = StartOperation(descriptor);
        using var response = await SendCoreAsync(descriptor, relativeUri, content, activity, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Sends a request and copies a media response into <paramref name="destination"/>.</summary>
    /// <remarks>
    /// Streaming rather than buffering: an exported TCX can be large, and materializing it as a
    /// string would defeat the point.
    /// </remarks>
    public async Task DownloadAsync(
        HealthDataOperationDescriptor descriptor,
        string relativeUri,
        Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        using var activity = StartOperation(descriptor);
        using var response = await SendCoreAsync(descriptor, relativeUri, content: null, activity, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

            await using (stream.ConfigureAwait(false))
            {
                await stream.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            RecordFailure(activity, ex, cancellationToken);
            throw;
        }
    }

    /// <summary>Serializes a request body using the write contract, which omits output-only fields.</summary>
    /// <remarks>
    /// <para>
    /// Straight to UTF-8. The serializer writes UTF-8 internally, so producing a string first and
    /// encoding it back was a round trip through UTF-16 that the wire never sees.
    /// </para>
    /// <para>
    /// Buffered rather than streamed, deliberately: the length is known up front and sent as
    /// <c>Content-Length</c>. <c>JsonContent</c> would serialize while sending instead, which
    /// leaves the length unknown and switches the request to chunked transfer.
    /// </para>
    /// </remarks>
    public static HttpContent CreateJsonContent<TRequest>(TRequest value, JsonTypeInfo<TRequest> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(value, typeInfo));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        return content;
    }

    private Uri BaseAddress => _httpClient.BaseAddress ?? _options.BaseAddress;

    /// <summary>Starts the activity a whole operation runs under.</summary>
    /// <remarks>
    /// Owned by the method the caller awaits rather than by <see cref="SendCoreAsync"/>, which
    /// returns as soon as the headers are in. Most of a large page is still to come then, and an
    /// activity that ended there would report the time of the headers and miss a body that failed.
    /// </remarks>
    private Activity? StartOperation(HealthDataOperationDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        return HealthDataDiagnostics.StartOperation(descriptor, BaseAddress);
    }

    /// <summary>Records what ended an operation, unless it was the caller.</summary>
    /// <remarks>
    /// A caller that cancels has not seen a failure, and has not seen a success either, whatever the
    /// headers said before the body was abandoned. Only the caller's own token says that is what
    /// happened: <see cref="HttpClient.Timeout"/> arrives as the same exception type.
    /// </remarks>
    private static void RecordFailure(Activity? activity, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Unset);
            return;
        }

        HealthDataDiagnostics.RecordException(activity, exception);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(
        HealthDataOperationDescriptor descriptor,
        string relativeUri,
        HttpContent? content,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(relativeUri);

        using var request = new HttpRequestMessage(descriptor.Method, new Uri(BaseAddress, ApplySystemParameters(relativeUri)))
        {
            Content = content,
        };

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.SetHealthDataOperation(descriptor);

        HttpResponseMessage response;

        try
        {
            response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RecordFailure(activity, ex, cancellationToken);
            throw;
        }

        HealthDataDiagnostics.RecordResponse(activity, response.StatusCode);

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        try
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            HealthDataError? error;

            await using (stream.ConfigureAwait(false))
            {
                error = await HealthDataErrorParser
                    .ParseAsync(stream, _options.MaxErrorResponseBytes, cancellationToken)
                    .ConfigureAwait(false);
            }

            throw new HealthDataApiException(
                response.StatusCode,
                descriptor.Id,
                error,
                ResolveRetryAfter(response, error));
        }
        finally
        {
            response.Dispose();
        }
    }

    /// <summary>
    /// Appends Google system parameters that apply to every operation.
    /// </summary>
    /// <remarks>
    /// These are transport policy rather than part of any operation's contract, so they are added
    /// here instead of by the generated request builders.
    /// </remarks>
    private string ApplySystemParameters(string relativeUri)
    {
        if (_options.PrettyPrintResponses)
        {
            // Send nothing and accept the service default, which is to indent.
            return relativeUri;
        }

        var separator = relativeUri.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        return $"{relativeUri}{separator}prettyPrint=false";
    }

    /// <summary>
    /// Determines how long to wait before retrying, if the service said anything about it.
    /// </summary>
    /// <remarks>
    /// The <c>Retry-After</c> header takes precedence, then a <c>google.rpc.RetryInfo</c> detail.
    /// The Google Health rate-limit documentation describes 429 responses but never promises a
    /// <c>Retry-After</c> header, so this is often null.
    /// </remarks>
    private TimeSpan? ResolveRetryAfter(HttpResponseMessage response, HealthDataError? error)
        => response.Headers.RetryAfter.ToDelay(_options.TimeProvider)
           ?? error?.Details.FirstOrDefault(d => d.IsRetryInfo)?.RetryDelay?.ToTimeSpan();

    /// <summary>Returns the read contract for a generated type.</summary>
    public static JsonTypeInfo<T> ReadInfo<T>() => HealthDataJson.ReadInfo<T>();

    /// <summary>Returns the write contract for a generated type.</summary>
    public static JsonTypeInfo<T> WriteInfo<T>() => HealthDataJson.WriteInfo<T>();
}
