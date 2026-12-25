using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class WindowCommandTests
{
    [Fact]
    public void A_password_with_bars_and_spaces_comes_through_whole()
    {
        Assert.Equal(new WindowCommand.SetPassword("a|b c%"), WindowCommand.Parse("password|a%7Cb%20c%25"));
    }

    [Fact]
    public void Joining_by_address_carries_the_address_and_password()
    {
        Assert.Equal(new WindowCommand.Join("1.2.3.4:27960", "pw"), WindowCommand.Parse("join|1.2.3.4%3A27960|pw"));
    }

    [Fact]
    public void Joining_over_Steam_needs_a_real_Steam_id()
    {
        Assert.Equal(new WindowCommand.JoinSteam(76561198000000001, ""), WindowCommand.Parse("joinsteam|76561198000000001|"));
        Assert.Null(WindowCommand.Parse("joinsteam|0|"));
        Assert.Null(WindowCommand.Parse("joinsteam|bob|"));
    }

    [Theory]
    [InlineData("tab|host", WindowTab.Host)]
    [InlineData("tab|join", WindowTab.Join)]
    [InlineData("tab|players", WindowTab.Players)]
    [InlineData("tab|bags", WindowTab.Bags)]
    [InlineData("tab|skin", WindowTab.Skin)]
    public void Each_tab_has_a_name_the_page_uses(string message, WindowTab tab)
    {
        Assert.Equal(new WindowCommand.ShowTab(tab), WindowCommand.Parse(message));
        Assert.Equal(message, "tab|" + WindowCommand.TabName(tab));
    }

    [Theory]
    [InlineData("skin|1004", 1004)]
    [InlineData("skin|0", 0)]
    public void Picking_a_skin_carries_its_row(string message, int row)
    {
        Assert.Equal(new WindowCommand.ChooseSkin(row), WindowCommand.Parse(message));
    }

    [Theory]
    [InlineData("skin|veteran")]
    [InlineData("skin|-4")]
    [InlineData("skin|")]
    public void A_broken_skin_pick_is_dropped(string message)
    {
        Assert.Null(WindowCommand.Parse(message));
    }

    [Fact]
    public void Taking_an_item_names_the_item_and_where_it_goes()
    {
        Assert.Equal(new WindowCommand.Take(new BagItem.Live(4021), 77), WindowCommand.Parse("take|l4021|77"));
        Assert.Equal(new WindowCommand.Take(new BagItem.Kept(3), -5), WindowCommand.Parse("take|k3|-5"));
    }

    [Theory]
    [InlineData("take|x4021|77")]
    [InlineData("take|l|77")]
    [InlineData("take|l-4|77")]
    [InlineData("take|l4021|home")]
    public void A_broken_take_is_dropped(string message)
    {
        Assert.Null(WindowCommand.Parse(message));
    }

    [Fact]
    public void An_item_key_reads_back_as_the_same_item()
    {
        BagItem[] items = { new BagItem.Live(4021), new BagItem.Kept(0) };

        foreach (var item in items) Assert.Equal(item, BagItem.Parse(item.Key));
    }

    [Fact]
    public void Kicking_needs_a_player()
    {
        Assert.Equal(new WindowCommand.Kick(2), WindowCommand.Parse("kick|2"));
        Assert.Null(WindowCommand.Parse("kick|0"));
        Assert.Null(WindowCommand.Parse("kick"));
    }

    [Theory]
    [InlineData("ready", typeof(WindowCommand.Ready))]
    [InlineData("close", typeof(WindowCommand.Close))]
    [InlineData("host", typeof(WindowCommand.StartHosting))]
    [InlineData("stop", typeof(WindowCommand.StopHosting))]
    [InlineData("paste", typeof(WindowCommand.Paste))]
    [InlineData("lookup", typeof(WindowCommand.LookUpPublic))]
    [InlineData("leave", typeof(WindowCommand.Leave))]
    [InlineData("invite", typeof(WindowCommand.Invite))]
    public void Commands_without_arguments_read(string message, System.Type type)
    {
        Assert.IsType(type, WindowCommand.Parse(message));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dance")]
    [InlineData("host|now")]
    [InlineData("join|1.2.3.4")]
    [InlineData("focus|maybe")]
    [InlineData("port|-1")]
    public void Anything_else_is_ignored(string message)
    {
        Assert.Null(WindowCommand.Parse(message));
    }

    [Fact]
    public void A_message_from_the_page_reads_once_its_prefix_is_off()
    {
        Assert.Equal(new WindowCommand.Kick(2), WindowCommand.FromPage("slmod|multiplayer|kick|2"));
        Assert.Null(WindowCommand.FromPage("slmod|packrat|kick|2"));
        Assert.Null(WindowCommand.FromPage("kick|2"));
    }

    [Theory]
    [InlineData("slmod|multiplayer|password|hunter2", "password")]
    [InlineData("slmod|multiplayer|join|192.168.1.20|hunter2", "join")]
    [InlineData("slmod|multiplayer|leave", "leave")]
    public void The_log_gets_only_a_commands_name_never_what_was_typed(string message, string name)
    {
        Assert.Equal(name, WindowCommand.NameIn(message));
    }
}
