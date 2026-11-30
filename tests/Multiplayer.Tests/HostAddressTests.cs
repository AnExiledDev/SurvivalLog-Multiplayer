using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class HostAddressTests
{
    private const int DefaultPort = 27960;

    [Theory]
    [InlineData("192.168.1.20:28000", "192.168.1.20", 28000)]
    [InlineData("  192.168.1.20:28000  ", "192.168.1.20", 28000)]
    [InlineData("192.168.1.20", "192.168.1.20", DefaultPort)]
    [InlineData("my-pc.lan", "my-pc.lan", DefaultPort)]
    [InlineData("my-pc.lan:30000", "my-pc.lan", 30000)]
    [InlineData("[::1]:28000", "::1", 28000)]
    [InlineData("[fe80::1]", "fe80::1", DefaultPort)]
    [InlineData("2001:db8::7", "2001:db8::7", DefaultPort)]
    [InlineData("fe80::1%12", "fe80::1%12", DefaultPort)]
    [InlineData("[fe80::1%eth0]:28000", "fe80::1%eth0", 28000)]
    [InlineData("10.0.0.255", "10.0.0.255", DefaultPort)]
    [InlineData("pc-2", "pc-2", DefaultPort)]
    public void What_a_friend_pastes_reads_as_a_host_and_port(string text, string host, int port)
    {
        Assert.Equal(new HostAddress(host, port), HostAddress.Parse(text, DefaultPort));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("192.168.1.20 28000")]
    [InlineData("192.168.1.20:")]
    [InlineData("192.168.1.20:abc")]
    [InlineData("192.168.1.20:80")]
    [InlineData("192.168.1.20:70000")]
    [InlineData("192.168.1.20:+2800")]
    [InlineData("my_pc")]
    [InlineData("[::1")]
    [InlineData("[::1]28000")]
    [InlineData("[my-pc]:28000")]
    [InlineData("::zz")]
    [InlineData("fe80::1%")]
    [InlineData("[fe80::1%]:28000")]
    [InlineData("fe80::1%e/0")]
    public void Anything_else_is_turned_down_instead_of_guessed(string? text)
    {
        Assert.Null(HostAddress.Parse(text, DefaultPort));
    }

    [Theory]
    [InlineData("192.168.1")]
    [InlineData("192.168.1:28000")]
    [InlineData("10")]
    [InlineData("192.168.1.20.5")]
    [InlineData("192.168.1.256")]
    [InlineData("192.168..20")]
    public void A_half_typed_address_is_turned_down_instead_of_reaching_some_other_pc(string text)
    {
        // The system would read "192.168.1" as 192.168.0.1, and the join would wait for a timeout there.
        Assert.Null(HostAddress.Parse(text, DefaultPort));
    }

    [Fact]
    public void A_link_local_address_written_out_reads_back_with_its_zone()
    {
        var address = new HostAddress("fe80::1%12", 28000);

        Assert.Equal("[fe80::1%12]:28000", address.ToString());
        Assert.Equal(address, HostAddress.Parse(address.ToString(), DefaultPort));
    }

    [Theory]
    [InlineData("1.2.3.4", 27960, "1.2.3.4:27960")]
    [InlineData("::1", 28000, "[::1]:28000")]
    public void It_writes_back_the_way_it_is_typed(string host, int port, string text)
    {
        Assert.Equal(text, new HostAddress(host, port).ToString());
    }

    [Fact]
    public void An_address_written_out_reads_back_the_same()
    {
        var address = new HostAddress("2001:db8::7", 28000);

        Assert.Equal(address, HostAddress.Parse(address.ToString(), DefaultPort));
    }
}
