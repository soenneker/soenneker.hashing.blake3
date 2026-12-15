using System;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Hashing.Blake3.Abstract;
using Soenneker.Hashing.Blake3.Registrars;

namespace Soenneker.Hashing.Blake3.Tests;

public sealed class Blake3RegistrationTests
{
    [Test]
    public void Scoped_util_hashes_and_verifies_without_filesystem_services()
    {
        using var provider = new ServiceCollection().AddBlake3UtilAsScoped().BuildServiceProvider(validateScopes: true);
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var util = first.ServiceProvider.GetRequiredService<IBlake3Util>();
        util.Should().BeSameAs(first.ServiceProvider.GetRequiredService<IBlake3Util>());
        util.Should().NotBeSameAs(second.ServiceProvider.GetRequiredService<IBlake3Util>());

        byte[] bytes = "abc"u8.ToArray();
        byte[] expected = Blake3Hasher.Hash(bytes);
        util.Hash("abc").Should().Equal(expected);
        util.Verify(bytes, expected).Should().BeTrue();
        util.Verify("changed", util.HashToString("abc")).Should().BeFalse();
        util.Verify("abc", Convert.ToHexString(expected)).Should().BeTrue();
    }

    [Test]
    public void Singleton_util_writes_the_same_digest_across_scopes()
    {
        using var provider = new ServiceCollection().AddBlake3UtilAsSingleton().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var util = provider.GetRequiredService<IBlake3Util>();
        util.Should().BeSameAs(scope.ServiceProvider.GetRequiredService<IBlake3Util>());

        byte[] bytes = "abc"u8.ToArray();
        Span<byte> digest = stackalloc byte[32];
        util.HashParallel(bytes, digest);
        util.Verify(bytes.AsSpan(), digest).Should().BeTrue();
        digest.Clear();
        util.Hash(bytes.AsSpan(), digest);
        digest.ToArray().Should().Equal(Blake3Hasher.Hash(bytes));
    }
}
