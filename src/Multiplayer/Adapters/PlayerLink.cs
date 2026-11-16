using System;
using ExiledToolkit.Game;
using Multiplayer.Core;

namespace Multiplayer.Adapters;

/// <summary>
/// Lets other mods reach the other players through Exiled's Toolkit. Their messages go over this mod's connection, and
/// the Toolkit hears from here who joined and left. One link stays connected the whole time and follows whichever game
/// is hosted or joined, so the leaves reported as a game closes still reach the mods.
/// </summary>
internal sealed class PlayerLink : ExiledToolkit.Game.IPlayerLink
{
    private readonly PlayersIn _in = new();
    private HostSession? _host;
    private FriendSession? _friend;
    private IdTable? _ids;

    private PlayerLink()
    {
    }

    public static PlayerLink Connect()
    {
        var link = new PlayerLink();

        OtherPlayers.Connect(link);

        return link;
    }

    public long? ActingFor => _host is null ? null : HostBus.ActingFor;

    /// <summary>Hosting started, or went on in a new world after a trip.</summary>
    public void Host(HostSession session)
    {
        _host = session;
        _friend = null;
        _ids = null;
    }

    /// <summary>Hosting stopped or the world is closing: every friend in has left, as far as the mods can tell.</summary>
    public void StopHosting()
    {
        EveryoneLeft();
        _host = null;
    }

    public void Join(FriendSession session, IdTable ids)
    {
        EveryoneLeft();
        _host = null;
        _friend = session;
        _ids = ids;
    }

    public void StopJoining()
    {
        _friend = null;
        _ids = null;
    }

    public bool SendToHost(string channel, byte[] body) => _friend is { } friend && friend.SendMod(channel, body);

    public bool SendTo(long character, string channel, byte[] body) => _host is { } host && host.SendMod(character, new ModMessage(channel, body));

    public bool SendToEveryone(string channel, byte[] body) => _host is { } host && host.SendModToEveryone(new ModMessage(channel, body));

    public bool RunFor(long character, Action run)
    {
        if (_host is not null) return HostBus.RunAs(character, run);

        run();

        return true;
    }

    public long? HostIdOf(long id) => _ids is { } ids ? ids.Host(id) : id;

    public long? LocalIdOf(long hostId) => _ids is { } ids ? ids.Local(hostId) : hostId;

    /// <summary>On the host: a friend has the whole save and is in.</summary>
    public void Joined(long body)
    {
        _in.Join(body);
        OtherPlayers.ReportJoined(this, body);
    }

    /// <summary>On the host: a friend who was in left.</summary>
    public void Left(long body)
    {
        if (_in.Leave(body)) OtherPlayers.ReportLeft(this, body);
    }

    /// <summary>On the host: a mod message from the friend who plays <paramref name="body"/>.</summary>
    public void Heard(long body, ModMessage message) => OtherPlayers.Deliver(this, new PlayerMessage(message.Channel, body, message.Body));

    /// <summary>On a friend's copy: a mod message from the host.</summary>
    public void HeardFromHost(ModMessage message) => OtherPlayers.Deliver(this, new PlayerMessage(message.Channel, 0, message.Body));

    private void EveryoneLeft()
    {
        foreach (var body in _in.LeaveAll()) OtherPlayers.ReportLeft(this, body);
    }
}
