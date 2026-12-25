using ExiledToolkit.Kit;
using ExiledToolkit.Web;

namespace Multiplayer.Core;

/// <summary>
/// Every word the Multiplayer window shows, in English and Simplified Chinese, under the name page.js asks for. The page
/// fills in {0}, {1} and so on. The plugin sends the words in the game's language before it draws the window. When a
/// translation pack has a line, the pack's line shows.
/// </summary>
public static class PageTexts
{
    public const string Target = "window.__slmultiplayerWords";

    public static readonly (string Name, Phrase Phrase)[] Lines =
    {
        ("brand", new("Multiplayer", "多人联机")),
        ("brandSub", new("Play together", "一起玩")),
        ("tabHost", new("Host", "主机")),
        ("tabJoin", new("Join", "加入")),
        ("tabPlayers", new("Players", "玩家")),
        ("tabBags", new("Bags", "背包")),
        ("tabSkin", new("Skin", "外观")),
        ("subHost", new("Open your world to friends.", "让朋友进入你的世界。")),
        ("subJoin", new("Play in a friend's world.", "进入朋友的世界。")),
        ("subPlayers", new("Everyone in this game.", "这局游戏里的所有人。")),
        ("subBags", new("Get items back from friends' bags.", "从朋友的背包里取回物品。")),
        ("subSkin", new("How everyone sees your character while you host or play in a friend's world.", "你开主机或在朋友的世界里玩时，所有人看到的你的角色样子。")),

        ("alone", new("Not connected", "未连接")),
        ("aloneSub", new("Host or join to play together", "开主机或加入，一起玩")),
        ("hosting", new("Hosting", "正在开主机")),
        ("joining", new("Joining", "正在加入")),
        ("joined", new("Playing together", "联机中")),
        ("joinedSub", new("In {0}'s world", "在 {0} 的世界")),

        ("hotkey", new("Hotkey", "快捷键")),
        ("noHotkey", new("No hotkey set", "未设置快捷键")),
        ("close", new("Close", "关闭")),

        ("heroTitle", new("Host this world", "用这个世界开主机")),
        ("heroText", new("Friends join your game and play their own character. The save stays yours.", "朋友加入你的游戏，操控自己的角色。存档仍然归你。")),
        ("startHosting", new("Start hosting", "开主机")),
        ("settings", new("Before you start", "开始之前")),
        ("port", new("Port", "端口")),
        ("portHint", new("Friends outside your home need this port forwarded on your router. Steam friends don't.", "家以外的朋友需要你在路由器上转发这个端口。Steam 好友不需要。")),
        ("badPort", new("Pick a port from 1024 to 65535.", "请填写 1024 到 65535 之间的端口。")),
        ("password", new("Password", "密码")),
        ("passwordPh", new("No password", "无密码")),
        ("passwordHint", new("Leave it empty to let in your Steam friends and anyone who has your address.", "留空则你的 Steam 好友和任何知道地址的人都能加入。")),
        ("seatsHint", new("Change it in the mod's settings.", "可在模组设置中修改。")),
        ("share", new("Share your address", "分享你的地址")),
        ("lan", new("Local network", "局域网")),
        ("internet", new("Internet", "外网")),
        ("noLan", new("No network address found", "未找到网络地址")),
        ("showInternet", new("Show internet address", "显示外网地址")),
        ("internetNote", new("Looks it up on api.ipify.org. It stays hidden until you ask, so it never shows on stream by accident.", "通过 api.ipify.org 查询。你点之前不会显示，直播时不会意外露出。")),
        ("looking", new("Looking it up...", "查询中...")),
        ("tryAgain", new("Try again", "重试")),
        ("copy", new("Copy", "复制")),
        ("copied", new("Copied", "已复制")),
        ("steamOn", new("Steam friends see you in their Join tab, and can use Join Game on your Steam profile.", "Steam 好友能在「加入」页看到你，也可以在你的 Steam 资料上点「加入游戏」。")),
        ("steamOff", new("Steam isn't running, so friends can only join by address.", "Steam 未运行，朋友只能通过地址加入。")),
        ("invite", new("Invite friends", "邀请好友")),
        ("friends", new("Friends", "朋友")),
        ("friendsIn", new("friends in your world", "位朋友在你的世界")),
        ("stopHosting", new("Stop hosting", "停止开主机")),
        ("sure", new("Click again to confirm", "再点一次确认")),

        ("inOther", new("You're in someone else's game. Leave it to host your own.", "你正在别人的游戏中。离开后才能用自己的游戏开主机。")),
        ("hostingNow", new("You're hosting. Stop hosting to join someone else.", "你正在开主机。停止开主机后才能加入别人。")),

        ("byAddress", new("Join by address", "通过地址加入")),
        ("yourName", new("Your name", "你的名字")),
        ("namePh", new("Your Steam or PC name", "Steam 或电脑用户名")),
        ("address", new("Host address", "主机地址")),
        ("paste", new("Paste", "粘贴")),
        ("joinPassword", new("Password", "密码")),
        ("joinPasswordPh", new("Only if the host set one", "主机设置了密码才需要")),
        ("join", new("Join", "加入")),
        ("needAddress", new("Type the host's address first, like 192.168.1.20:27960.", "请先填写主机地址，例如 192.168.1.20:27960。")),
        ("recent", new("Recent", "最近加入")),
        ("forget", new("Remove", "移除")),
        ("steamHosts", new("Steam friends hosting", "正在开主机的 Steam 好友")),
        ("listening", new("Looking for friends who are hosting...", "正在寻找开主机的好友...")),
        ("listeningSub", new("A friend shows up here a few seconds after they start hosting.", "好友开主机几秒后会出现在这里。")),
        ("noSteam", new("Steam isn't running. You can still join by address.", "Steam 未运行。你仍然可以通过地址加入。")),
        ("sameVersion", new("Same version", "版本相同")),
        ("hostHas", new("You need Multiplayer {0}", "你需要多人联机 {0}")),
        ("joiningHost", new("Joining {0}", "正在加入 {0}")),
        ("stepAsk", new("Asking the host", "请求主机")),
        ("stepSave", new("Getting the save", "接收存档")),
        ("stepLoad", new("Loading the world", "载入世界")),
        ("rejoining", new("Lost the connection. Joining again...", "与主机断开，正在重新加入...")),
        ("cancel", new("Cancel", "取消")),
        ("joinedTitle", new("You're in {0}'s world", "你在 {0} 的世界中")),
        ("joinedText", new("The host keeps your character for next time.", "主机会为你保留角色，下次接着玩。")),
        ("leave", new("Leave game", "离开游戏")),

        ("you", new("You", "你")),
        ("host", new("Host", "主机")),
        ("playing", new("Playing", "游戏中")),
        ("joiningPart", new("Joining {0}%", "加入中 {0}%")),
        ("kick", new("Kick", "踢出")),
        ("kickSure", new("Kick?", "确定？")),
        ("modsSame", new("Same mods", "模组相同")),
        ("onlyMine", new("Only you have", "只有你有")),
        ("onlyTheirs", new("Only they have", "只有对方有")),
        ("versions", new("Different versions", "版本不同")),
        ("none", new("None", "无")),
        ("nobody", new("Nobody here yet", "还没有人")),
        ("nobodySub", new("Host or join a game to play together.", "开主机或加入游戏后就能一起玩。")),

        ("onlyHost", new("Only the host can open friends' bags, in their own world.", "只有主机能在自己的世界里打开朋友的背包。")),
        ("noFriends", new("No friend has played in this world yet", "还没有朋友在这个世界玩过")),
        ("noFriendsSub", new("When friends join and leave, their bags show up here.", "朋友加入并离开后，他们的背包会出现在这里。")),
        ("online", new("Online", "在线")),
        ("away", new("Away", "离开")),
        ("saved", new("Saved", "已保存")),
        ("sendTo", new("Send to", "放到")),
        ("takeAll", new("Take all", "全部取出")),
        ("take", new("Take", "取出")),
        ("pickFriend", new("Pick a friend to see their bag.", "选择一位朋友查看背包。")),
        ("emptyBag", new("Their bag is empty.", "背包是空的。")),
        ("noteOnline", new("They see what you took right away.", "对方会立刻看到你取走了什么。")),
        ("noteAway", new("They see a list of what you took the next time they join.", "对方下次加入时会看到你取走的物品清单。")),

        ("skinAsk", new("Pick how your character looks. You can change it here any time.", "选择你的角色外观。之后随时可以在这里更改。")),
        ("skinDefault", new("Default", "默认")),
        ("skinDefaultSub", new("Your own character", "你自己的角色")),
    };

    /// <summary>Lines that change with a count. page.js passes the count first, as {0}.</summary>
    public static readonly (string Name, Counted Counted)[] Counts =
    {
        ("hostingSub", new(new("{1} of {0} friend", "{1}/{0} 位朋友"), new("{1} of {0} friends", "{1}/{0} 位朋友"))),
        ("seats", new(new("Up to {0} friend", "最多 {0} 位朋友"), new("Up to {0} friends", "最多 {0} 位朋友"))),
        ("modsDiff", new(new("{0} mod differs", "{0} 处模组不同"), new("{0} mods differ", "{0} 处模组不同"))),
    };

    public static readonly PageWords Words = new(Target, Lines, Counts);
}
