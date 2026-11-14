using System;
using Xunit;
using RhinoMCPPlugin.Auth;

public class AuthHelpersTests
{
    [Fact]
    public void AuthMaterial_round_trips_json()
    {
        var m = AuthMaterial.Current("abc123", "sha256:deadbeef");
        var round = AuthMaterial.FromJson(m.ToJson());
        Assert.Equal(1, round.Version);
        Assert.Equal("abc123", round.Token);
        Assert.Equal("sha256:deadbeef", round.Fingerprint);
    }

    [Fact]
    public void AuthMaterial_rejects_wrong_version()
    {
        var json = "{\"version\":2,\"token\":\"x\",\"fingerprint\":\"sha256:y\"}";
        Assert.ThrowsAny<Exception>(() => AuthMaterial.FromJson(json));
    }

    [Fact]
    public void NewToken_is_64_hex_chars_and_unique()
    {
        var a = TokenUtil.NewToken();
        var b = TokenUtil.NewToken();
        Assert.Matches("^[0-9a-f]{64}$", a);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ConstantTimeEquals_true_for_equal_false_for_diff_and_length()
    {
        Assert.True(TokenUtil.ConstantTimeEquals("token123", "token123"));
        Assert.False(TokenUtil.ConstantTimeEquals("token123", "token124"));
        Assert.False(TokenUtil.ConstantTimeEquals("short", "longer-value"));
    }

    [Fact]
    public void Sha256Fingerprint_is_stable_and_prefixed()
    {
        var der = new byte[] { 1, 2, 3, 4 };
        var fp1 = TokenUtil.Sha256Fingerprint(der);
        var fp2 = TokenUtil.Sha256Fingerprint(der);
        Assert.Matches("^sha256:[0-9a-f]{64}$", fp1);
        Assert.Equal(fp1, fp2);
        Assert.NotEqual(fp1, TokenUtil.Sha256Fingerprint(new byte[] { 4, 3, 2, 1 }));
    }
}
