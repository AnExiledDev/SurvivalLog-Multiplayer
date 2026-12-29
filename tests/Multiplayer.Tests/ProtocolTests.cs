using Multiplayer.Core;
using Xunit;

namespace Multiplayer.Tests;

public class ProtocolTests
{
    private static readonly Pose Turned = new(12.5f, -0.75f, 300f, 0f, 0.7071068f, 0f, 0.7071068f);

    private static readonly ShowEvent[] EveryShow =
    {
        new MoveGear(7, 2),
        new TriggerState(7, -3),
        new SetState(8, 4, true),
        new SetState(8, 4, false),
        new PlayState(9, "Sit_Idle 坐"),
        new RestoreIdle(9),
        new StartAction(7, 3_000_000_000_001L, 1205, 88, Turned),
        new StartAction(7, null, 1205, 89, Pose.Origin),
        new EndAction(88),
        new BreakAction(7, "Chop_Tree"),
    };

    private static readonly Message[] EveryMessage =
    {
        new Hello("0.1.0", "1.1.21271", "Ann 安"),
        new Welcome(3_000_000_000_001L, 412_345, 0xFEDC_BA98_7654_3210UL),
        new Refuse(RefuseReason.DifferentModVersion, "0.2.0"),
        new Refuse(RefuseReason.DifferentGameBuild, "1.1.30000"),
        new Refuse(RefuseReason.Full, ""),
        new SaveChunk(65_536, new byte[] { 0, 255, 17 }),
        new Poses(123_456, new[] { new AgentPose(7, 1, Turned), new AgentPose(-2, 0, Pose.Origin) }),
        new Poses(0, Array.Empty<AgentPose>()),
        new Shows(2_000_000_000, EveryShow),
        new AgentBytes(7, new byte[] { 1, 2, 3, 4 }),
        new AgentMade(3_000_000_000_001L, MadeKind.Furniture, new byte[] { 9, 0, 255 }),
        new AgentMade(-4, MadeKind.Package, Array.Empty<byte>()),
        new AgentMade(12, MadeKind.Robot, new byte[] { 1 }),
        new AgentGone(3_000_000_000_001L),
        new SystemSwitched(7, true),
        new SystemSwitched(-1, false),
        new FurnitureMoved(3_000_000_000_001L, "Building_Floor2_07 二", Turned),
        new FurnitureMoved(-4, "", Pose.Origin),
        new TagsAdded(new[] { "TAG_TOWER_SLOT_Tower_R1_03", "TAG_TOWER_RING_2" }),
        new TagsAdded(Array.Empty<string>()),
        new GroundItems(true,
            new[]
            {
                new GroundItem(3_000_000_000_001L, 102, 12.5f, -0.75f, 300f, 271.5f, false, true, 1001, 3, new byte[] { 1, 2, 3, 0, 255 }),
                new GroundItem(8, 1, 0f, 0f, 0f, 0f, true, false, 2205, 1, Array.Empty<byte>()),
            },
            Array.Empty<long>()),
        new GroundItems(false, Array.Empty<GroundItem>(), new[] { 3_000_000_000_002L, 9L }),
        new Needs(3_000_000_000_001L, new[] { new Need(1, 87_500, -1_200), new Need(104, 100_000, 25_000), new Need(5, 0, 0) }),
        new Needs(7, Array.Empty<Need>()),
        new TimeOfDay(51, 86_399, 17),
        new TimeOfDay(0, 0, 0),
        new TimeOfDay(0, 0, 4, new Countdown(1_250.5f, 7_200f)),
        new Zombies(new[] { new ZombieSeen(3_000_000_000_001L, 9002, 1, Turned, 140, 200), new ZombieSeen(8, 9001, 102, Pose.Origin, 0, 1) }),
        new Zombies(Array.Empty<ZombieSeen>()),
        new BusEvents(new[]
        {
            new BusEvent(BusSide.Screen, 3002, 0, BusTests.EveryValue),
            new BusEvent(BusSide.Show, 20003, 3_000_000_000_001L, Array.Empty<BusValue>()),
        }),
        new BusEvents(Array.Empty<BusEvent>()),
        new BusCalls(new[] { new BusCall(24013, 0, "GameCore.HotUpdate.Battle.Logic.HandMadeManager::OnBatchCollect", new BusValue[] { new IntValue(-7), new CallbackValue(3) }) }),
        new BusReply(3, new BusValue[] { new IntValue(1), new TextValue("好") }),
        new ScreenSharing(true),
        new ScreenSharing(false),
        new BusQuestions(new[] { new BusCall(3059, 0, "GameCore.HotUpdate.Battle.Logic.QuickStore::OnQuery", new BusValue[] { new CallbackValue(0) }) }),
        new BusQuestions(Array.Empty<BusCall>()),
        new BusAnswer(new BusCall(1094, 4_294_967_310, "Robots::OnQueryPanel", new BusValue[] { new IntValue(12), new CallbackValue(0) }), BusTests.EveryValue),
        new Orders(new Order[] { new ClearQueued(), new QueueAction(1, -1, Turned), new QueueAction(40, 3000000000001, Pose.Origin), new QueueAction(7, 12884947300, Turned, 3, 105), new QueueAction(54, -1, Pose.Origin, 0, 0, new StairPick(4012, 1.5f, -3f, 22.25f, 102)), new StartQueued(), new GoToMap(102, 101), new PlanMove(3000000000001, "Building_Floor2_07 二", false), new PlanMove(3000000000001, "Tower_R1_04", true), new PlanInstall(8589934599, "Tower_R1_05", true), new PlanInstall(8589934599, "Building_Floor2_08", false), new QueueAction(33, 0, Pose.Origin, BagItem: 20014), new BuySlots(new[] { "Tower_R1_03", "Tower_R2_11" }) }),
        new Orders(Array.Empty<Order>()),
        new Refuse(RefuseReason.NoCharacter, ""),
        new Refuse(RefuseReason.NoSave, ""),
        new Ping(uint.MaxValue),
        new Pong(42),
        new Bye(),
        new Moving(),
        new Dropped(),
        new Speed(new GameSpeed(3, 2.5f, false), true),
        new Speed(new GameSpeed(GameSpeed.Paused, 0.0001f, true), false),
        new SpeedRequest(GameSpeed.Normal),
        new DailyLog(12, 14, -3, 100, 2_500, "Day 12 日志", new[] { 40, -5, 0, 1_000 }, 2, new[] { 3001, 3004 }, "Ann, Bo", ""),
        new DailyLog(0, 0, 0, 0, 0, "", Array.Empty<int>(), 0, Array.Empty<int>(), "", ""),
        new DailyLogClosed(),
        new Notice(NoticeKind.ScreenNotShared),
        new Notice(NoticeKind.PopupNotShared),
        new Notice(NoticeKind.WaitingForTurn),
        new Notice(NoticeKind.CharacterDied),
        new Notice(NoticeKind.RunOver),
        new ModMessage("AnExiledDev.PackRat.moves", new byte[] { 0, 1, 255 }),
        new ModMessage("", Array.Empty<byte>()),
        new Refuse(RefuseReason.WrongPassword, ""),
        new JoinDetails("hunter 2", new[] { new ModEntry("AnExiledDev.PackRat", "Pack Rat", "0.5.1"), new ModEntry("x", "", "") }),
        new JoinDetails("", Array.Empty<ModEntry>()),
        new HostMods(new[] { new ModEntry("AnExiledDev.Multiplayer", "Multiplayer", "0.10.0") }),
        new HostMods(Array.Empty<ModEntry>()),
        new Kick(),
        new ItemsTaken(new[]
        {
            new TakenNote(4_611_686_018_427_387_905, new[] { new TakenItem(1001, 3), new TakenItem(20345, 1) }),
            new TakenNote(-77, new[] { new TakenItem(1001, 2) }),
        }),
        new ItemsTaken(Array.Empty<TakenNote>()),
        new TakenSeen(new long[] { 4_611_686_018_427_387_905, -77, 1 }),
        new TakenSeen(Array.Empty<long>()),
        new Roster(new[] { new RosterEntry(0, "Ann", IsHost: true, -1, 3), new RosterEntry(76561198000000001, "Bo", IsHost: false, 48, 0) }),
        new Roster(new[]
        {
            new RosterEntry(0, "Ann", IsHost: true, -1, 3, 1_000_123_456_789, new PlayerStats(new StatBar(87, 100), new StatBar(0, 95), new StatBar(-3, 120), new StatBar(250, 250), 17), Skin: 1003),
            new RosterEntry(76561198000000001, "Bo", IsHost: false, 48, 0, 7, null, Skin: 18),
        }),
        new Roster(Array.Empty<RosterEntry>()),
        new SkinPick(1004),
        new SkinPick(0),
    };

    public static TheoryData<Message> Messages()
    {
        var data = new TheoryData<Message>();

        foreach (var message in EveryMessage) data.Add(message);

        return data;
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Every_message_comes_back_as_it_was_sent(Message sent)
    {
        var decoded = Protocol.Decode(Protocol.Encode(sent));

        AssertSame(sent, Assert.IsType<Readable>(decoded).Message);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void A_message_cut_short_anywhere_is_unreadable(Message sent)
    {
        var bytes = Protocol.Encode(sent);

        for (var length = 0; length < bytes.Length; length++) Assert.IsType<Unreadable>(Protocol.Decode(bytes[..length]));
    }

    [Fact]
    public void Every_message_and_show_event_has_a_round_trip_case()
    {
        var core = typeof(Message).Assembly.GetTypes().Where(type => type.Namespace == typeof(Message).Namespace && type.IsSealed).ToList();
        var messageTypes = core.Where(type => type.IsSubclassOf(typeof(Message)));
        var showTypes = core.Where(type => type.IsSubclassOf(typeof(ShowEvent)));

        Assert.All(messageTypes, type => Assert.Contains(EveryMessage, message => message.GetType() == type));
        Assert.All(showTypes, type => Assert.Contains(EveryShow, shown => shown.GetType() == type));
    }

    [Fact]
    public void Hello_keeps_its_layout_so_any_host_can_read_it()
    {
        var bytes = Protocol.Encode(new Hello("0.1", "1.2", "A"));

        Assert.Equal(new byte[] { 1, 3, (byte)'0', (byte)'.', (byte)'1', 3, (byte)'1', (byte)'.', (byte)'2', 1, (byte)'A' }, bytes);
    }

    [Fact]
    public void Refuse_keeps_its_layout_so_any_friend_can_read_why()
    {
        var bytes = Protocol.Encode(new Refuse(RefuseReason.DifferentGameBuild, "9"));

        Assert.Equal(new byte[] { 3, 2, 1, (byte)'9' }, bytes);
    }

    [Fact]
    public void Nothing_at_all_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(Array.Empty<byte>()));
    }

    [Fact]
    public void A_message_kind_from_a_newer_version_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(new byte[] { 99, 0, 0 }));
    }

    [Fact]
    public void Bytes_left_over_after_a_message_make_it_unreadable()
    {
        var bytes = Protocol.Encode(new Ping(5)).Append((byte)0).ToArray();

        Assert.IsType<Unreadable>(Protocol.Decode(bytes));
    }

    [Fact]
    public void A_refuse_reason_from_a_newer_version_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(new byte[] { 3, 77, 0 }));
    }

    [Fact]
    public void A_notice_kind_from_a_newer_version_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(new byte[] { 19, 99 }));
    }

    [Fact]
    public void A_made_kind_from_a_newer_version_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(new byte[] { 29, 2, 99, 0 }));
    }

    [Fact]
    public void A_furniture_move_with_a_slot_name_past_the_limit_is_unreadable()
    {
        var bytes = Protocol.Encode(new FurnitureMoved(7, new string('a', FurnitureMoved.MostNodeChars + 1), Pose.Origin));

        Assert.IsType<Unreadable>(Protocol.Decode(bytes));
    }

    [Fact]
    public void A_show_event_kind_from_a_newer_version_is_unreadable()
    {
        Assert.IsType<Unreadable>(Protocol.Decode(new byte[] { 11, 0, 1, 99, 0 }));
    }

    [Fact]
    public void A_pose_count_bigger_than_the_message_is_unreadable()
    {
        var wire = new WireWriter();

        wire.Byte(10);
        wire.VarInt(0);
        wire.VarUInt(1_000_000_000);
        wire.Byte(0);

        Assert.IsType<Unreadable>(Protocol.Decode(wire.ToArray()));
    }

    [Fact]
    public void Sending_a_message_with_no_layout_fails_loudly()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Protocol.Encode(new NotOnTheWire()));
    }

    private sealed record NotOnTheWire : Message;

    /// <summary>Records compare lists and byte arrays by reference, so those fields are compared item by item.</summary>
    private static void AssertSame(Message sent, Message received)
    {
        Assert.Equal(sent.GetType(), received.GetType());

        switch (sent, received)
        {
            case (SaveChunk chunk, SaveChunk back):
                Assert.Equal(chunk.Offset, back.Offset);
                Assert.Equal(chunk.Bytes, back.Bytes);
                break;

            case (ModMessage mod, ModMessage back):
                Assert.Equal(mod.Channel, back.Channel);
                Assert.Equal(mod.Body, back.Body);
                break;

            case (AgentBytes agent, AgentBytes back):
                Assert.Equal(agent.Agent, back.Agent);
                Assert.Equal(agent.Save, back.Save);
                break;

            case (AgentMade made, AgentMade back):
                Assert.Equal(made.Agent, back.Agent);
                Assert.Equal(made.Kind, back.Kind);
                Assert.Equal(made.Save, back.Save);
                break;

            case (Poses poses, Poses back):
                Assert.Equal(poses.HostMs, back.HostMs);
                Assert.Equal(poses.Agents, back.Agents);
                break;

            case (Shows shows, Shows back):
                Assert.Equal(shows.HostMs, back.HostMs);
                Assert.Equal(shows.Events, back.Events);
                break;

            case (Needs needs, Needs back):
                Assert.Equal(needs.Agent, back.Agent);
                Assert.Equal(needs.Values, back.Values);
                break;

            case (Orders orders, Orders back):
                Assert.Equal(orders.Steps, back.Steps);
                break;

            case (BusEvents events, BusEvents back):
                Assert.Equal(events.Events.Select(BusTests.Describe), back.Events.Select(BusTests.Describe));
                break;

            case (BusCalls calls, BusCalls back):
                Assert.Equal(calls.Calls.Select(BusTests.Describe), back.Calls.Select(BusTests.Describe));
                break;

            case (BusReply reply, BusReply back):
                Assert.Equal(reply.Token, back.Token);
                Assert.Equal(BusTests.Describe(reply.Args), BusTests.Describe(back.Args));
                break;

            case (BusQuestions questions, BusQuestions back):
                Assert.Equal(questions.Questions.Select(BusTests.Describe), back.Questions.Select(BusTests.Describe));
                break;

            case (BusAnswer answer, BusAnswer back):
                Assert.Equal(BusTests.Describe(answer.Question), BusTests.Describe(back.Question));
                Assert.Equal(BusTests.Describe(answer.Answer), BusTests.Describe(back.Answer));
                break;

            case (Zombies zombies, Zombies back):
                Assert.Equal(zombies.Alive, back.Alive);
                break;

            case (GroundItems ground, GroundItems back):
                Assert.Equal(ground.IsAll, back.IsAll);
                Assert.Equal(ground.Gone, back.Gone);
                Assert.Equal(ground.Lying.Count, back.Lying.Count);

                for (var i = 0; i < ground.Lying.Count; i++)
                {
                    Assert.True(ground.Lying[i].LooksLike(back.Lying[i]));
                    Assert.Equal(ground.Lying[i].Item, back.Lying[i].Item);
                }

                break;

            case (JoinDetails details, JoinDetails back):
                Assert.Equal(details.Password, back.Password);
                Assert.Equal(details.Mods, back.Mods);
                break;

            case (HostMods mods, HostMods back):
                Assert.Equal(mods.Mods, back.Mods);
                break;

            case (ItemsTaken taken, ItemsTaken back):
                Assert.Equal(taken.Notes.Select(note => note.Id), back.Notes.Select(note => note.Id));
                Assert.Equal(taken.Notes.Select(note => note.Items), back.Notes.Select(note => note.Items));
                break;

            case (TakenSeen seen, TakenSeen back):
                Assert.Equal(seen.Notes, back.Notes);
                break;

            case (Roster roster, Roster back):
                Assert.Equal(roster.Players, back.Players);
                break;

            case (DailyLog log, DailyLog back):
                Assert.Equal(log with { Points = back.Points, SurvivalPlans = back.SurvivalPlans }, back);
                Assert.Equal(log.Points, back.Points);
                Assert.Equal(log.SurvivalPlans, back.SurvivalPlans);
                break;

            default:
                Assert.Equal(sent, received);
                break;
        }
    }
}

public class OrderProtocolTests
{
    [Fact]
    public void An_order_kind_this_version_does_not_know_is_unreadable()
    {
        var bytes = Protocol.Encode(new Orders(new Order[] { new StartQueued() }));

        bytes[^1] = 99;

        Assert.IsType<Unreadable>(Protocol.Decode(bytes));
    }

    [Fact]
    public void Orders_claiming_more_steps_than_their_bytes_hold_are_unreadable()
    {
        var bytes = Protocol.Encode(new Orders(new Order[] { new StartQueued() }));

        bytes[1] = 50;

        Assert.IsType<Unreadable>(Protocol.Decode(bytes));
    }
}
