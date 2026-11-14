using System;
using System.IO;
using System.Security.AccessControl;
using Xunit;
using RhinoMCPPlugin.Auth;

public class TlsCertificateTests
{
    [Fact]
    public void Generate_has_private_key_and_cn()
    {
        using var cert = TlsCertificate.Generate();
        Assert.True(cert.HasPrivateKey);
        Assert.Contains("CN=RhinoMCP", cert.Subject);
    }

    [Fact]
    public void Save_then_Load_round_trips_and_fingerprint_stable()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rhinomcp-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pfx = Path.Combine(dir, "server.pfx");
        try
        {
            using var cert = TlsCertificate.Generate();
            var fpBefore = TokenUtil.Sha256Fingerprint(cert.RawData);
            TlsCertificate.Save(cert, pfx);
            using var loaded = TlsCertificate.Load(pfx);
            Assert.True(loaded.HasPrivateKey);
            Assert.Equal(fpBefore, TokenUtil.Sha256Fingerprint(loaded.RawData));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void WriteOwnerOnly_restricts_permissions_to_owner()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rhinomcp-tok-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "token");
        try
        {
            TlsCertificate.WriteOwnerOnly(path, System.Text.Encoding.UTF8.GetBytes("secret-token"));
            Assert.Equal("secret-token", File.ReadAllText(path));
            if (OperatingSystem.IsWindows())
                Assert.True(new FileInfo(path).GetAccessControl().AreAccessRulesProtected);
            else
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_restricts_permissions_to_owner()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rhinomcp-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pfx = Path.Combine(dir, "server.pfx");
        try
        {
            using var cert = TlsCertificate.Generate();
            TlsCertificate.Save(cert, pfx);
            if (OperatingSystem.IsWindows())
            {
                Assert.True(new FileInfo(pfx).GetAccessControl().AreAccessRulesProtected);
            }
            else
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(pfx));
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
