using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Authentication;
using System.Threading.Tasks;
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
    public async Task Loaded_cert_authenticates_as_SslStream_server()
    {
        // The regression that shipped: TlsCertificate.Load used EphemeralKeySet,
        // which Windows/SChannel cannot use for SslStream server authentication
        // ("the platform does not support ephemeral keys") — the TLS handshake
        // aborted and the bridge saw UNEXPECTED_EOF. This proves a loaded cert can
        // actually complete a server-side handshake, which the round-trip and
        // fingerprint tests never exercised.
        var dir = Path.Combine(Path.GetTempPath(), "rhinomcp-tls-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pfx = Path.Combine(dir, "server.pfx");
        try
        {
            using (var cert = TlsCertificate.Generate())
                TlsCertificate.Save(cert, pfx);
            using var loaded = TlsCertificate.Load(pfx);

            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            Exception serverEx = null;
            var serverTask = Task.Run(async () =>
            {
                using var s = await listener.AcceptTcpClientAsync();
                using var ssl = new SslStream(s.GetStream(), false);
                try
                {
                    await ssl.AuthenticateAsServerAsync(
                        loaded, false, SslProtocols.Tls12 | SslProtocols.Tls13, false);
                }
                catch (Exception e) { serverEx = e; }
            });

            Exception clientEx = null;
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(IPAddress.Loopback, port);
                using var cssl = new SslStream(client.GetStream(), false, (a, b, c, d) => true);
                try { await cssl.AuthenticateAsClientAsync("RhinoMCP"); }
                catch (Exception e) { clientEx = e; }
            }
            await serverTask;
            listener.Stop();

            Assert.True(serverEx == null,
                "server-side TLS authentication threw: " + serverEx?.Message);
            Assert.Null(clientEx);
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
