using ExiledToolkit.Kit;

namespace Multiplayer.Core;

/// <summary>
/// Every line Multiplayer shows the player, in English and Simplified Chinese. The window page's words are in
/// <see cref="PageTexts"/>.
/// </summary>
public static class Texts
{
    /// <summary>Hosting: toasts and why hosting can't start.</summary>
    public static class Host
    {
        public static readonly Phrase LeaveFirst = new("Leave the host's game first.", "请先离开主机的游戏。");
        public static readonly Phrase WrongGameVersion = new("Multiplayer doesn't work with this version of the game. multiplayer.log in the BepInEx folder says why.", "多人联机不支持这个版本的游戏。BepInEx 文件夹里的 multiplayer.log 写明了原因。");
        public static readonly Phrase LoadRunFirst = new("Load a run first. Friends join the run you have open.", "请先载入一局游戏。朋友会加入你打开的这一局。");
        public static readonly Phrase InHostsWorld = new("This is the host's world. Quit to the title to play your own saves.", "这是主机的世界。退回标题画面即可玩你自己的存档。");
        public static readonly Phrase SteamStillWorks = new("Friends can still join over Steam.", "朋友仍可以通过 Steam 加入。");
        public static readonly Phrase Hosting = new("Hosting", "正在开主机");
        public static readonly Phrase SteamFriendsSeeIt = new("Steam friends can see your game in their Multiplayer window.", "Steam 好友可以在他们的多人联机窗口里看到你的游戏。");
        /// <summary>{0} the addresses, {1} the port.</summary>
        public static readonly Phrase JoinAt = new("Friends join at {0}, port {1}. A second copy on this PC joins at 127.0.0.1.", "朋友通过 {0} 加入，端口 {1}。这台电脑上的第二个游戏用 127.0.0.1 加入。");
        /// <summary>{0} the port.</summary>
        public static readonly Phrase PortInUse = new("Port {0} can't be used. Another program may be using it. Try another port on the Host tab.", "端口 {0} 无法使用，可能被其他程序占用。请在「开主机」页换一个端口。");
        public static readonly Phrase StillHosting = new("Still hosting", "仍在开主机");
        public static readonly Phrase FriendsRejoin = new("Friends join you again once the next place has loaded.", "下一个地点载入后，朋友们会重新加入你。");
        public static readonly Phrase Stopped = new("Stopped hosting", "已停止开主机");
        public static readonly Phrase NoRunLoaded = new("No run was loaded for 5 minutes after the last one closed.", "上一局关闭后 5 分钟内没有载入新的一局。");
        public static readonly Phrase FriendsDisconnected = new("Friends are no longer connected to your game.", "朋友们已和你的游戏断开连接。");
        /// <summary>{0} the friend's name.</summary>
        public static readonly Phrase FriendJoined = new("{0} joined", "{0} 已加入");
        public static readonly Phrase NextToYou = new("Their character is next to yours.", "他们的角色就在你旁边。");
        /// <summary>{0} the friend's name.</summary>
        public static readonly Phrase FriendLeft = new("{0} left the game", "{0} 已离开");
        public static readonly Phrase StaysPut = new("Their character stays where it is.", "他们的角色留在原地。");
        public static readonly Phrase FriendUsingIt = new("A friend is using that, so your character will start once they're done.", "朋友正在用它，等朋友用完你的角色就会开始。");
    }

    /// <summary>Joining a friend: toasts and why joining can't start.</summary>
    public static class Join
    {
        public static readonly Phrase StopHostingFirst = new("Stop hosting first.", "请先停止开主机。");
        public static readonly Phrase AlreadyInGame = new("You're already in a game. Leave it first.", "你已经在一局游戏里了，请先离开。");
        public static readonly Phrase LastSaveOpening = new("The host's save from your last join is still opening. Wait until your game is back at the title, then join.", "上次加入时主机的存档还在打开。请等游戏回到标题画面后再加入。");
        public static readonly Phrase QuitToTitle = new("Quit to the title to join a friend.", "退回标题画面后才能加入朋友。");
        public static readonly Phrase Joining = new("Joining", "正在加入");
        /// <summary>{0} the host: a Steam name, or an address and port.</summary>
        public static readonly Phrase Connecting = new("Connecting to {0}.", "正在连接 {0}。");
        public static readonly Phrase NoSteam = new("Steam isn't running, so you can't join over Steam.", "Steam 没有运行，无法通过 Steam 加入。");
        public static readonly Phrase CantJoin = new("Can't join", "无法加入");
        /// <summary>{0} how much has arrived, 0 to 100.</summary>
        public static readonly Phrase GettingSave = new("Getting the host's save: {0}%", "正在接收主机的存档：{0}%");
        public static readonly Phrase OpeningSave = new("Opening the host's save.", "正在打开主机的存档。");
        public static readonly Phrase Joined = new("Joined", "已加入");
        public static readonly Phrase InHostsGame = new("You are in the host's game.", "你已进入主机的游戏。");
        public static readonly Phrase LeftMultiplayer = new("Left multiplayer", "已离开联机");
        public static readonly Phrase StoppedFollowing = new("You stopped following the host.", "你已不再跟随主机。");
    }

    /// <summary>Why a friend's game ended, shown when they leave or are sent away.</summary>
    public static class Ended
    {
        public static readonly Phrase LeftTitle = new("Left the host's game", "已离开主机的游戏");
        public static readonly Phrase EndedTitle = new("Multiplayer ended", "联机已结束");
        public static readonly Phrase QuitForOwnSaves = new("Quit to the title to play your own saves.", "退回标题画面即可玩你自己的存档。");
        public static readonly Phrase BackToTitleSoon = new("Your game goes back to the title once the host's save has opened.", "主机的存档打开后，你的游戏会回到标题画面。");
        public static readonly Phrase LeftWorld = new("Your game left the host's world.", "你的游戏离开了主机的世界。");
        public static readonly Phrase CouldntOpenSave = new("Couldn't open the host's save", "无法打开主机的存档");
        public static readonly Phrase SaveOpenedLate = new("The host's save opened after you left. Quit to the title to play your own saves.", "你离开后主机的存档才打开。退回标题画面即可玩你自己的存档。");
        /// <summary>{0} the host's Multiplayer version, {1} yours.</summary>
        public static readonly Phrase DifferentModVersion = new("The host has Multiplayer {0} and you have {1}. Both need the same version.", "主机的多人联机是 {0}，你的是 {1}。双方需要同一个版本。");
        /// <summary>{0} the host's game version, {1} yours.</summary>
        public static readonly Phrase DifferentGameBuild = new("The host's game is version {0} and yours is {1}.", "主机的游戏版本是 {0}，你的是 {1}。");
        public static readonly Phrase Full = new("The host's game is full.", "主机的游戏已满。");
        public static readonly Phrase NoCharacter = new("The host's game couldn't make a character for you.", "主机的游戏无法为你创建角色。");
        public static readonly Phrase NoSave = new("The host's game couldn't save, so there was nothing to send.", "主机的游戏无法存档，所以没有可发送的存档。");
        /// <summary>{0} the friend's name.</summary>
        public static readonly Phrase NameTaken = new("Someone named {0} is already in the host's game. Pick a different name in the Multiplayer window, or try again in a moment if you just lost your connection.", "主机的游戏里已经有名叫「{0}」的玩家。请在多人联机窗口里换一个名字；如果你刚刚掉线，请稍后再试。");
        public static readonly Phrase WrongPassword = new("The password is wrong. Type the host's password and join again.", "密码不对。请输入主机的密码后重新加入。");
        public static readonly Phrase NameNotAllowed = new("Your name can't be used. Pick a name of up to 32 characters in the Multiplayer window and join again.", "你的名字无法使用。请在多人联机窗口里换一个不超过 32 个字符的名字后重新加入。");
        /// <summary>{0} how many seconds to wait.</summary>
        public static readonly Counted TooManyTries = new(new("Too many wrong passwords. Wait {0} second, then join again with the host's password.", "密码错误次数太多。请等 {0} 秒后，再输入主机的密码重新加入。"), new("Too many wrong passwords. Wait {0} seconds, then join again with the host's password.", "密码错误次数太多。请等 {0} 秒后，再输入主机的密码重新加入。"));
        public static readonly Phrase TurnedAway = new("The host turned you away.", "主机拒绝了你。");
        public static readonly Phrase BrokenSave = new("The host's save arrived broken. Try joining again.", "主机的存档收到时已损坏。请重新加入。");
        public static readonly Phrase ClosedUnanswered = new("The host closed the connection before answering. Wait a minute, then join again.", "主机在回应之前关闭了连接。请等一分钟后再重新加入。");
        /// <summary>{0} the host's Steam name.</summary>
        public static readonly Phrase SteamNoAnswer = new("{0} didn't answer. Check they're still hosting.", "{0} 没有回应。请确认对方仍在开主机。");
        /// <summary>{0} the address and port.</summary>
        public static readonly Phrase AddressNoAnswer = new("Nobody answered at {0}. Check the host is hosting, and that the address and port are right.", "{0} 没有回应。请确认对方正在开主机，并且地址和端口正确。");
        public static readonly Phrase HostLeft = new("The host stopped hosting, or the connection closed.", "主机已停止开主机，或连接已断开。");
        public static readonly Phrase HostSilent = new("Lost the connection to the host.", "与主机的连接断开了。");
        public static readonly Phrase HostMoved = new("The host went somewhere else. Join again once their next place has loaded.", "主机去了别处。等主机的下一个地点载入后再重新加入。");
        public static readonly Phrase Kicked = new("The host removed you from their game.", "主机把你移出了游戏。");
        public static readonly Phrase YouLeft = new("You left the host's game.", "你离开了主机的游戏。");
    }

    /// <summary>Following the host to the next place, or getting back in after a lost connection.</summary>
    public static class Follow
    {
        public static readonly Phrase LostTitle = new("Lost the connection to the host", "与主机的连接断开了");
        public static readonly Phrase Rejoining = new("Joining again. This keeps trying for a minute.", "正在重新加入，会持续尝试一分钟。");
        public static readonly Phrase FollowingTitle = new("Following the host", "正在跟随主机");
        public static readonly Phrase Following = new("Everyone is going somewhere else. You'll go back to the title and join again once the next place has loaded.", "大家正在前往别处。你会回到标题画面，等下一个地点载入后重新加入。");
        public static readonly Phrase CouldntRejoin = new("Couldn't get back into the host's game. Join again from the Multiplayer window.", "无法回到主机的游戏。请在多人联机窗口里重新加入。");
        public static readonly Phrase CouldntFollow = new("Couldn't follow the host. Quit to the title and join again.", "无法跟随主机。请退回标题画面后重新加入。");
        public static readonly Phrase CouldntGoToTitle = new("Couldn't go back to the title to follow the host. Quit to the title and join again.", "无法回到标题画面跟随主机。请退回标题画面后重新加入。");
    }

    /// <summary>Things a friend sees in the host's world.</summary>
    public static class Friend
    {
        public static readonly Phrase HostPickingPlan = new("The host is picking a plan", "主机正在选择生存规划");
        public static readonly Phrase DayStartsAfterPlan = new("The new day starts once they pick one.", "主机选好后，新的一天就开始了。");
        public static readonly Phrase ScreenNotShared = new("This screen isn't shared yet", "这个界面还不能共享");
        public static readonly Phrase ScreenNotSharedWhy = new("Screens like the oven's only open for the host for now, so your character moved on to the next thing.", "烤箱这类界面目前只会在主机上打开，所以你的角色接着做下一件事。");
        public static readonly Phrase StorySkipped = new("A story popup was skipped", "跳过了一个剧情弹窗");
        public static readonly Phrase StorySkippedWhy = new("Story popups don't work for friends yet.", "剧情弹窗暂时不支持朋友。");
        public static readonly Phrase WaitingForTurn = new("Waiting for a turn", "等待轮到你");
        public static readonly Phrase SomeoneUsingIt = new("Someone else is using that, so your character will start once they're done.", "有人正在用它，等对方用完你的角色就会开始。");
        public static readonly Phrase Died = new("Your character died", "你的角色死了");
        public static readonly Phrase DiedWhy = new("The game goes on for everyone else. Leave and join again to start with a new character.", "其他人的游戏会继续。退出后重新加入，就能用新角色开始。");
        public static readonly Phrase RunOver = new("The run is over", "本局已结束");
        public static readonly Phrase RunOverWhy = new("The host's game ended the run, so the world stays still until the host leaves.", "主机的这一局结束了，主机离开前世界会一直停着。");
        public static readonly Phrase ClickLost = new("That click didn't reach the host", "这次点击没有发到主机");
        public static readonly Phrase ClickLostWhy = new("Try it again. If it keeps happening, the log says why.", "请再试一次。如果一直这样，日志里会写明原因。");
        public static readonly Phrase HostOnlySpeed = new("Only the host can change the speed", "只有主机可以调整速度");
        public static readonly Phrase HostOnlySpeedWhy = new("The host turned this off in Multiplayer's settings.", "主机在多人联机的设置里关掉了这个选项。");
        public static readonly Phrase HostOnlyDailyLog = new("Only the host can close the Daily Log", "只有主机可以关闭每日记录");
        public static readonly Phrase HostOnlyDailyLogWhy = new("It closes here when the host closes it.", "主机关闭后，你这边也会关闭。");
    }

    /// <summary>Taking from and moving items between bags.</summary>
    public static class Bags
    {
        public static readonly Phrase LoadRunFirst = new("Load a run first.", "请先载入一局游戏。");
        public static readonly Phrase TooHeavy = new("That's too heavy to carry.", "太重了，背不动。");
        public static readonly Phrase NoRoom = new("There's no room for it there.", "那里放不下。");
        public static readonly Phrase CantGoThere = new("That item can't go there.", "这件物品放不进去。");
        public static readonly Phrase NotInBag = new("That item isn't in the bag any more.", "这件物品已经不在背包里了。");
        public static readonly Phrase MyBag = new("My bag", "我的背包");
        public static readonly Phrase Box = new("Box", "箱子");
        public static readonly Phrase HostTookItems = new("The host took items from your bag", "主机从你的背包里拿走了物品");
        /// <summary>{0} the items taken, like "Rope x2, Canned food".</summary>
        public static readonly Phrase Took = new("Took {0}.", "已拿走 {0}。");
        /// <summary>{0} the item's name, {1} how many.</summary>
        public static readonly Phrase ItemCount = new("{0} x{1}", "{0} x{1}");
    }

    /// <summary>Notices in the Multiplayer window.</summary>
    public static class Window
    {
        /// <summary>The button on the title screen and the pause menu.</summary>
        public static readonly Phrase Button = new("Multiplayer", "多人联机");
        public static readonly Phrase DidntWork = new("That didn't work. multiplayer.log in the BepInEx folder says why.", "操作失败。BepInEx 文件夹里的 multiplayer.log 写明了原因。");
        public static readonly Phrase NoPublicIp = new("Couldn't reach api.ipify.org", "无法连接 api.ipify.org");
        /// <summary>{0} the lowest port, {1} the highest.</summary>
        public static readonly Phrase PortRange = new("Pick a port from {0} to {1}.", "请选择 {0} 到 {1} 之间的端口。");
        public static readonly Phrase PortNextTime = new("The new port is used the next time you host.", "新端口会在下次开主机时使用。");
        /// <summary>{0} what was typed, {1} the port.</summary>
        public static readonly Phrase NotAnAddress = new("\"{0}\" isn't an address. Type it like 192.168.1.20:{1}.", "「{0}」不是地址。请按 192.168.1.20:{1} 这样的格式输入。");
        public static readonly Phrase InvitesNeedSteam = new("Invites only work while you host with Steam running. Start hosting again with Steam open.", "只有在 Steam 运行时开主机才能发邀请。请打开 Steam 后重新开主机。");
        public static readonly Phrase NeedOverlay = new("Turn on the Steam overlay to invite friends.", "请打开 Steam 游戏内界面才能邀请好友。");
        public static readonly Phrase AlreadyLeft = new("They already left.", "对方已经离开了。");
        /// <summary>{0} the friend's name.</summary>
        public static readonly Phrase Kicked = new("{0} was kicked.", "{0} 已被踢出。");
        public static readonly Phrase StillJoining = new("Wait until they've finished joining.", "请等对方加入完成。");
    }

    /// <summary>The looks on the Skin tab. The Chinese names are the game's. The English names tell apart two looks the game calls "Customer".</summary>
    public static class Skins
    {
        public static readonly Phrase WageSlave = new("Wage Slave", "打工仔");
        public static readonly Phrase Student = new("Student", "大学生");
        public static readonly Phrase WarehouseManager = new("Warehouse Manager", "仓库管理员");
        public static readonly Phrase Veteran = new("Veteran", "退伍军人");
        public static readonly Phrase MiddleAgedCustomer = new("Middle-Aged Customer", "市场中年顾客");
        public static readonly Phrase Neighbor = new("Neighbor", "邻居中年男性");
        public static readonly Phrase SalesAssistant = new("Sales Assistant", "超市女售货员");
        public static readonly Phrase Cashier = new("Cashier", "超市女促销员");
        public static readonly Phrase HoardingMan = new("Hoarding Middle-Aged Man", "超市囤货中年男");
        public static readonly Phrase Repairman = new("Repairman", "装修男工人");
        public static readonly Phrase LittleGirl = new("Little Girl", "小女孩");
        public static readonly Phrase Schoolboy = new("Schoolboy", "背书包的学生");
        public static readonly Phrase YoungWoman = new("Young Woman", "年轻女顾客");
        public static readonly Phrase YoungMan = new("Young Man", "年轻男顾客");
        public static readonly Phrase PoliceOfficer = new("Police Officer", "警察");
        public static readonly Phrase ReturnsCounterGirl = new("Returns Counter Girl", "回收专柜女店员");
    }
}
