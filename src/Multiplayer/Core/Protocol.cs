using System;
using System.Collections.Generic;

namespace Multiplayer.Core;

/// <summary>What reading a message from another player gave: the message, or why it could not be read.</summary>
public abstract record Decoded;

public sealed record Readable(Message Message) : Decoded;

public sealed record Unreadable(string Why) : Decoded;

/// <summary>
/// Turns messages into bytes and back. A message is one byte for its kind, then its fields. The connection keeps
/// messages apart, so there is no length in front. Hello and Refuse keep their kind numbers and layouts forever.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// The longest message there is. Saves go in 32 KB chunks and the biggest other messages are mod bodies at 64 KB, so
    /// this leaves lots of room, and a longer one is read as unreadable before anything is made from it.
    /// </summary>
    public const int MostBytes = 1024 * 1024;

    private enum Kind : byte
    {
        Hello = 1,
        Welcome = 2,
        Refuse = 3,
        SaveChunk = 4,
        Poses = 10,
        Shows = 11,
        AgentBytes = 12,
        Needs = 13,
        TimeOfDay = 14,
        Zombies = 15,
        Speed = 16,
        DailyLog = 17,
        DailyLogClosed = 18,
        Notice = 19,
        Orders = 21,
        SpeedRequest = 22,
        BusEvents = 23,
        BusCalls = 24,
        BusReply = 25,
        ScreenSharing = 26,
        BusQuestions = 27,
        BusAnswer = 28,
        AgentMade = 29,
        Ping = 30,
        Pong = 31,
        Bye = 32,
        AgentGone = 33,
        SystemSwitched = 34,
        GroundItems = 35,
        Moving = 36,
        ModMessage = 37,
        JoinDetails = 38,
        HostMods = 39,
        Kick = 40,
        ItemsTaken = 41,
        Roster = 42,
        SkinPick = 43,
        FurnitureMoved = 44,
        Dropped = 45,
        TakenSeen = 46,
        TagsAdded = 47,
    }

    private enum ShowKind : byte
    {
        MoveGear = 1,
        TriggerState = 2,
        SetState = 3,
        PlayState = 4,
        RestoreIdle = 5,
        StartAction = 6,
        EndAction = 7,
        BreakAction = 8,
    }

    private enum OrderKind : byte
    {
        QueueAction = 1,
        StartQueued = 2,
        ClearQueued = 3,
        GoToMap = 4,
        PlanMove = 5,
        BuySlots = 6,
        PlanInstall = 7,
    }

    /// <summary>The fewest bytes one agent's pose takes: its id, its map, then the pose.</summary>
    private const int LeastPoseBytes = 2 + Pose.Bytes;

    /// <summary>The fewest bytes one show event takes: its kind and one number.</summary>
    private const int LeastShowBytes = 2;

    /// <summary>The fewest bytes one order takes: its kind alone.</summary>
    private const int LeastOrderBytes = 1;

    /// <summary>The fewest bytes one need takes: three numbers.</summary>
    private const int LeastNeedBytes = 3;

    /// <summary>The fewest bytes one zombie takes: its id, type and map, the pose, then its two health numbers.</summary>
    private const int LeastZombieBytes = 5 + Pose.Bytes;

    private const int LeastIntBytes = 1;

    /// <summary>
    /// The fewest bytes one ground item takes: its id and map, four floats, two flags, its config and count, and the
    /// length of the saved item.
    /// </summary>
    private const int LeastGroundItemBytes = 2 + 4 * 4 + 2 + 2 + 1;

    private const int LeastIdBytes = 1;

    /// <summary>The fewest bytes one bus event takes: its side, key, entity and argument count.</summary>
    private const int LeastBusEventBytes = 4;

    /// <summary>The fewest bytes one bus call takes: its key, entity, listener name and argument count.</summary>
    private const int LeastBusCallBytes = 4;

    /// <summary>The fewest bytes one mod takes: three empty strings.</summary>
    private const int LeastModBytes = 3;

    /// <summary>The fewest bytes one taken item takes: two numbers.</summary>
    private const int LeastTakenBytes = 2;

    /// <summary>The fewest bytes one note of a take takes: its id and an empty item count.</summary>
    private const int LeastNoteBytes = 9;

    /// <summary>The bytes of one note's id.</summary>
    private const int NoteIdBytes = 8;

    /// <summary>The fewest bytes one roster entry takes: a Steam id, an empty name, a flag, three numbers, the no-stats flag and a look.</summary>
    private const int LeastRosterBytes = 8;

    public static byte[] Encode(Message message)
    {
        var wire = new WireWriter();

        switch (message)
        {
            case Hello hello:
                wire.Byte((byte)Kind.Hello);
                wire.String(hello.ModVersion);
                wire.String(hello.GameBuild);
                wire.String(hello.Name);
                break;

            case Welcome welcome:
                wire.Byte((byte)Kind.Welcome);
                wire.VarInt(welcome.YourBody);
                wire.VarInt(welcome.SaveLength);
                wire.ULong(welcome.SaveHash);
                break;

            case Refuse refuse:
                wire.Byte((byte)Kind.Refuse);
                wire.Byte((byte)refuse.Reason);
                wire.String(refuse.HostHas);
                break;

            case SaveChunk chunk:
                wire.Byte((byte)Kind.SaveChunk);
                wire.VarInt(chunk.Offset);
                wire.Bytes(chunk.Bytes);
                break;

            case Poses poses:
                wire.Byte((byte)Kind.Poses);
                wire.VarInt(poses.HostMs);
                WritePoses(wire, poses.Agents);
                break;

            case Shows shows:
                wire.Byte((byte)Kind.Shows);
                wire.VarInt(shows.HostMs);
                WriteShows(wire, shows.Events);
                break;

            case AgentBytes agent:
                wire.Byte((byte)Kind.AgentBytes);
                wire.VarInt(agent.Agent);
                wire.Bytes(agent.Save);
                break;

            case AgentMade made:
                wire.Byte((byte)Kind.AgentMade);
                wire.VarInt(made.Agent);
                wire.Byte((byte)made.Kind);
                wire.Bytes(made.Save);
                break;

            case AgentGone gone:
                wire.Byte((byte)Kind.AgentGone);
                wire.VarInt(gone.Agent);
                break;

            case SystemSwitched switched:
                wire.Byte((byte)Kind.SystemSwitched);
                wire.VarInt(switched.System);
                wire.Bool(switched.IsOpen);
                break;

            case FurnitureMoved moved:
                wire.Byte((byte)Kind.FurnitureMoved);
                wire.VarInt(moved.Agent);
                wire.String(moved.Node);
                moved.Place.Write(wire);
                break;

            case GroundItems ground:
                wire.Byte((byte)Kind.GroundItems);
                WriteGround(wire, ground);
                break;

            case Needs needs:
                wire.Byte((byte)Kind.Needs);
                wire.VarInt(needs.Agent);
                WriteNeeds(wire, needs.Values);
                break;

            case TimeOfDay time:
                wire.Byte((byte)Kind.TimeOfDay);
                wire.VarInt(time.Day);
                wire.VarInt(time.Second);
                wire.VarInt(time.Weather);
                wire.Bool(time.Countdown != null);

                if (time.Countdown is { } countdown)
                {
                    wire.Float(countdown.Remain);
                    wire.Float(countdown.Total);
                }

                break;

            case Zombies zombies:
                wire.Byte((byte)Kind.Zombies);
                WriteZombies(wire, zombies.Alive);
                break;

            case Orders orders:
                wire.Byte((byte)Kind.Orders);
                WriteOrders(wire, orders.Steps);
                break;

            case Ping ping:
                wire.Byte((byte)Kind.Ping);
                wire.VarUInt(ping.Stamp);
                break;

            case Pong pong:
                wire.Byte((byte)Kind.Pong);
                wire.VarUInt(pong.Stamp);
                break;

            case Bye:
                wire.Byte((byte)Kind.Bye);
                break;

            case Dropped:
                wire.Byte((byte)Kind.Dropped);
                break;

            case Moving:
                wire.Byte((byte)Kind.Moving);
                break;

            case Speed speed:
                wire.Byte((byte)Kind.Speed);
                wire.VarInt(speed.Now.Level);
                wire.Float(speed.Now.Scale);
                wire.Bool(speed.Now.IsWorldPaused);
                wire.Bool(speed.FriendsMayChange);
                break;

            case SkinPick pick:
                wire.Byte((byte)Kind.SkinPick);
                wire.VarInt(pick.Skin);
                break;

            case SpeedRequest request:
                wire.Byte((byte)Kind.SpeedRequest);
                wire.VarInt(request.Level);
                break;

            case DailyLog log:
                wire.Byte((byte)Kind.DailyLog);
                WriteDailyLog(wire, log);
                break;

            case DailyLogClosed:
                wire.Byte((byte)Kind.DailyLogClosed);
                break;

            case Notice notice:
                wire.Byte((byte)Kind.Notice);
                wire.Byte((byte)notice.Kind);
                break;

            case ModMessage mod:
                wire.Byte((byte)Kind.ModMessage);
                wire.String(mod.Channel);
                wire.Bytes(mod.Body);
                break;

            case BusEvents events:
                wire.Byte((byte)Kind.BusEvents);
                WriteBusEvents(wire, events.Events);
                break;

            case BusCalls calls:
                wire.Byte((byte)Kind.BusCalls);
                WriteBusCalls(wire, calls.Calls);
                break;

            case BusReply reply:
                wire.Byte((byte)Kind.BusReply);
                wire.VarInt(reply.Token);
                BusWire.WriteArgs(wire, reply.Args);
                break;

            case ScreenSharing sharing:
                wire.Byte((byte)Kind.ScreenSharing);
                wire.Bool(sharing.IsOn);
                break;

            case BusQuestions questions:
                wire.Byte((byte)Kind.BusQuestions);
                WriteBusCalls(wire, questions.Questions);
                break;

            case BusAnswer answer:
                wire.Byte((byte)Kind.BusAnswer);
                WriteBusCall(wire, answer.Question);
                BusWire.WriteArgs(wire, answer.Answer);
                break;

            case JoinDetails details:
                wire.Byte((byte)Kind.JoinDetails);
                wire.String(details.Password);
                WriteMods(wire, details.Mods);
                break;

            case HostMods mods:
                wire.Byte((byte)Kind.HostMods);
                WriteMods(wire, mods.Mods);
                break;

            case Kick:
                wire.Byte((byte)Kind.Kick);
                break;

            case ItemsTaken taken:
                wire.Byte((byte)Kind.ItemsTaken);
                WriteNotes(wire, taken.Notes);
                break;

            case TakenSeen seen:
                wire.Byte((byte)Kind.TakenSeen);
                wire.VarUInt((ulong)seen.Notes.Count);

                foreach (var id in seen.Notes) wire.ULong((ulong)id);

                break;

            case Roster roster:
                wire.Byte((byte)Kind.Roster);
                WriteRoster(wire, roster.Players);
                break;

            case TagsAdded added:
                wire.Byte((byte)Kind.TagsAdded);
                WriteStrings(wire, added.Tags);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(message), message.GetType().Name, "no layout for this message");
        }

        return wire.ToArray();
    }

    public static Decoded Decode(byte[] data)
    {
        if (data.Length > MostBytes) return new Unreadable($"{data.Length} bytes is longer than any message");

        try
        {
            var wire = new WireReader(data);
            var message = ReadMessage(wire);

            if (!wire.IsAtEnd) return new Unreadable($"{wire.Left} bytes left over after a {message.GetType().Name}");

            return new Readable(message);
        }
        catch (WireException broken)
        {
            return new Unreadable(broken.Message);
        }
    }

    private static Message ReadMessage(WireReader wire)
    {
        var kind = (Kind)wire.Byte();

        return kind switch
        {
            Kind.Hello => new Hello(wire.String(), wire.String(), wire.String(Hello.MostNameChars)),
            Kind.Welcome => new Welcome(wire.VarInt(), wire.Int(), wire.ULong()),
            Kind.Refuse => new Refuse(ReadReason(wire), wire.String()),
            Kind.SaveChunk => new SaveChunk(wire.Int(), wire.Bytes()),
            Kind.Poses => new Poses(wire.Int(), ReadPoses(wire)),
            Kind.Shows => new Shows(wire.Int(), ReadShows(wire)),
            Kind.AgentBytes => new AgentBytes(wire.VarInt(), wire.Bytes()),
            Kind.AgentMade => new AgentMade(wire.VarInt(), ReadMadeKind(wire), wire.Bytes()),
            Kind.AgentGone => new AgentGone(wire.VarInt()),
            Kind.SystemSwitched => new SystemSwitched(wire.Int(), wire.Bool()),
            Kind.FurnitureMoved => new FurnitureMoved(wire.VarInt(), wire.String(FurnitureMoved.MostNodeChars), Pose.Read(wire)),
            Kind.GroundItems => ReadGround(wire),
            Kind.Needs => new Needs(wire.VarInt(), ReadNeeds(wire)),
            Kind.TimeOfDay => ReadTime(wire),
            Kind.Zombies => new Zombies(ReadZombies(wire)),
            Kind.Orders => new Orders(ReadOrders(wire)),
            Kind.Ping => new Ping(wire.UInt()),
            Kind.Pong => new Pong(wire.UInt()),
            Kind.Bye => new Bye(),
            Kind.Moving => new Moving(),
            Kind.Dropped => new Dropped(),
            Kind.Speed => new Speed(new GameSpeed(wire.Int(), wire.Float(), wire.Bool()), wire.Bool()),
            Kind.SpeedRequest => new SpeedRequest(wire.Int()),
            Kind.SkinPick => new SkinPick(wire.Int()),
            Kind.DailyLog => ReadDailyLog(wire),
            Kind.DailyLogClosed => new DailyLogClosed(),
            Kind.Notice => new Notice(ReadNoticeKind(wire)),
            Kind.ModMessage => new ModMessage(wire.String(ModMessage.MostChannelChars), wire.Bytes(ModMessage.MostBodyBytes)),
            Kind.BusEvents => new BusEvents(ReadBusEvents(wire)),
            Kind.BusCalls => new BusCalls(ReadBusCalls(wire)),
            Kind.BusReply => new BusReply(wire.Int(), BusWire.ReadArgs(wire)),
            Kind.ScreenSharing => new ScreenSharing(wire.Bool()),
            Kind.BusQuestions => new BusQuestions(ReadBusCalls(wire)),
            Kind.BusAnswer => new BusAnswer(ReadBusCall(wire), BusWire.ReadArgs(wire)),
            Kind.JoinDetails => new JoinDetails(wire.String(JoinDetails.MostPasswordChars), ReadMods(wire)),
            Kind.HostMods => new HostMods(ReadMods(wire)),
            Kind.Kick => new Kick(),
            Kind.ItemsTaken => new ItemsTaken(ReadNotes(wire)),
            Kind.TakenSeen => new TakenSeen(ReadNoteIds(wire)),
            Kind.Roster => new Roster(ReadRoster(wire)),
            Kind.TagsAdded => new TagsAdded(ReadStrings(wire, TagsAdded.MostTags, TagsAdded.MostTagChars)),
            _ => throw new WireException($"message kind {(byte)kind} is not one this version knows"),
        };
    }

    private static RefuseReason ReadReason(WireReader wire)
    {
        var reason = (RefuseReason)wire.Byte();

        if (!Enum.IsDefined(reason)) throw new WireException($"refuse reason {(byte)reason} is not one this version knows");

        return reason;
    }

    private static NoticeKind ReadNoticeKind(WireReader wire)
    {
        var kind = (NoticeKind)wire.Byte();

        if (!Enum.IsDefined(kind)) throw new WireException($"notice kind {(byte)kind} is not one this version knows");

        return kind;
    }

    private static MadeKind ReadMadeKind(WireReader wire)
    {
        var kind = (MadeKind)wire.Byte();

        if (!Enum.IsDefined(kind)) throw new WireException($"made kind {(byte)kind} is not one this version knows");

        return kind;
    }

    private static void WriteMods(WireWriter wire, IReadOnlyList<ModEntry> mods)
    {
        wire.VarUInt((ulong)mods.Count);

        foreach (var mod in mods)
        {
            wire.String(mod.Id);
            wire.String(mod.Name);
            wire.String(mod.Version);
        }
    }

    private static List<ModEntry> ReadMods(WireReader wire)
    {
        var count = wire.Items(LeastModBytes, JoinDetails.MostMods);
        var mods = new List<ModEntry>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) mods.Add(new ModEntry(wire.String(ModEntry.MostIdChars), wire.String(), wire.String(ModEntry.MostIdChars)));

        return mods;
    }

    private static void WriteNotes(WireWriter wire, IReadOnlyList<TakenNote> notes)
    {
        wire.VarUInt((ulong)notes.Count);

        foreach (var note in notes)
        {
            wire.ULong((ulong)note.Id);
            WriteTaken(wire, note.Items);
        }
    }

    private static List<TakenNote> ReadNotes(WireReader wire)
    {
        var count = wire.Items(LeastNoteBytes);
        var notes = new List<TakenNote>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) notes.Add(new TakenNote((long)wire.ULong(), ReadTaken(wire)));

        return notes;
    }

    private static List<long> ReadNoteIds(WireReader wire)
    {
        var count = wire.Items(NoteIdBytes);
        var ids = new List<long>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) ids.Add((long)wire.ULong());

        return ids;
    }

    private static void WriteTaken(WireWriter wire, IReadOnlyList<TakenItem> items)
    {
        wire.VarUInt((ulong)items.Count);

        foreach (var item in items)
        {
            wire.VarInt(item.Config);
            wire.VarInt(item.Count);
        }
    }

    private static List<TakenItem> ReadTaken(WireReader wire)
    {
        var count = wire.Items(LeastTakenBytes);
        var items = new List<TakenItem>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) items.Add(new TakenItem(wire.Int(), wire.Int()));

        return items;
    }

    private static void WriteRoster(WireWriter wire, IReadOnlyList<RosterEntry> players)
    {
        wire.VarUInt((ulong)players.Count);

        foreach (var player in players)
        {
            wire.VarUInt(player.Player);
            wire.String(player.Name);
            wire.Bool(player.IsHost);
            wire.VarInt(player.PingMs);
            wire.VarInt(player.Map);
            wire.VarInt(player.Body);
            WriteStats(wire, player.Stats);
            wire.VarInt(player.Skin);
        }
    }

    private static void WriteStats(WireWriter wire, PlayerStats? stats)
    {
        wire.Bool(stats is not null);

        if (stats is null) return;

        foreach (var bar in new[] { stats.Satiety, stats.Morale, stats.Stamina, stats.Vitality })
        {
            wire.VarInt(bar.Now);
            wire.VarInt(bar.Max);
        }

        wire.VarInt(stats.BagItems);
    }

    private static List<RosterEntry> ReadRoster(WireReader wire)
    {
        var count = wire.Items(LeastRosterBytes);
        var players = new List<RosterEntry>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) players.Add(new RosterEntry(wire.VarUInt(), wire.String(), wire.Bool(), wire.Int(), wire.Int(), wire.VarInt(), ReadStats(wire), wire.Int()));

        return players;
    }

    private static PlayerStats? ReadStats(WireReader wire)
    {
        if (!wire.Bool()) return null;

        StatBar Bar() => new(wire.Int(), wire.Int());

        return new PlayerStats(Bar(), Bar(), Bar(), Bar(), wire.Int());
    }

    private static void WriteDailyLog(WireWriter wire, DailyLog log)
    {
        wire.VarInt(log.Day);
        wire.VarInt(log.HistoryMaxDay);
        wire.VarInt(log.MoraleBeforeConvert);
        wire.VarInt(log.MaxMorale);
        wire.VarInt(log.DailyPoints);
        wire.String(log.Description);
        WriteInts(wire, log.Points);
        wire.VarInt(log.WishesDone);
        WriteInts(wire, log.SurvivalPlans);
        wire.String(log.CampContributors);
        wire.String(log.AllyContributors);
    }

    private static DailyLog ReadDailyLog(WireReader wire) => new(
        wire.Int(), wire.Int(), wire.Int(), wire.Int(), wire.Int(), wire.String(), ReadInts(wire), wire.Int(), ReadInts(wire), wire.String(), wire.String());

    private static void WriteInts(WireWriter wire, IReadOnlyList<int> values)
    {
        wire.VarUInt((ulong)values.Count);

        foreach (var value in values) wire.VarInt(value);
    }

    private static List<int> ReadInts(WireReader wire)
    {
        var count = wire.Items(LeastIntBytes);
        var values = new List<int>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) values.Add(wire.Int());

        return values;
    }

    private static void WritePoses(WireWriter wire, IReadOnlyList<AgentPose> agents)
    {
        wire.VarUInt((ulong)agents.Count);

        foreach (var agent in agents)
        {
            wire.VarInt(agent.Agent);
            wire.VarInt(agent.Map);
            agent.Pose.Write(wire);
        }
    }

    private static List<AgentPose> ReadPoses(WireReader wire)
    {
        var count = wire.Items(LeastPoseBytes);
        var agents = new List<AgentPose>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) agents.Add(new AgentPose(wire.VarInt(), wire.Int(), Pose.Read(wire)));

        return agents;
    }

    private static void WriteNeeds(WireWriter wire, IReadOnlyList<Need> values)
    {
        wire.VarUInt((ulong)values.Count);

        foreach (var need in values)
        {
            wire.VarInt(need.Attr);
            wire.VarInt(need.Base);
            wire.VarInt(need.Bonus);
        }
    }

    private static List<Need> ReadNeeds(WireReader wire)
    {
        var count = wire.Items(LeastNeedBytes);
        var values = new List<Need>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) values.Add(new Need(wire.Int(), wire.Int(), wire.Int()));

        return values;
    }

    private static void WriteGround(WireWriter wire, GroundItems ground)
    {
        wire.Bool(ground.IsAll);
        wire.VarUInt((ulong)ground.Lying.Count);

        foreach (var item in ground.Lying)
        {
            wire.VarInt(item.Drop);
            wire.VarInt(item.Map);
            wire.Float(item.X);
            wire.Float(item.Y);
            wire.Float(item.Z);
            wire.Float(item.Turn);
            wire.Bool(item.IsWaveLoot);
            wire.Bool(item.IsNewLoot);
            wire.VarInt(item.Config);
            wire.VarInt(item.Count);
            wire.Bytes(item.Item);
        }

        wire.VarUInt((ulong)ground.Gone.Count);

        foreach (var drop in ground.Gone) wire.VarInt(drop);
    }

    private static TimeOfDay ReadTime(WireReader wire)
    {
        var day = wire.Int();
        var second = wire.Int();
        var weather = wire.Int();

        return new TimeOfDay(day, second, weather, wire.Bool() ? new Countdown(wire.Float(), wire.Float()) : null);
    }

    private static GroundItems ReadGround(WireReader wire)
    {
        var isAll = wire.Bool();
        var count = wire.Items(LeastGroundItemBytes);
        var lying = new List<GroundItem>(WireReader.Presize(count));

        for (var i = 0; i < count; i++)
        {
            lying.Add(new GroundItem(wire.VarInt(), wire.Int(), wire.Float(), wire.Float(), wire.Float(), wire.Float(), wire.Bool(), wire.Bool(),
                wire.Int(), wire.Int(), wire.Bytes()));
        }

        var goneCount = wire.Items(LeastIdBytes);
        var gone = new List<long>(WireReader.Presize(goneCount));

        for (var i = 0; i < goneCount; i++) gone.Add(wire.VarInt());

        return new GroundItems(isAll, lying, gone);
    }

    private static void WriteZombies(WireWriter wire, IReadOnlyList<ZombieSeen> alive)
    {
        wire.VarUInt((ulong)alive.Count);

        foreach (var zombie in alive)
        {
            wire.VarInt(zombie.Agent);
            wire.VarInt(zombie.Type);
            wire.VarInt(zombie.Map);
            zombie.Pose.Write(wire);
            wire.VarInt(zombie.Hp);
            wire.VarInt(zombie.MaxHp);
        }
    }

    private static List<ZombieSeen> ReadZombies(WireReader wire)
    {
        var count = wire.Items(LeastZombieBytes);
        var alive = new List<ZombieSeen>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) alive.Add(new ZombieSeen(wire.VarInt(), wire.Int(), wire.Int(), Pose.Read(wire), wire.Int(), wire.Int()));

        return alive;
    }

    private static void WriteShows(WireWriter wire, IReadOnlyList<ShowEvent> events)
    {
        wire.VarUInt((ulong)events.Count);

        foreach (var shown in events) WriteShow(wire, shown);
    }

    private static void WriteShow(WireWriter wire, ShowEvent shown)
    {
        switch (shown)
        {
            case MoveGear gear:
                wire.Byte((byte)ShowKind.MoveGear);
                wire.VarInt(gear.Agent);
                wire.VarInt(gear.Gear);
                break;

            case TriggerState state:
                wire.Byte((byte)ShowKind.TriggerState);
                wire.VarInt(state.Agent);
                wire.VarInt(state.State);
                break;

            case SetState state:
                wire.Byte((byte)ShowKind.SetState);
                wire.VarInt(state.Agent);
                wire.VarInt(state.State);
                wire.Bool(state.IsOn);
                break;

            case PlayState state:
                wire.Byte((byte)ShowKind.PlayState);
                wire.VarInt(state.Agent);
                wire.String(state.Name);
                break;

            case RestoreIdle idle:
                wire.Byte((byte)ShowKind.RestoreIdle);
                wire.VarInt(idle.Agent);
                break;

            case StartAction start:
                wire.Byte((byte)ShowKind.StartAction);
                wire.VarInt(start.Agent);
                wire.Bool(start.Target.HasValue);

                if (start.Target is { } target) wire.VarInt(target);

                wire.VarInt(start.ConfigId);
                wire.VarInt(start.ActionId);
                start.Spot.Write(wire);
                break;

            case EndAction end:
                wire.Byte((byte)ShowKind.EndAction);
                wire.VarInt(end.ActionId);
                break;

            case BreakAction stop:
                wire.Byte((byte)ShowKind.BreakAction);
                wire.VarInt(stop.Agent);
                wire.String(stop.ConfigName);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(shown), shown.GetType().Name, "no layout for this show event");
        }
    }

    private static List<ShowEvent> ReadShows(WireReader wire)
    {
        var count = wire.Items(LeastShowBytes);
        var events = new List<ShowEvent>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) events.Add(ReadShow(wire));

        return events;
    }

    private static ShowEvent ReadShow(WireReader wire)
    {
        var kind = (ShowKind)wire.Byte();

        return kind switch
        {
            ShowKind.MoveGear => new MoveGear(wire.VarInt(), wire.Int()),
            ShowKind.TriggerState => new TriggerState(wire.VarInt(), wire.Int()),
            ShowKind.SetState => new SetState(wire.VarInt(), wire.Int(), wire.Bool()),
            ShowKind.PlayState => new PlayState(wire.VarInt(), wire.String()),
            ShowKind.RestoreIdle => new RestoreIdle(wire.VarInt()),
            ShowKind.StartAction => new StartAction(wire.VarInt(), wire.Bool() ? wire.VarInt() : null, wire.Int(), wire.VarInt(), Pose.Read(wire)),
            ShowKind.EndAction => new EndAction(wire.VarInt()),
            ShowKind.BreakAction => new BreakAction(wire.VarInt(), wire.String()),
            _ => throw new WireException($"show event kind {(byte)kind} is not one this version knows"),
        };
    }

    private static void WriteBusEvents(WireWriter wire, IReadOnlyList<BusEvent> events)
    {
        wire.VarUInt((ulong)events.Count);

        foreach (var shown in events)
        {
            wire.Byte((byte)shown.Side);
            wire.VarInt(shown.Key);
            wire.VarInt(shown.Entity);
            BusWire.WriteArgs(wire, shown.Args);
        }
    }

    private static IReadOnlyList<BusEvent> ReadBusEvents(WireReader wire)
    {
        var count = wire.Items(LeastBusEventBytes);
        var events = new List<BusEvent>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) events.Add(new BusEvent(ReadBusSide(wire), wire.Int(), wire.VarInt(), BusWire.ReadArgs(wire)));

        return events;
    }

    private static BusSide ReadBusSide(WireReader wire)
    {
        var side = (BusSide)wire.Byte();

        if (!Enum.IsDefined(side)) throw new WireException($"bus side {(byte)side} is not one this version knows");

        return side;
    }

    private static void WriteBusCalls(WireWriter wire, IReadOnlyList<BusCall> calls)
    {
        wire.VarUInt((ulong)calls.Count);

        foreach (var call in calls) WriteBusCall(wire, call);
    }

    private static IReadOnlyList<BusCall> ReadBusCalls(WireReader wire)
    {
        var count = wire.Items(LeastBusCallBytes);
        var calls = new List<BusCall>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) calls.Add(ReadBusCall(wire));

        return calls;
    }

    private static void WriteBusCall(WireWriter wire, BusCall call)
    {
        wire.VarInt(call.Key);
        wire.VarInt(call.Entity);
        wire.String(call.Listener);
        BusWire.WriteArgs(wire, call.Args);
    }

    private static BusCall ReadBusCall(WireReader wire) => new(wire.Int(), wire.VarInt(), wire.String(), BusWire.ReadArgs(wire));

    private static void WriteOrders(WireWriter wire, IReadOnlyList<Order> steps)
    {
        wire.VarUInt((ulong)steps.Count);

        foreach (var step in steps) WriteOrder(wire, step);
    }

    private static void WriteOrder(WireWriter wire, Order step)
    {
        switch (step)
        {
            case QueueAction queue:
                wire.Byte((byte)OrderKind.QueueAction);
                wire.VarInt(queue.ActionId);
                wire.VarInt(queue.Target);
                queue.Spot.Write(wire);
                wire.VarInt(queue.Func);
                wire.VarInt(queue.JumpMap);
                WriteStairs(wire, queue.Stairs);
                wire.VarInt(queue.BagItem);
                break;

            case StartQueued:
                wire.Byte((byte)OrderKind.StartQueued);
                break;

            case ClearQueued:
                wire.Byte((byte)OrderKind.ClearQueued);
                break;

            case GoToMap go:
                wire.Byte((byte)OrderKind.GoToMap);
                wire.VarInt(go.Map);
                wire.VarInt(go.FromMap);
                break;

            case PlanMove move:
                wire.Byte((byte)OrderKind.PlanMove);
                wire.VarInt(move.Furniture);
                wire.String(move.Node);
                wire.Bool(move.IsTurned);
                break;

            case PlanInstall install:
                wire.Byte((byte)OrderKind.PlanInstall);
                wire.VarInt(install.Package);
                wire.String(install.Node);
                wire.Bool(install.IsTurned);
                break;

            case BuySlots buy:
                wire.Byte((byte)OrderKind.BuySlots);
                WriteStrings(wire, buy.Nodes);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(step), step.GetType().Name, "no layout for this order");
        }
    }

    private static void WriteStairs(WireWriter wire, StairPick stairs)
    {
        wire.VarInt(stairs.Furniture);
        wire.Float(stairs.GoalX);
        wire.Float(stairs.GoalY);
        wire.Float(stairs.GoalZ);
        wire.VarInt(stairs.GoalFloor);
    }

    private static StairPick ReadStairs(WireReader wire) => new(wire.Int(), wire.Float(), wire.Float(), wire.Float(), wire.Int());

    private static List<Order> ReadOrders(WireReader wire)
    {
        var count = wire.Items(LeastOrderBytes);
        var steps = new List<Order>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) steps.Add(ReadOrder(wire));

        return steps;
    }

    private static Order ReadOrder(WireReader wire)
    {
        var kind = (OrderKind)wire.Byte();

        return kind switch
        {
            OrderKind.QueueAction => new QueueAction(wire.Int(), wire.VarInt(), Pose.Read(wire), wire.Int(), wire.Int(), ReadStairs(wire), wire.Int()),
            OrderKind.StartQueued => new StartQueued(),
            OrderKind.ClearQueued => new ClearQueued(),
            OrderKind.GoToMap => new GoToMap(wire.Int(), wire.Int()),
            OrderKind.PlanMove => new PlanMove(wire.VarInt(), wire.String(PlanMove.MostNodeChars), wire.Bool()),
            OrderKind.PlanInstall => new PlanInstall(wire.VarInt(), wire.String(PlanMove.MostNodeChars), wire.Bool()),
            OrderKind.BuySlots => new BuySlots(ReadStrings(wire, BuySlots.MostNodes, BuySlots.MostNodeChars)),
            _ => throw new WireException($"order kind {(byte)kind} is not one this version knows"),
        };
    }

    private static void WriteStrings(WireWriter wire, IReadOnlyList<string> strings)
    {
        wire.VarUInt((ulong)strings.Count);

        foreach (var text in strings) wire.String(text);
    }

    /// <summary>Up to <paramref name="most"/> names. Each takes at least one byte on the wire, for its length.</summary>
    private static List<string> ReadStrings(WireReader wire, int most, int mostChars)
    {
        var count = wire.Items(1, most);
        var strings = new List<string>(WireReader.Presize(count));

        for (var i = 0; i < count; i++) strings.Add(wire.String(mostChars));

        return strings;
    }
}
