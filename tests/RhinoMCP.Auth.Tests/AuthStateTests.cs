using System;
using System.IO;
using Xunit;
using RhinoMCPPlugin.Auth;

public class AuthStateTests
{
    [Fact]
    public void ExportTo_writes_valid_auth_json()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rhinomcp-exp-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = AuthExport.Write(dir, "tok-abc", "sha256:ff00");
            Assert.True(File.Exists(path));
            var m = AuthMaterial.FromJson(File.ReadAllText(path));
            Assert.Equal(1, m.Version);
            Assert.Equal("tok-abc", m.Token);
            Assert.Equal("sha256:ff00", m.Fingerprint);
            Assert.EndsWith("rhinomcp-auth.json", path);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void ValidateForStart_fails_when_tls_on_without_material()
    {
        Assert.False(string.IsNullOrEmpty(AuthExport.ValidateForStart(true, false)));
    }

    [Fact]
    public void ValidateForStart_ok_when_tls_off_or_material_present()
    {
        Assert.Null(AuthExport.ValidateForStart(false, false));
        Assert.Null(AuthExport.ValidateForStart(true, true));
    }
}
