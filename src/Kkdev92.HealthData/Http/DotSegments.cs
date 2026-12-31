namespace Kkdev92.HealthData.Http;

/// <summary>
/// The two path segments that cannot name anything: <c>.</c> and <c>..</c>.
/// </summary>
/// <remarks>
/// <para>
/// A URL reads them as this level and the one above, and they are removed before a request is sent
/// (RFC 3986 section 5.2.4). An id equal to either never reaches the service. It moves the request
/// to another resource instead: <c>subscribers/s/subscriptions/..</c> is the subscriber, and a
/// delete sent there is a delete of the subscriber.
/// </para>
/// <para>
/// Escaping does not help. A dot is an unreserved character, so <c>%2E%2E</c> is the same path and
/// is removed the same way. Refusing the value is what is left.
/// </para>
/// </remarks>
internal static class DotSegments
{
    /// <summary>Whether any segment of a path is <c>.</c> or <c>..</c>.</summary>
    public static bool AppearIn(ReadOnlySpan<char> path)
    {
        foreach (var range in path.Split('/'))
        {
            if (path[range] is "." or "..")
            {
                return true;
            }
        }

        return false;
    }
}
