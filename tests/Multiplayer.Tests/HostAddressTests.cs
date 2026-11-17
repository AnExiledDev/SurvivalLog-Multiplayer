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
    public void Anything_else_is_turned_down_instead_of_guessed(string? text)
    {
        Assert.Null(HostAddress.Parse(text, DefaultPort));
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
