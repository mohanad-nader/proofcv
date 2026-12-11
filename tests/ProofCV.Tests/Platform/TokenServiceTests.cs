using ProofCV.Infrastructure.Security;

namespace ProofCV.Tests.Platform;

public class TokenServiceTests
{
    private readonly TokenService _t = new();

    [Fact] public void Create_IsUniqueOver1000Calls() => Assert.Equal(1000, Enumerable.Range(0, 1000).Select(_ => _t.Create().Raw).Distinct().Count());

    [Fact]
    public void Hash_IsStableLowerHexSha256()
    {
        var h = _t.Hash("abc");
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", h);
        Assert.Equal(h, _t.Hash("abc"));
    }

    [Fact] public void Create_HashMatchesRaw() { var g = _t.Create(); Assert.Equal(_t.Hash(g.Raw), g.Hash); }
    [Fact] public void HashEquals_FalseOnDifferentValues() { Assert.True(_t.HashEquals("a", "a")); Assert.False(_t.HashEquals("a", "b")); Assert.False(_t.HashEquals("a", "ab")); }
}
