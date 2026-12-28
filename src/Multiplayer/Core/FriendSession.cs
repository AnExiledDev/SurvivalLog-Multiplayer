using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>What the friend's side needs from the friend's game.</summary>
public interface IFriendGame
{
    /// <summary>Loads the host's save and makes <paramref name="body"/> the player. Call <see cref="FriendSession.Loaded"/> once it is in.</summary>
    void Load(byte[] save, long body);
}

public enum FriendState
{
    /// <summary>Hello sent, waiting for the host's answer.</summary>
    Asking,

    /// <summary>Let in, and the save is arriving.</summary>
    Receiving,

    /// <summary>The whole save arrived and the game is loading it.</summary>
    Loading,

    Playing,

    /// <summary>Over: <see cref="FriendSession.Ended"/> says why.</summary>
    Ended,
}

public enum EndReason
{
    /// <summary>The host turned the friend away; <see cref="FriendSession.Refusal"/> says why.</summary>
    Refused,

    /// <summary>The host's welcome gave a save size no real save could have.</summary>
    BrokenWelcome,

    /// <summary>The save arrived wrong: a piece out of place, too much of it, or a hash that doesn't match.</summary>
    BrokenSave,

    HostLeft,
    HostSilent,
    Quit,

    /// <summary>The host is loading a new world (a trip, the way home, or another save), so the friend joins again.</summary>
    HostMoved,

    /// <summary>The host sent the friend away. They can join again.</summary>
    Kicked,
}

/// <summary>
/// A friend's side of the connection: asking to join, putting the host's save back together, handing it to the game,
/// then passing what the host sends to <see cref="World"/>. Times are in seconds on this machine's clock.
/// </summary>
public sealed class FriendSession
{
    /// <summary>How often a friend pings the host. It is how both sides know the other is still there, so it runs on a clock.</summary>
    public const double PingSeconds = 1;

    /// <summary>When the host is quiet this long, it is gone. The host answers every ping, so a working host is never this quiet.</summary>
    public const double SilentSeconds = HostSession.SilentSeconds;

    private readonly ILink _link;
    private readonly IFriendGame _game;
    private readonly ulong _host;
    private readonly Action<string> _log;
    private readonly Failures _failures;
    private SaveAssembly? _save;
    private double _lastHeard;
    private double _lastPing;
    private bool _toldShowing;

    /// <summary>
    /// Asks <paramref name="host"/> to join, with <paramref name="hello"/>. The <paramref name="details"/> (the password
    /// and this copy's mods) go just before it.
    /// </summary>
    /// <param name="shownTakes">The takes this game already showed. Defaults to the one the whole game shares.</param>
    public FriendSession(ILink link, IFriendGame game, ulong host, Hello hello, double now, Action<string>? log = null, JoinDetails? details = null, ShownTakes? shownTakes = null)
    {
        _link = link;
        _game = game;
        _host = host;
        _log = log ?? (_ => { });
        _failures = new Failures(_log);
        _lastHeard = now;
        _lastPing = now;
        World = new FriendWorld(shownTakes ?? ShownTakes.InThisGame, TellTakesSeen);

        if (details is not null) _link.Send(host, Protocol.Encode(details), isReliable: true);

        _link.Send(host, Protocol.Encode(hello), isReliable: true);
    }

    public FriendState State { get; private set; } = FriendState.Asking;

    public EndReason? Ended { get; private set; }

    /// <summary>The host's refusal, when it turned the friend away.</summary>
    public Refuse? Refusal { get; private set; }

    /// <summary>The friend's character in the host's world, once let in.</summary>
    public long? Body { get; private set; }

    /// <summary>How much of the save has arrived, from 0 to 1.</summary>
    public float SaveProgress => _save?.Part ?? 0;

    /// <summary>How long the last ping took to come back, or null before one did.</summary>
    public double? RoundTripSeconds { get; private set; }

    public FriendWorld World { get; }

    /// <summary>True while the host says it shares its screens.</summary>
    public bool HostSharesScreens { get; private set; }

    /// <summary>
    /// How many times the host said it started sharing its screens. Its answers from before a start are gone on the host,
    /// so a copy that heard off and on in one frame asks its questions again when this changes.
    /// </summary>
    public int SharingStarts { get; private set; }

    /// <summary>The mods the host has, or null when the host didn't say. It says as soon as it answers.</summary>
    public IReadOnlyList<ModEntry>? HostModList { get; private set; }

    /// <summary>Who is in the host's game, host first, or null until the host says.</summary>
    public IReadOnlyList<RosterEntry>? Roster { get; private set; }

    public void Heard(ulong player, byte[] bytes, double now)
    {
        // A message that breaks something here is dropped on its own, so the ones after it and the rest of the frame still run.
        try
        {
            Handle(player, bytes, now);
        }
        catch (Exception ex)
        {
            _failures.Note("handle a message from the host", ex);
        }
    }

    private void Handle(ulong player, byte[] bytes, double now)
    {
        if (player != _host || State == FriendState.Ended) return;

        var decoded = Protocol.Decode(bytes);

        if (decoded is Unreadable unreadable)
        {
            _log($"Dropped a message from the host that can't be read: {unreadable.Why}");
            return;
        }

        _lastHeard = now;

        switch (((Readable)decoded).Message)
        {
            case Welcome welcome when State == FriendState.Asking:
                Begin(welcome);
                break;
            case Refuse refuse when State == FriendState.Asking:
                Refusal = refuse;
                End(EndReason.Refused);
                break;
            case SaveChunk chunk when State == FriendState.Receiving:
                Take(chunk);
                break;
            // What happened while the save loads is already out of date by the time it is in, so it is skipped.
            case Poses poses when State == FriendState.Playing:
                World.Heard(poses, now);
                break;
            case Shows shows when State == FriendState.Playing:
                World.Heard(shows, now);
                break;
            case TimeOfDay time when State == FriendState.Playing:
                World.Heard(time);
                break;
            case Zombies zombies when State == FriendState.Playing:
                World.Heard(zombies);
                break;
            case Speed speed when State == FriendState.Playing:
                World.Heard(speed);
                break;
            case DailyLog log when State == FriendState.Playing:
                World.Heard(log);
                break;
            case DailyLogClosed when State == FriendState.Playing:
                World.DailyLogClosed();
                break;
            case Notice notice when State == FriendState.Playing:
                World.Heard(notice);
                break;
            case BusEvents events when State == FriendState.Playing:
                World.Heard(events);
                break;
            case BusReply reply when State == FriendState.Playing:
                World.Heard(reply);
                break;
            case BusAnswer answer when State == FriendState.Playing:
                World.Heard(answer);
                break;
            // The host says this as soon as the save is sent, which can be before it finished loading here.
            case ScreenSharing sharing when State is FriendState.Loading or FriendState.Playing:
                HostSharesScreens = sharing.IsOn;

                if (sharing.IsOn) SharingStarts++;

                break;
            // A friend's bars show only their character's needs.
            case Needs needs when State == FriendState.Playing && needs.Agent == Body:
                World.Heard(needs);
                break;
            // Characters can come while the save still loads: the game makes them once the world is ready.
            case AgentBytes agent when State is FriendState.Loading or FriendState.Playing:
                World.Heard(agent);
                break;
            // The same goes for what the host's world made or took away after the save was made.
            case AgentMade made when State is FriendState.Loading or FriendState.Playing:
                World.Heard(made);
                break;
            case AgentGone gone when State is FriendState.Loading or FriendState.Playing:
                World.Heard(gone);
                break;
            case SystemSwitched switched when State is FriendState.Loading or FriendState.Playing:
                World.Heard(switched);
                break;
            case GroundItems ground when State is FriendState.Loading or FriendState.Playing:
                World.Heard(ground);
                break;
            case FurnitureMoved moved when State is FriendState.Loading or FriendState.Playing:
                World.Heard(moved);
                break;
            case TagsAdded added when State is FriendState.Loading or FriendState.Playing:
                World.Heard(added);
                break;
            // The host's mods can send as soon as the save is out. They are kept until the world is in, so none is lost.
            case ModMessage mod when State is FriendState.Loading or FriendState.Playing:
                World.Heard(mod);
                break;
            // What the host took from this friend's bag while they were away. Kept until the world is in.
            case ItemsTaken taken when State is FriendState.Loading or FriendState.Playing:
                World.Heard(taken);
                break;
            case HostMods mods:
                HostModList = mods.Mods;
                break;
            case Roster roster when State is FriendState.Loading or FriendState.Playing:
                Roster = roster.Players;
                break;
            case Ping ping:
                _link.Send(_host, Protocol.Encode(new Pong(ping.Stamp)), isReliable: false);
                break;
            case Pong pong:
                RoundTripSeconds = Pings.Since(pong.Stamp, now);
                break;
            case Kick:
                End(EndReason.Kicked);
                break;
            case Bye:
                End(EndReason.HostLeft);
                break;
            case Moving:
                End(EndReason.HostMoved);
                break;
            case Dropped:
                // The link broke one way: the host stopped hearing us. Ending as if the host went quiet lets us rejoin.
                End(EndReason.HostSilent);
                break;
        }
    }

    /// <summary>
    /// Pings the host, and ends the session when the host went silent. Call it once a frame, after every message that
    /// arrived that frame went to <see cref="Heard"/>, so a long frame (like the one loading the save) doesn't make
    /// the host look silent.
    /// </summary>
    public void Tick(double now)
    {
        if (State == FriendState.Ended) return;

        if (now - _lastHeard > SilentSeconds)
        {
            End(EndReason.HostSilent);
            return;
        }

        if (now - _lastPing < PingSeconds) return;

        _lastPing = now;

        _link.Send(_host, Protocol.Encode(new Ping(Pings.Stamp(now))), isReliable: false);
    }

    /// <summary>The game finished loading the host's save.</summary>
    public void Loaded()
    {
        if (State == FriendState.Loading) State = FriendState.Playing;
    }

    /// <summary>Sends the host the orders the friend gave their character. Orders given before the world is ready are dropped.</summary>
    public void SendOrders(IReadOnlyList<Order> steps)
    {
        if (State != FriendState.Playing || steps.Count == 0) return;

        _link.Send(_host, Protocol.Encode(new Orders(steps)), isReliable: true);
    }

    /// <summary>Sends the host what the friend's screens told the game. Calls made before the world is ready are dropped.</summary>
    public void SendCalls(IReadOnlyList<BusCall> calls)
    {
        if (State != FriendState.Playing || calls.Count == 0) return;

        _link.Send(_host, Protocol.Encode(new BusCalls(calls)), isReliable: true);
    }

    /// <summary>Sends questions the screens asked for the first time, for the host's game to answer.</summary>
    public void SendQuestions(IReadOnlyList<BusCall> questions)
    {
        if (State != FriendState.Playing || questions.Count == 0) return;

        _link.Send(_host, Protocol.Encode(new BusQuestions(questions)), isReliable: true);
    }

    /// <summary>
    /// Tells the host whether this copy shows the host's screens, when that changed. Only while playing, so the host
    /// hears it before any call the screens make.
    /// </summary>
    public void ShowScreens(bool isShowing)
    {
        if (State != FriendState.Playing || isShowing == _toldShowing) return;

        _toldShowing = isShowing;
        _link.Send(_host, Protocol.Encode(new ScreenSharing(isShowing)), isReliable: true);
    }

    /// <summary>
    /// Sends the host's copy of a mod a message from this copy. False before the world is ready, and for a body bigger
    /// than <see cref="ModMessage.MostBodyBytes"/> or a channel longer than <see cref="ModMessage.MostChannelChars"/>.
    /// </summary>
    public bool SendMod(string channel, byte[] body)
    {
        if (State != FriendState.Playing || !ModLimits.Fits(channel, body.Length)) return false;

        _link.Send(_host, Protocol.Encode(new ModMessage(channel, body)), isReliable: true);

        return true;
    }

    /// <summary>Asks the host to press a speed button for the friend. Asking before the world is ready does nothing.</summary>
    public void SendSpeedRequest(int level)
    {
        if (State != FriendState.Playing) return;

        _link.Send(_host, Protocol.Encode(new SpeedRequest(level)), isReliable: true);
    }

    /// <summary>Tells the host the look the friend picked. Picking before the world is ready sends nothing.</summary>
    public void SendSkin(int skin)
    {
        if (State != FriendState.Playing) return;

        _link.Send(_host, Protocol.Encode(new SkinPick(skin)), isReliable: true);
    }

    /// <summary>Tells the host this copy has these notes of takes, so it stops keeping them for the next join.</summary>
    private void TellTakesSeen(IReadOnlyList<long> notes)
    {
        if (State == FriendState.Ended || notes.Count == 0) return;

        _link.Send(_host, Protocol.Encode(new TakenSeen(notes)), isReliable: true);
    }

    public void Quit()
    {
        if (State == FriendState.Ended) return;

        _link.Send(_host, Protocol.Encode(new Bye()), isReliable: true);
        End(EndReason.Quit);
    }

    private void Begin(Welcome welcome)
    {
        _save = SaveAssembly.For(welcome);

        if (_save is null)
        {
            _log($"The host announced a save of {welcome.SaveLength} bytes, which can't be right");
            End(EndReason.BrokenWelcome);
            return;
        }

        Body = welcome.YourBody;
        State = FriendState.Receiving;
    }

    private void Take(SaveChunk chunk)
    {
        var result = _save!.Add(chunk);

        if (result == ChunkResult.Added) return;

        if (result != ChunkResult.Complete)
        {
            _log($"The save arrived wrong ({result}) after {_save.Received} of {_save.Length} bytes");
            End(EndReason.BrokenSave);
            return;
        }

        // Set before telling the game, since a game that loads at once calls Loaded straight away.
        State = FriendState.Loading;

        _game.Load(_save.Save!, Body!.Value);
    }

    private void End(EndReason reason)
    {
        State = FriendState.Ended;
        Ended = reason;

        _log($"Session ended: {reason}");
    }
}
