using System.Buffers;
using System.Text.Json;

namespace Kkdev92.HealthData;

/// <summary>
/// Parses the Google error envelope from a response body.
/// </summary>
/// <remarks>
/// Reads at most a configured number of bytes. An error body is not under our control and must
/// never be buffered without a bound. A body that is truncated,
/// empty, not JSON, or JSON that is not the envelope yields <see langword="null"/> rather than an
/// exception: the status code already conveys the outcome, and failing to parse an error is not
/// itself worth throwing over.
/// </remarks>
public static class HealthDataErrorParser
{
    /// <summary>Parses an error envelope from a stream, reading no more than <paramref name="maxBytes"/>.</summary>
    public static async Task<HealthDataError?> ParseAsync(
        Stream stream,
        int maxBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        var buffer = ArrayPool<byte>.Shared.Rent(maxBytes);

        try
        {
            var read = await stream
                .ReadAtLeastAsync(buffer.AsMemory(0, maxBytes), maxBytes, throwOnEndOfStream: false, cancellationToken)
                .ConfigureAwait(false);

            return read == 0 ? null : Parse(buffer.AsSpan(0, read));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException
            or (InvalidOperationException and not ObjectDisposedException))
        {
            // The connection dropped part-way through, or what arrived does not decompress: the gzip
            // and deflate streams throw the second of these for that, and the Brotli stream the
            // third. Either way the explanation is lost and the status is not. A caller that
            // cancelled is not here: that is an OperationCanceledException, and it keeps going up.
            return null;
        }
        finally
        {
            // clearArray: the body that was in here is an error from a health API, and Google
            // writes user ids and data types into those. Handing the array to the next renter
            // with the bytes still in it would put them somewhere nobody thought to look.
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    /// <summary>Parses an error envelope from UTF-8 bytes.</summary>
    public static HealthDataError? Parse(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            // Read straight from the span. JsonDocument.Parse has no span overload, so this used
            // to copy the whole body — up to the byte bound, on every error — and the details that
            // outlive the document are cloned anyway.
            var reader = new Utf8JsonReader(utf8Json);
            using var document = JsonDocument.ParseValue(ref reader);

            // The kinds are asked for, not assumed. The sender is not always the service: a gateway
            // answers with a bare string, and an OAuth server puts one where the envelope has an
            // object. Both are JSON, and asking either for a property throws.
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("error", out var error)
                || error.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new HealthDataError
            {
                Code = ReadInt32(error, "code"),
                Message = ReadString(error, "message"),
                Status = ReadString(error, "status"),
                Details = ReadDetails(error),
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // Truncated by the byte bound, or not JSON at all. Or JSON with a property name that is
            // not text, which nothing notices until the name is compared.
            return null;
        }
    }

    private static List<HealthDataErrorDetail> ReadDetails(JsonElement error)
    {
        if (!error.TryGetProperty("details", out var details) || details.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<HealthDataErrorDetail>();

        foreach (var detail in details.EnumerateArray())
        {
            if (detail.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var type = ReadString(detail, "@type");

            result.Add(new HealthDataErrorDetail
            {
                Type = type,
                Reason = ReadString(detail, "reason"),
                Domain = ReadString(detail, "domain"),
                RetryDelay = GoogleDuration.TryParse(ReadString(detail, "retryDelay"), out var delay) ? delay : null,
                Metadata = ReadMetadata(detail),

                // Cloned so the value outlives the JsonDocument it came from.
                Raw = detail.Clone(),
            });
        }

        return result;
    }

    /// <summary>
    /// Reads <c>ErrorInfo.metadata</c>, which is a flat map of strings.
    /// </summary>
    /// <remarks>
    /// Non-string values are skipped rather than stringified. google.rpc.ErrorInfo declares
    /// <c>map&lt;string, string&gt;</c>, so anything else is a service sending something this
    /// shape cannot hold, and inventing a rendering for it would put a guess in a dictionary a
    /// caller is about to branch on.
    /// </remarks>
    private static Dictionary<string, string>? ReadMetadata(JsonElement detail)
    {
        if (!detail.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        Dictionary<string, string>? entries = null;

        foreach (var entry in metadata.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            try
            {
                var (name, value) = (entry.Name, entry.Value.GetString()!);

                (entries ??= new Dictionary<string, string>(StringComparer.Ordinal))[name] = value;
            }
            catch (InvalidOperationException)
            {
                // Not text, as in ReadString, and skipped like anything else this cannot hold.
            }
        }

        return entries;
    }

    private static int ReadInt32(JsonElement element, string name)
        => element.TryGetProperty(name, out var value)
           && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt32(out var number)
            ? number
            : 0;

    /// <summary>Reads a string property, or gives up on one that is missing or is not text.</summary>
    /// <remarks>
    /// A JSON string can hold an escape for half of a surrogate pair, or bytes that are not UTF-8,
    /// and still be well formed: the document parses, and it is reading the string that throws. One
    /// such field is no reason to lose the others. A message nobody can decode can sit beside a
    /// reason a caller can branch on.
    /// </remarks>
    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
