namespace Kkdev92.HealthData.Tests;

/// <summary>
/// The floors under <see cref="HealthDataClientOptions"/>.
/// </summary>
/// <remarks>
/// Every request the client sends to <see cref="HealthDataClientOptions.BaseAddress"/> carries a
/// bearer token for somebody's health record. The property exists to be overridden, which is
/// exactly why it needs a floor, and the floor is worth pinning: it was the least-covered code in
/// the assembly.
/// </remarks>
public sealed class HealthDataClientOptionsTests
{
    [Fact]
    public void TheDefaultIsGoogle()
        => Assert.Equal(HealthDataApiMetadata.DefaultBaseAddress, new HealthDataClientOptions().BaseAddress);

    [Theory]
    [InlineData("https://emulator.example.test/")]
    [InlineData("http://localhost:8080/")]
    [InlineData("http://127.0.0.1:8080/")]
    [InlineData("http://[::1]:8080/")]
    public void HttpsAnywhereAndPlainHttpToLoopbackAreAccepted(string address)
    {
        var options = new HealthDataClientOptions { BaseAddress = new Uri(address) };

        Assert.Equal(new Uri(address), options.BaseAddress);
    }

    [Theory]
    [InlineData("http://example.test/")]          // plaintext to a real host: the token would go in the clear
    [InlineData("ftp://localhost/")]              // IsLoopback is true here too, and the scheme is not HTTP
    [InlineData("file://localhost/")]
    public void AnAddressThatWouldPutTheTokenOnTheWireInTheClearIsRefused(string address)
    {
        var exception = Assert.Throws<ArgumentException>(() => new HealthDataClientOptions
        {
            BaseAddress = new Uri(address),
        });

        Assert.Equal(nameof(HealthDataClientOptions.BaseAddress), exception.ParamName);
        Assert.Contains("not HTTPS", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARelativeAddressIsRefused()
    {
        var exception = Assert.Throws<ArgumentException>(() => new HealthDataClientOptions
        {
            BaseAddress = new Uri("v4/", UriKind.Relative),
        });

        Assert.Contains("absolute", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANullAddressIsRefused()
        => Assert.Throws<ArgumentNullException>(() => new HealthDataClientOptions { BaseAddress = null! });

    [Fact]
    public void TheRefusalNamesTheHostButNotACredentialPutInTheAddress()
    {
        // The misconfiguration this message complains about is precisely the one where somebody
        // has put a secret into the URI. Objecting to it must not repeat it.
        var exception = Assert.Throws<ArgumentException>(() => new HealthDataClientOptions
        {
            BaseAddress = new Uri("http://user:hunter2@example.test:8443/api?token=abc#frag"),
        });

        Assert.Contains("http://example.test:8443", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("token=abc", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("frag", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A bound no error body can be read under is refused where it is written.</summary>
    /// <remarks>
    /// It used to be accepted, and then thrown over by the read it was meant for. That is the first
    /// failing response, so the exception about the bound arrived in place of the one carrying the
    /// service's status.
    /// </remarks>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void AnErrorBoundThatReadsNothingIsRefused(int bytes)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new HealthDataClientOptions
        {
            MaxErrorResponseBytes = bytes,
        });

        Assert.Equal(nameof(HealthDataClientOptions.MaxErrorResponseBytes), exception.ParamName);
    }

    [Fact]
    public void AnyPositiveErrorBoundIsAccepted()
        => Assert.Equal(1, new HealthDataClientOptions { MaxErrorResponseBytes = 1 }.MaxErrorResponseBytes);
}
