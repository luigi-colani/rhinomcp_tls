using Newtonsoft.Json.Linq;
using Xunit;
using RhinoMCPPlugin.Auth;

public class AuthFrameTests
{
    [Fact]
    public void IsAuthFrame_accepts_type_auth_with_token()
    {
        var o = new JObject { ["type"] = "auth", ["token"] = "abc" };
        Assert.True(AuthFrame.IsAuthFrame(o, out var tok));
        Assert.Equal("abc", tok);
    }

    [Fact]
    public void IsAuthFrame_rejects_other_frames_and_missing_token()
    {
        Assert.False(AuthFrame.IsAuthFrame(new JObject { ["type"] = "get_objects" }, out _));
        Assert.False(AuthFrame.IsAuthFrame(new JObject { ["type"] = "auth" }, out _));
        Assert.False(AuthFrame.IsAuthFrame(new JObject { ["type"] = "auth", ["token"] = "" }, out _));
    }

    [Fact]
    public void Result_shapes_ok_and_error()
    {
        var ok = AuthFrame.Result(true);
        Assert.Equal("auth_result", (string)ok["type"]);
        Assert.True((bool)ok["ok"]);

        var err = AuthFrame.Result(false, "nope");
        Assert.False((bool)err["ok"]);
        Assert.Equal("nope", (string)err["message"]);
    }
}
