using System.Collections.Generic;
using System.Linq;
using Xunit;
using RhinoMCPPlugin;

public class BindHostTests
{
    [Fact]
    public void ResolveHost_prefers_first_nonblank()
    {
        Assert.Equal("127.0.0.1", BindHost.ResolveHost("", "  ", "127.0.0.1"));
    }

    [Fact]
    public void ResolveHost_defaults_to_all_interfaces()
    {
        Assert.Equal("0.0.0.0", BindHost.ResolveHost());
        Assert.Equal("0.0.0.0", BindHost.ResolveHost(null, "", "   "));
    }

    [Fact]
    public void BuildOptions_has_all_then_loopback_first()
    {
        var opts = BindHost.BuildOptions(new List<NicInfo>());
        Assert.Equal("0.0.0.0", opts[0].Host);
        Assert.Equal("127.0.0.1", opts[1].Host);
    }

    [Fact]
    public void BuildOptions_with_no_nics_still_offers_two()
    {
        Assert.Equal(2, BindHost.BuildOptions(new List<NicInfo>()).Count);
    }

    [Fact]
    public void BuildOptions_lists_nics_as_name_dash_ip()
    {
        var opts = BindHost.BuildOptions(new[] { new NicInfo("Ethernet", "192.168.1.10") });
        Assert.Contains(opts, o => o.Host == "192.168.1.10" && o.Label == "Ethernet — 192.168.1.10");
    }

    [Fact]
    public void BuildOptions_appends_ensureHost_when_absent()
    {
        var opts = BindHost.BuildOptions(new List<NicInfo>(), "10.0.0.5");
        Assert.Single(opts, o => o.Host == "10.0.0.5");
    }

    [Fact]
    public void BuildOptions_does_not_duplicate_ensureHost()
    {
        var opts = BindHost.BuildOptions(new[] { new NicInfo("Wi-Fi", "10.0.0.5") }, "10.0.0.5");
        Assert.Single(opts.Where(o => o.Host == "10.0.0.5"));
    }

    [Fact]
    public void DescribeHost_maps_wildcard_loopback_nic_and_passthrough()
    {
        var nics = new[] { new NicInfo("Ethernet", "192.168.1.10") };
        Assert.Equal("alle Interfaces (0.0.0.0)", BindHost.DescribeHost("0.0.0.0", nics));
        Assert.Equal("nur dieser Rechner (127.0.0.1)", BindHost.DescribeHost("127.0.0.1", nics));
        Assert.Equal("Ethernet — 192.168.1.10", BindHost.DescribeHost("192.168.1.10", nics));
        Assert.Equal("10.9.9.9", BindHost.DescribeHost("10.9.9.9", nics));
    }
}
