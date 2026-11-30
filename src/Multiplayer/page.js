// The Multiplayer window, drawn over the game's web UI in its own shadow root so the game's styles never meet ours.
// The plugin sends the whole view (open, update) and this page draws it. Every button sends a short message back,
// and the plugin does the work. Nothing here changes the game by itself.
(function () {
  if (window.__slmultiplayer) return;

  const PREFIX = 'slmod|multiplayer|';
  // Exiled's Toolkit's page API, once its script has run (see startWithToolkit).
  let etk = null;
  // Each argument is URI-encoded, so a password or a name can hold any character, a bar included.
  const send = (verb, ...args) => {
    if (etk) etk.send(PREFIX, [verb].concat(args.map((a) => encodeURIComponent(String(a)))).join('|'));
  };

  // Icons and the game's Chinese font live in the web UI folder. Without the font the window falls back to Windows fonts.
  const at = location.href.indexOf('/WebUI/');
  const WEBUI = at >= 0 ? location.href.slice(0, at + 7) : '../../';
  const FONTS_ID = 'slmultiplayer-fonts';
  const FONTS = `@font-face{font-family:"SL MP Sans";src:url("${WEBUI}Res/GameResult/SourceHanSansSC-Regular-2.otf");font-weight:400 600}@font-face{font-family:"SL MP Sans";src:url("${WEBUI}Res/GameResult/SourceHanSansSC-Heavy-2.otf");font-weight:700 900}`;

  // ---------- words ----------
  const TEXT = {
    en: {
      brand: 'Multiplayer', brandSub: 'Play together',
      tabHost: 'Host', tabJoin: 'Join', tabPlayers: 'Players', tabBags: 'Bags', tabSkin: 'Skin',
      subHost: 'Open your world to friends.', subJoin: 'Play in a friend\'s world.', subPlayers: 'Everyone in this game.', subBags: 'Get items back from friends\' bags.',
      subSkin: 'How everyone sees your character while you host or play in a friend\'s world.',
      alone: 'Not connected', aloneSub: 'Host or join to play together',
      hosting: 'Hosting', hostingSub: '{n} of {m} friends',
      joining: 'Joining', joined: 'Playing together', joinedSub: 'In {host}\'s world',
      hotkey: 'Hotkey', noHotkey: 'No hotkey set', close: 'Close',
      heroTitle: 'Host this world', heroText: 'Friends join your game and play their own character. The save stays yours.',
      startHosting: 'Start hosting', settings: 'Before you start',
      port: 'Port', portHint: 'Friends outside your home need this port forwarded on your router. Steam friends don\'t.',
      badPort: 'Pick a port from 1024 to 65535.',
      password: 'Password', passwordPh: 'No password', passwordHint: 'Leave it empty to let in anyone who has your address.',
      seats: 'Up to {m} friends', seatsHint: 'Change it in the mod\'s settings.',
      share: 'Share your address', lan: 'Local network', internet: 'Internet',
      noLan: 'No network address found',
      showInternet: 'Show internet address', internetNote: 'Looks it up on api.ipify.org. It stays hidden until you ask, so it never shows on stream by accident.',
      looking: 'Looking it up...', tryAgain: 'Try again',
      copy: 'Copy', copied: 'Copied',
      steamOn: 'Steam friends see you in their Join tab, and can use Join Game on your Steam profile.',
      steamOff: 'Steam isn\'t running, so friends can only join by address.',
      invite: 'Invite friends', friends: 'Friends', friendsIn: 'friends in your world',
      stopHosting: 'Stop hosting', sure: 'Click again to confirm',
      inOther: 'You\'re in someone else\'s game. Leave it to host your own.',
      hostingNow: 'You\'re hosting. Stop hosting to join someone else.',
      byAddress: 'Join by address', yourName: 'Your name', namePh: 'Your Steam or PC name',
      address: 'Host address', paste: 'Paste', joinPassword: 'Password', joinPasswordPh: 'Only if the host set one',
      join: 'Join', needAddress: 'Type the host\'s address first, like 192.168.1.20:27960.',
      recent: 'Recent', forget: 'Remove',
      steamHosts: 'Steam friends hosting', listening: 'Looking for friends who are hosting...', listeningSub: 'A friend shows up here a few seconds after they start hosting.',
      noSteam: 'Steam isn\'t running. You can still join by address.',
      sameVersion: 'Same version', hostHas: 'You need Multiplayer {v}',
      joiningHost: 'Joining {host}', stepAsk: 'Asking the host', stepSave: 'Getting the save', stepLoad: 'Loading the world',
      rejoining: 'Lost the connection. Joining again...', cancel: 'Cancel',
      joinedTitle: 'You\'re in {host}\'s world', joinedText: 'The host keeps your character for next time.', leave: 'Leave game',
      you: 'You', host: 'Host', playing: 'Playing', joiningPart: 'Joining {p}%',
      kick: 'Kick', kickSure: 'Kick?',
      modsSame: 'Same mods', modsDiff: '{n} mods differ', modsDiff1: '1 mod differs',
      onlyMine: 'Only you have', onlyTheirs: 'Only they have', versions: 'Different versions', none: 'None',
      players: '{n} players', nobody: 'Nobody here yet', nobodySub: 'Host or join a game to play together.',
      onlyHost: 'Only the host can open friends\' bags, in their own world.',
      noFriends: 'No friend has played in this world yet', noFriendsSub: 'When friends join and leave, their bags show up here.',
      online: 'Online', away: 'Away', saved: 'Saved', items: '{n} items',
      sendTo: 'Send to', takeAll: 'Take all', take: 'Take',
      pickFriend: 'Pick a friend to see their bag.', emptyBag: 'Their bag is empty.',
      noteOnline: 'They see what you took right away.', noteAway: 'They see a list of what you took the next time they join.',
      skinAsk: 'Pick how your character looks. You can change it here any time.',
      skinDefault: 'Default', skinDefaultSub: 'Your own character',
    },
    zh: {
      brand: '多人联机', brandSub: '一起玩',
      tabHost: '开主机', tabJoin: '加入', tabPlayers: '玩家', tabBags: '背包', tabSkin: '外观',
      subHost: '让朋友进入你的世界。', subJoin: '进入朋友的世界。', subPlayers: '这局游戏里的所有人。', subBags: '从朋友的背包里取回物品。',
      subSkin: '你开主机或在朋友的世界里玩时，所有人看到的你的角色样子。',
      alone: '未连接', aloneSub: '开主机或加入，一起玩',
      hosting: '正在开主机', hostingSub: '{n}/{m} 位朋友',
      joining: '加入中', joined: '联机中', joinedSub: '在 {host} 的世界',
      hotkey: '快捷键', noHotkey: '未设置快捷键', close: '关闭',
      heroTitle: '用这个世界开主机', heroText: '朋友加入你的游戏，操控自己的角色。存档仍然归你。',
      startHosting: '开主机', settings: '开始之前',
      port: '端口', portHint: '家以外的朋友需要你在路由器上转发这个端口。Steam 好友不需要。',
      badPort: '请填写 1024 到 65535 之间的端口。',
      password: '密码', passwordPh: '无密码', passwordHint: '留空则任何知道地址的人都能加入。',
      seats: '最多 {m} 位朋友', seatsHint: '可在模组设置中修改。',
      share: '分享你的地址', lan: '局域网', internet: '外网',
      noLan: '未找到网络地址',
      showInternet: '显示外网地址', internetNote: '通过 api.ipify.org 查询。你点之前不会显示，直播时不会意外露出。',
      looking: '查询中...', tryAgain: '重试',
      copy: '复制', copied: '已复制',
      steamOn: 'Steam 好友能在「加入」页看到你，也可以在你的 Steam 资料上点「加入游戏」。',
      steamOff: 'Steam 未运行，朋友只能通过地址加入。',
      invite: '邀请好友', friends: '朋友', friendsIn: '位朋友在你的世界',
      stopHosting: '停止开主机', sure: '再点一次确认',
      inOther: '你正在别人的游戏中。离开后才能用自己的游戏开主机。',
      hostingNow: '你正在开主机。停止开主机后才能加入别人。',
      byAddress: '通过地址加入', yourName: '你的名字', namePh: 'Steam 或电脑用户名',
      address: '主机地址', paste: '粘贴', joinPassword: '密码', joinPasswordPh: '主机设置了密码才需要',
      join: '加入', needAddress: '请先填写主机地址，例如 192.168.1.20:27960。',
      recent: '最近加入', forget: '移除',
      steamHosts: '正在开主机的 Steam 好友', listening: '正在寻找开主机的好友...', listeningSub: '好友开主机几秒后会出现在这里。',
      noSteam: 'Steam 未运行。你仍然可以通过地址加入。',
      sameVersion: '版本相同', hostHas: '你需要多人联机 {v}',
      joiningHost: '正在加入 {host}', stepAsk: '请求主机', stepSave: '接收存档', stepLoad: '载入世界',
      rejoining: '与主机断开，正在重新加入...', cancel: '取消',
      joinedTitle: '你在 {host} 的世界中', joinedText: '主机会为你保留角色，下次接着玩。', leave: '离开游戏',
      you: '你', host: '主机', playing: '游戏中', joiningPart: '加入中 {p}%',
      kick: '踢出', kickSure: '确定？',
      modsSame: '模组相同', modsDiff: '{n} 处模组不同', modsDiff1: '1 处模组不同',
      onlyMine: '只有你有', onlyTheirs: '只有对方有', versions: '版本不同', none: '无',
      players: '{n} 名玩家', nobody: '还没有人', nobodySub: '开主机或加入游戏后就能一起玩。',
      onlyHost: '只有主机能在自己的世界里打开朋友的背包。',
      noFriends: '还没有朋友在这个世界玩过', noFriendsSub: '朋友加入并离开后，他们的背包会出现在这里。',
      online: '在线', away: '离开', saved: '已保存', items: '{n} 件物品',
      sendTo: '放到', takeAll: '全部取出', take: '取出',
      pickFriend: '选择一位朋友查看背包。', emptyBag: '背包是空的。',
      noteOnline: '对方会立刻看到你取走了什么。', noteAway: '对方下次加入时会看到你取走的物品清单。',
      skinAsk: '选择你的角色外观。之后随时可以在这里更改。',
      skinDefault: '默认', skinDefaultSub: '你自己的角色',
    },
  };

  // ---------- icons ----------
  const svg = (paths) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
  const ICON = {
    host: svg('<circle cx="12" cy="12" r="2"/><path d="M8.5 15.5a5 5 0 0 1 0-7M15.5 8.5a5 5 0 0 1 0 7M5.6 18.4a9 9 0 0 1 0-12.8M18.4 5.6a9 9 0 0 1 0 12.8"/>'),
    join: svg('<path d="M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4"/><path d="M4 12h11M11 8l4 4-4 4"/>'),
    players: svg('<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><path d="M16 4.5a3.5 3.5 0 0 1 0 7M18 14a6 6 0 0 1 3.5 6"/>'),
    bags: svg('<path d="M6 10a6 6 0 0 1 12 0v9a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2z"/><path d="M9 6.5V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v1.5"/><path d="M9 14h6v3H9z"/>'),
    copy: svg('<rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V6a2 2 0 0 1 2-2h9"/>'),
    check: svg('<path d="M5 12.5l4.5 4.5L19 7.5"/>'),
    paste: svg('<rect x="6" y="4" width="12" height="17" rx="2"/><path d="M9 4h6v3H9z"/>'),
    eye: svg('<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>'),
    eyeOff: svg('<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/><path d="M4 4l16 16"/>'),
    x: svg('<path d="M6 6l12 12M18 6L6 18"/>'),
    globe: svg('<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>'),
    lan: svg('<rect x="9" y="3" width="6" height="5" rx="1"/><rect x="3" y="16" width="6" height="5" rx="1"/><rect x="15" y="16" width="6" height="5" rx="1"/><path d="M12 8v4M6 16v-2h12v2"/>'),
    send: svg('<path d="M21 3L10 14"/><path d="M21 3l-7 18-4-7-7-4z"/>'),
    lock: svg('<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>'),
    power: svg('<path d="M12 3v9"/><path d="M6.3 7.5a8 8 0 1 0 11.4 0"/>'),
    leave: svg('<path d="M10 4H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h4"/><path d="M20 12H9M16 8l4 4-4 4"/>'),
    take: svg('<path d="M12 4v11M7 10l5 5 5-5"/><path d="M5 20h14"/>'),
    pin: svg('<path d="M12 21s-7-6.2-7-11.5a7 7 0 0 1 14 0C19 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>'),
    layers: svg('<path d="M12 3l9 5-9 5-9-5z"/><path d="M3 13l9 5 9-5"/>'),
    warn: svg('<path d="M12 3l10 18H2z"/><path d="M12 10v5M12 18v.5"/>'),
    user: svg('<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>'),
    box: svg('<path d="M3 7l9-4 9 4v10l-9 4-9-4z"/><path d="M3 7l9 4 9-4M12 11v10"/>'),
    steam: svg('<circle cx="12" cy="12" r="9"/><circle cx="15" cy="10" r="2.5"/><path d="M3.5 14.5l6 2.5M9.5 17a2 2 0 1 0 0-.1"/>'),
    shirt: svg('<path d="M9 3L3 6.5l2 4.5 3-1.2V21h8V9.8l3 1.2 2-4.5L15 3a3 3 0 0 1-6 0z"/>'),
  };

  // ---------- look ----------
  const CSS = `
:host { all: initial; }
* { box-sizing: border-box; }
button { font: inherit; }
#stage { position: absolute; left: 50%; top: 50%; width: 1920px; height: 1080px; transform-origin: 0 0; font-family: "SL MP Sans", "Microsoft YaHei", "PingFang SC", sans-serif; color: var(--text); -webkit-font-smoothing: antialiased;
  --text: #e9f0ea; --dim: #a1b3ad; --faint: #6e807b; --line: rgba(190, 225, 215, .10); --line2: rgba(190, 225, 215, .18);
  --amber: #f4b847; --green: #6fdc9c; --red: #ef6a5b; --blue: #6cc4e0; --mono: "Cascadia Mono", Consolas, "Courier New", monospace; }
#veil { position: absolute; inset: 0; background: radial-gradient(ellipse at center, rgba(6, 10, 12, .55), rgba(2, 4, 5, .82)); }
#win { position: absolute; left: 50%; top: 50%; width: 1280px; height: 800px; margin: -400px 0 0 -640px; display: grid; grid-template-columns: 272px minmax(0, 1fr); border-radius: 22px; overflow: hidden;
  background: linear-gradient(165deg, #19242b 0%, #11181c 55%, #0d1316 100%); border: 1px solid rgba(190, 225, 215, .14);
  box-shadow: 0 40px 120px rgba(0, 0, 0, .65), 0 0 0 1px rgba(0, 0, 0, .6), inset 0 1px 0 rgba(255, 255, 255, .05); }
#win.opening { animation: rise .26s cubic-bezier(.2, .9, .3, 1.08); }
#veil.opening { animation: fade .2s ease-out; }
@keyframes rise { from { opacity: 0; transform: translateY(18px) scale(.985); } to { opacity: 1; transform: none; } }
@keyframes fade { from { opacity: 0; } to { opacity: 1; } }
@keyframes ping { 0% { transform: scale(1); opacity: .75; } 100% { transform: scale(3.2); opacity: 0; } }
@keyframes wave { 0% { transform: scale(.55); opacity: .9; } 100% { transform: scale(1.4); opacity: 0; } }
@keyframes spin { to { transform: rotate(360deg); } }
@keyframes breathe { 0%, 100% { opacity: 1; } 50% { opacity: .45; } }
@keyframes nudge { 0%, 100% { transform: none; } 30% { transform: translateX(-3px); } 70% { transform: translateX(3px); } }

/* the rail */
#rail { position: relative; display: flex; flex-direction: column; padding: 28px 18px 20px; background: linear-gradient(180deg, rgba(0, 0, 0, .3), rgba(0, 0, 0, .12)); border-right: 1px solid var(--line); overflow: hidden; }
#rail::before { content: ''; position: absolute; left: -200px; bottom: -200px; width: 480px; height: 480px; border-radius: 50%; background: repeating-radial-gradient(circle, transparent 0 34px, rgba(244, 184, 71, .055) 34px 35px); pointer-events: none; }
.brand { position: relative; display: flex; align-items: center; gap: 13px; padding: 0 8px 24px; }
.brand svg { width: 40px; height: 40px; color: var(--amber); filter: drop-shadow(0 0 10px rgba(244, 184, 71, .35)); }
.brand b { display: block; font-size: 22px; font-weight: 800; letter-spacing: .02em; }
.brand span { display: block; margin-top: 1px; font-size: 13px; color: var(--faint); letter-spacing: .08em; text-transform: uppercase; }
.status { position: relative; display: flex; gap: 15px; align-items: center; padding: 15px 16px; margin-bottom: 22px; border-radius: 15px; background: rgba(255, 255, 255, .035); border: 1px solid var(--line); }
.orb { position: relative; flex: none; width: 14px; height: 14px; border-radius: 50%; background: var(--c); box-shadow: 0 0 12px var(--c); }
.orb::before, .orb::after { content: ''; position: absolute; inset: 0; border-radius: 50%; border: 2px solid var(--c); opacity: 0; }
.status.live .orb::before { animation: ping 2.4s ease-out infinite; }
.status.live .orb::after { animation: ping 2.4s ease-out 1.2s infinite; }
.status b { display: block; font-size: 16px; font-weight: 700; }
.status span { display: block; max-width: 170px; margin-top: 2px; font-size: 13px; color: var(--dim); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.s-alone { --c: #6e807b; } .s-hosting { --c: var(--amber); } .s-joining { --c: var(--blue); } .s-joined { --c: var(--green); }
.tabs { position: relative; display: flex; flex-direction: column; gap: 6px; }
.tab { position: relative; display: flex; align-items: center; gap: 14px; height: 54px; padding: 0 16px; border: 0; border-radius: 13px; background: transparent; color: var(--dim); font-size: 17px; font-weight: 600; text-align: left; cursor: pointer; transition: background .15s, color .15s; }
.tab svg { flex: none; width: 22px; height: 22px; }
.tab:hover { background: rgba(255, 255, 255, .045); color: var(--text); }
.tab.on { background: linear-gradient(90deg, rgba(244, 184, 71, .17), rgba(244, 184, 71, .03)); color: var(--text); }
.tab.on svg { color: var(--amber); }
.tab.on::before { content: ''; position: absolute; left: -18px; top: 12px; bottom: 12px; width: 4px; border-radius: 0 4px 4px 0; background: var(--amber); box-shadow: 0 0 12px var(--amber); }
.tab em { margin-left: auto; min-width: 26px; height: 24px; padding: 0 8px; border-radius: 12px; background: rgba(255, 255, 255, .08); color: var(--text); font-style: normal; font-size: 13px; font-weight: 700; line-height: 24px; text-align: center; }
.tab.on em { background: var(--amber); color: #1d1404; }
.foot { position: relative; margin-top: auto; display: flex; align-items: center; justify-content: space-between; gap: 10px; padding: 16px 6px 0; border-top: 1px solid var(--line); }
.key { font-size: 13px; color: var(--faint); }
.key kbd { display: inline-block; margin-left: 6px; padding: 2px 8px; border-radius: 6px; border: 1px solid var(--line2); background: rgba(255, 255, 255, .05); color: var(--dim); font: 600 12px var(--mono); }
.closer { display: inline-flex; align-items: center; gap: 8px; height: 38px; padding: 0 14px; border-radius: 11px; border: 1px solid var(--line2); background: rgba(255, 255, 255, .04); color: var(--dim); font-size: 14px; font-weight: 600; cursor: pointer; }
.closer:hover { background: rgba(255, 255, 255, .09); color: var(--text); }
.closer svg { width: 16px; height: 16px; }

/* the main side */
#main { position: relative; display: flex; flex-direction: column; min-width: 0; min-height: 0; }
#head { display: flex; align-items: flex-end; justify-content: space-between; gap: 20px; padding: 34px 44px 22px; }
#head h1 { margin: 0; font-size: 34px; font-weight: 800; letter-spacing: .01em; }
#head p { margin: 6px 0 0; font-size: 16px; color: var(--dim); }
#body { flex: 1; min-height: 0; overflow-y: auto; padding: 4px 44px 40px; }
#body::-webkit-scrollbar { width: 10px; }
#body::-webkit-scrollbar-thumb { border-radius: 5px; background: rgba(255, 255, 255, .1); border: 2px solid transparent; background-clip: padding-box; }
.cols { display: grid; grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr); gap: 22px; align-items: start; }
.cols > .card + .card { margin-top: 0; }
.card { position: relative; padding: 24px; border-radius: 17px; background: linear-gradient(180deg, rgba(255, 255, 255, .045), rgba(255, 255, 255, .018)); border: 1px solid var(--line); }
.card + .card, .card + .btn, .stack > * + * { margin-top: 18px; }
.card h3 { display: flex; align-items: center; gap: 10px; margin: 0 0 18px; font-size: 14px; font-weight: 700; letter-spacing: .12em; text-transform: uppercase; color: var(--dim); }
.card h3 svg { width: 18px; height: 18px; color: var(--faint); }
.card h3 .count { margin-left: auto; letter-spacing: 0; text-transform: none; color: var(--faint); font-weight: 600; }
.hint { margin: 9px 0 0; font-size: 13px; line-height: 1.55; color: var(--faint); }

/* buttons */
.btn { display: inline-flex; align-items: center; justify-content: center; gap: 10px; height: 46px; padding: 0 22px; border-radius: 12px; border: 1px solid transparent; font-size: 16px; font-weight: 700; white-space: nowrap; cursor: pointer; transition: transform .08s, background .15s, box-shadow .15s, border-color .15s, color .15s; }
.btn svg { width: 20px; height: 20px; flex: none; }
.btn:active:not(:disabled) { transform: translateY(1px); }
.btn:disabled { opacity: .4; cursor: default; }
.btn.primary { background: linear-gradient(180deg, #ffcd66, #f0a92e); color: #1d1404; box-shadow: 0 6px 20px rgba(244, 184, 71, .25), inset 0 1px 0 rgba(255, 255, 255, .45); }
.btn.primary:hover:not(:disabled) { box-shadow: 0 8px 30px rgba(244, 184, 71, .42), inset 0 1px 0 rgba(255, 255, 255, .45); }
.btn.ghost { background: rgba(255, 255, 255, .045); border-color: var(--line2); color: var(--text); }
.btn.ghost:hover:not(:disabled) { background: rgba(255, 255, 255, .09); }
.btn.blue { background: rgba(108, 196, 224, .12); border-color: rgba(108, 196, 224, .4); color: #a9e3f5; }
.btn.blue:hover:not(:disabled) { background: rgba(108, 196, 224, .22); }
.btn.danger { background: rgba(239, 106, 91, .1); border-color: rgba(239, 106, 91, .4); color: #ff9e91; }
.btn.danger:hover:not(:disabled) { background: rgba(239, 106, 91, .2); }
.btn.danger.armed { background: var(--red); border-color: var(--red); color: #fff; animation: nudge .28s; }
.big { height: 64px; padding: 0 36px; border-radius: 17px; font-size: 20px; }
.big svg { width: 24px; height: 24px; }
.wide { width: 100%; }
.sm { height: 38px; padding: 0 15px; border-radius: 10px; font-size: 14px; }
.sm svg { width: 17px; height: 17px; }
.icon-btn { flex: none; display: inline-grid; place-items: center; width: 38px; height: 38px; border-radius: 10px; border: 0; background: transparent; color: var(--faint); cursor: pointer; }
.icon-btn:hover { background: rgba(255, 255, 255, .07); color: var(--text); }
.icon-btn svg { width: 18px; height: 18px; }

/* text boxes */
.field { display: block; }
.field + .field, .hint + .field { margin-top: 18px; }
.field > span { display: block; margin-bottom: 8px; font-size: 13px; font-weight: 700; letter-spacing: .08em; text-transform: uppercase; color: var(--dim); }
.box { position: relative; display: flex; align-items: center; height: 52px; border-radius: 13px; background: rgba(0, 0, 0, .34); border: 1px solid var(--line2); transition: border-color .15s, box-shadow .15s; }
.box:focus-within { border-color: rgba(244, 184, 71, .7); box-shadow: 0 0 0 4px rgba(244, 184, 71, .12); }
.box.bad { border-color: var(--red); box-shadow: 0 0 0 4px rgba(239, 106, 91, .12); }
.box > svg { flex: none; width: 18px; height: 18px; margin-left: 16px; color: var(--faint); }
.box input { flex: 1; min-width: 0; height: 100%; padding: 0 14px; border: 0; outline: 0; background: transparent; color: var(--text); font: inherit; font-size: 17px; }
.box input::placeholder { color: #5b6c68; }
.box input.mono { font-family: var(--mono); font-size: 18px; letter-spacing: .02em; }
.box .icon-btn { margin-right: 7px; }
.pair { display: grid; grid-template-columns: 160px minmax(0, 1fr); gap: 16px; }
.pair .field + .field { margin-top: 0; }

/* the address readout */
.addr-label { display: flex; align-items: center; gap: 8px; margin: 22px 0 10px; font-size: 13px; font-weight: 700; letter-spacing: .1em; text-transform: uppercase; color: var(--dim); }
.addr-label.first { margin-top: 0; }
.addr-label svg { width: 16px; height: 16px; }
.lcd { position: relative; display: flex; align-items: center; gap: 14px; min-height: 68px; padding: 0 11px 0 22px; border-radius: 15px; background: radial-gradient(ellipse at 30% 0%, #11261b, #07100c 72%); border: 1px solid rgba(140, 240, 170, .17); box-shadow: inset 0 2px 14px rgba(0, 0, 0, .6); overflow: hidden; }
.lcd::after { content: ''; position: absolute; inset: 0; background: repeating-linear-gradient(0deg, rgba(255, 255, 255, .025) 0 1px, transparent 1px 3px); pointer-events: none; }
.lcd + .lcd { margin-top: 10px; }
.lcd-text { flex: 1; min-width: 0; font-family: var(--mono); font-size: 28px; color: #a8f7c1; text-shadow: 0 0 14px rgba(120, 240, 160, .45); letter-spacing: .03em; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.lcd.quiet .lcd-text { font-family: inherit; font-size: 17px; color: #5f8a6e; text-shadow: none; letter-spacing: 0; }
.lcd.quiet.bad .lcd-text { color: #d99087; }
.lcd .spin { width: 20px; height: 20px; border-radius: 50%; border: 2px solid rgba(168, 247, 193, .25); border-top-color: #a8f7c1; animation: spin .8s linear infinite; }
.copy { position: relative; z-index: 1; flex: none; display: inline-flex; align-items: center; gap: 8px; height: 46px; padding: 0 17px; border-radius: 11px; border: 1px solid rgba(140, 240, 170, .24); background: rgba(140, 240, 170, .07); color: #c2f6d2; font-size: 15px; font-weight: 700; cursor: pointer; transition: background .15s, color .15s; }
.copy:hover { background: rgba(140, 240, 170, .15); }
.copy.done { background: #7be3a0; border-color: #7be3a0; color: #06210f; }
.copy svg { width: 18px; height: 18px; }

/* the beacon */
.hero { display: flex; flex-direction: column; align-items: center; padding: 50px 40px 46px; text-align: center; overflow: hidden; }
.beacon { position: relative; isolation: isolate; display: grid; place-items: center; width: 156px; height: 156px; margin-bottom: 26px; --glow: rgba(244, 184, 71, .34); }
.beacon::before { content: ''; position: absolute; inset: 0; z-index: -1; border-radius: 50%; background: radial-gradient(circle, var(--glow) 0%, transparent 70%); }
.beacon i { position: absolute; inset: 0; border-radius: 50%; border: 2px solid rgba(244, 184, 71, .5); opacity: 0; animation: wave 3s ease-out infinite; }
.beacon i:nth-child(2) { animation-delay: 1s; }
.beacon i:nth-child(3) { animation-delay: 2s; }
.beacon span { position: relative; display: grid; place-items: center; width: 86px; height: 86px; border-radius: 50%; background: radial-gradient(circle at 35% 30%, #ffd77d, #e09a1e); color: #2a1a02; box-shadow: inset 0 -4px 10px rgba(0, 0, 0, .2); }
.beacon span svg { width: 42px; height: 42px; }
.beacon.quiet { --glow: transparent; }
.beacon.quiet i { border-color: rgba(161, 179, 173, .22); animation-duration: 4.5s; }
.beacon.quiet span { background: radial-gradient(circle at 35% 30%, #3b4b50, #1f2a2e); color: var(--dim); box-shadow: none; }
.beacon.blue { --glow: rgba(108, 196, 224, .3); }
.beacon.blue i { border-color: rgba(108, 196, 224, .5); }
.beacon.blue span { background: radial-gradient(circle at 35% 30%, #a8e6f7, #3fa7c9); color: #06222c; }
.hero h2, .connect h2 { margin: 0; font-size: 30px; font-weight: 800; }
.hero p { max-width: 470px; margin: 12px 0 30px; font-size: 17px; line-height: 1.6; color: var(--dim); }
.why { display: flex; align-items: center; gap: 10px; margin-top: 20px; padding: 12px 16px; border-radius: 12px; background: rgba(239, 106, 91, .08); border: 1px solid rgba(239, 106, 91, .25); color: #ffb3a8; font-size: 15px; text-align: left; }
.why svg { flex: none; width: 18px; height: 18px; }

/* seats */
.seat-count { display: flex; align-items: baseline; gap: 10px; }
.seat-count b { font-size: 60px; font-weight: 900; line-height: 1; }
.seat-count span { font-size: 24px; font-weight: 700; color: var(--faint); }
.seats { display: flex; flex-wrap: wrap; gap: 10px; margin: 18px 0 8px; }
.seats i { width: 40px; height: 40px; border-radius: 12px; border: 2px dashed rgba(161, 179, 173, .28); }
.seats i.on { border: 0; background: linear-gradient(180deg, #8af0b0, #4fc785); box-shadow: 0 0 16px rgba(111, 220, 156, .35); }
.seat-note { font-size: 14px; color: var(--dim); }

/* Steam */
.steam-row { display: flex; align-items: center; gap: 18px; }
.steam-row .ico { flex: none; display: grid; place-items: center; width: 54px; height: 54px; border-radius: 15px; background: linear-gradient(180deg, rgba(108, 196, 224, .26), rgba(108, 196, 224, .08)); color: var(--blue); }
.steam-row .ico svg { width: 28px; height: 28px; }
.steam-row.off .ico { background: rgba(255, 255, 255, .05); color: var(--faint); }
.steam-row p { flex: 1; margin: 0; font-size: 15px; line-height: 1.55; color: var(--dim); }

/* people */
.av { position: relative; flex: none; display: grid; place-items: center; width: 52px; height: 52px; border-radius: 15px; overflow: hidden; background: linear-gradient(145deg, hsl(var(--h), 55%, 48%), hsl(calc(var(--h) + 40), 60%, 30%)); box-shadow: inset 0 1px 0 rgba(255, 255, 255, .25); }
.av b { font-size: 20px; font-weight: 800; color: rgba(255, 255, 255, .95); text-shadow: 0 1px 2px rgba(0, 0, 0, .35); }
.av img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
.av.sm { width: 40px; height: 40px; border-radius: 12px; }
.av.sm b { font-size: 16px; }
.hosts, .recent, .plist, .bag-friends { display: flex; flex-direction: column; gap: 10px; }
.host-card { display: flex; align-items: center; gap: 16px; padding: 12px 12px 12px 14px; border-radius: 15px; background: rgba(0, 0, 0, .2); border: 1px solid var(--line); transition: border-color .15s, background .15s; }
.host-card:hover { border-color: rgba(108, 196, 224, .35); background: rgba(108, 196, 224, .05); }
.grow { flex: 1; min-width: 0; }
.grow b { display: block; font-size: 17px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.grow span { display: block; margin-top: 3px; font-size: 13px; color: var(--faint); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.grow span.mono { font-family: var(--mono); }
.ver { display: flex !important; align-items: baseline; gap: 7px; font-weight: 600; white-space: normal !important; line-height: 1.35; }
.ver::before { content: ''; flex: none; width: 7px; height: 7px; border-radius: 50%; background: currentColor; transform: translateY(-1px); }
.host-card .btn, .recent-row .btn { flex: none; }
.ver.ok { color: var(--green) !important; }
.ver.bad { color: #ffb3a8 !important; }
.recent-row { display: flex; align-items: center; gap: 14px; padding: 9px 8px 9px 10px; border-radius: 13px; background: rgba(0, 0, 0, .18); border: 1px solid var(--line); }
.rc-ico { flex: none; display: grid; place-items: center; width: 40px; height: 40px; border-radius: 11px; background: rgba(255, 255, 255, .05); color: var(--dim); }
.rc-ico svg { width: 20px; height: 20px; }
.rc-ico.steam { background: rgba(108, 196, 224, .1); color: var(--blue); }
.recent-wrap { margin-top: 26px; }
.sub-head { display: flex; align-items: center; gap: 10px; margin: 0 0 12px; font-size: 13px; font-weight: 700; letter-spacing: .1em; text-transform: uppercase; color: var(--dim); }

/* the radar */
.radar-wrap { display: flex; flex-direction: column; align-items: center; padding: 24px 10px 12px; text-align: center; }
.radar { position: relative; width: 176px; height: 176px; margin-bottom: 24px; border-radius: 50%; background: radial-gradient(circle, rgba(108, 196, 224, .09), rgba(108, 196, 224, .02) 70%); border: 1px solid rgba(108, 196, 224, .26); overflow: hidden; }
.radar::before, .radar::after { content: ''; position: absolute; border-radius: 50%; border: 1px solid rgba(108, 196, 224, .17); }
.radar::before { inset: 29px; }
.radar::after { inset: 60px; }
.radar .cross { position: absolute; inset: 0; background: linear-gradient(90deg, transparent calc(50% - .5px), rgba(108, 196, 224, .18) 50%, transparent calc(50% + .5px)), linear-gradient(0deg, transparent calc(50% - .5px), rgba(108, 196, 224, .18) 50%, transparent calc(50% + .5px)); }
.radar .sweep { position: absolute; inset: 0; border-radius: 50%; background: conic-gradient(from 0deg, rgba(108, 196, 224, .5), rgba(108, 196, 224, 0) 26%, transparent); animation: spin 3.2s linear infinite; }
.radar .dot { position: absolute; left: 50%; top: 50%; width: 10px; height: 10px; margin: -5px; border-radius: 50%; background: var(--blue); box-shadow: 0 0 12px var(--blue); }
.radar-wrap.off .radar { filter: grayscale(1); opacity: .5; }
.radar-wrap.off .sweep { animation: none; display: none; }
.radar-wrap b { font-size: 18px; }
.radar-wrap span { max-width: 330px; margin-top: 7px; font-size: 14px; line-height: 1.5; color: var(--faint); }

/* joining */
.connect { display: flex; flex-direction: column; align-items: center; max-width: 660px; margin: 26px auto 0; text-align: center; }
.steps { display: flex; width: 100%; margin: 34px 0 24px; padding: 0; list-style: none; }
.steps li { position: relative; flex: 1; display: flex; flex-direction: column; align-items: center; gap: 11px; color: var(--faint); font-size: 15px; font-weight: 600; }
.steps li::before { content: ''; position: absolute; top: 20px; left: -50%; right: 50%; height: 2px; background: var(--line2); }
.steps li:first-child::before { display: none; }
.steps li i { position: relative; z-index: 1; display: grid; place-items: center; width: 42px; height: 42px; border-radius: 50%; background: #18232a; border: 2px solid var(--line2); font-style: normal; font-weight: 800; }
.steps li i svg { width: 20px; height: 20px; }
.steps li.done { color: var(--dim); }
.steps li.done i { background: var(--green); border-color: var(--green); color: #06210f; }
.steps li.done::before, .steps li.now::before { background: var(--green); }
.steps li.now { color: var(--text); }
.steps li.now i { border-color: var(--amber); color: var(--amber); box-shadow: 0 0 0 6px rgba(244, 184, 71, .12); }
.steps em { font-style: normal; font-family: var(--mono); color: var(--amber); }
.bar { width: 100%; height: 10px; border-radius: 6px; background: rgba(255, 255, 255, .06); overflow: hidden; }
.bar i { display: block; height: 100%; border-radius: 6px; background: linear-gradient(90deg, #f0a92e, #ffd77d); box-shadow: 0 0 14px rgba(244, 184, 71, .5); transition: width .45s ease; }
.connect .btn { margin-top: 30px; }
.connect .again { margin-top: 18px; display: flex; align-items: center; gap: 12px; font-size: 17px; color: var(--blue); }
.connect .again .spin { width: 22px; height: 22px; border-radius: 50%; border: 3px solid rgba(108, 196, 224, .25); border-top-color: var(--blue); animation: spin .8s linear infinite; }
.joined { display: flex; align-items: center; gap: 22px; }
.joined .grow b { font-size: 22px; white-space: normal; }
.joined .grow span { font-size: 15px; white-space: normal; }
.err { display: flex; align-items: flex-start; gap: 12px; margin-bottom: 18px; padding: 14px 16px; border-radius: 13px; background: rgba(239, 106, 91, .1); border: 1px solid rgba(239, 106, 91, .35); color: #ffbbb1; font-size: 15px; line-height: 1.45; }
.err svg { flex: none; width: 20px; height: 20px; margin-top: 1px; }

/* players */
.player { display: grid; grid-template-columns: 52px minmax(0, 1fr) 150px 112px 184px 96px; align-items: center; gap: 18px; padding: 14px 18px; border-radius: 17px; background: linear-gradient(180deg, rgba(255, 255, 255, .042), rgba(255, 255, 255, .015)); border: 1px solid var(--line); }
.player.me { border-color: rgba(244, 184, 71, .3); }
.p-name { display: flex; align-items: center; gap: 10px; min-width: 0; }
.p-name b { font-size: 18px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.badge { flex: none; padding: 3px 9px; border-radius: 7px; font-size: 12px; font-weight: 800; letter-spacing: .06em; text-transform: uppercase; }
.badge.host { background: rgba(244, 184, 71, .16); color: var(--amber); }
.badge.me { background: rgba(255, 255, 255, .08); color: var(--dim); }
.p-where { display: flex; align-items: center; gap: 6px; min-height: 22px; margin-top: 5px; font-size: 14px; color: var(--faint); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.p-where svg { flex: none; width: 14px; height: 14px; }
.p-where .badge + svg, .p-where .badge + .badge { margin-left: 4px; }
.p-where > span:last-child { min-width: 0; overflow: hidden; text-overflow: ellipsis; }
.live { display: inline-flex; align-items: center; gap: 9px; font-size: 15px; font-weight: 600; color: var(--green); }
.live i { width: 8px; height: 8px; border-radius: 50%; background: currentColor; box-shadow: 0 0 10px currentColor; animation: breathe 2.2s infinite; }
.p-join span { display: block; margin-bottom: 7px; font-size: 13px; font-weight: 600; color: var(--blue); }
.p-join .bar { height: 6px; }
.p-join .bar i { background: linear-gradient(90deg, #3fa7c9, #8fdcf2); box-shadow: none; }
.p-ping { display: flex; align-items: center; gap: 10px; font-family: var(--mono); font-size: 15px; color: var(--dim); }
.sig { display: inline-flex; align-items: flex-end; gap: 3px; height: 20px; }
.sig i { width: 5px; border-radius: 2px; background: rgba(255, 255, 255, .12); }
.sig i:nth-child(1) { height: 6px; } .sig i:nth-child(2) { height: 10px; } .sig i:nth-child(3) { height: 15px; } .sig i:nth-child(4) { height: 20px; }
.sig.good i.on { background: var(--green); } .sig.ok i.on { background: var(--amber); } .sig.bad i.on { background: var(--red); }
.pill { display: inline-flex; align-items: center; gap: 8px; height: 34px; padding: 0 14px; border-radius: 17px; border: 1px solid var(--line2); background: transparent; color: var(--dim); font-size: 14px; font-weight: 600; white-space: nowrap; }
.pill svg { width: 16px; height: 16px; }
.pill.same { color: var(--green); border-color: rgba(111, 220, 156, .3); }
.pill.diff { color: var(--amber); border-color: rgba(244, 184, 71, .42); cursor: pointer; }
.pill.diff:hover, .pill.diff.open { background: rgba(244, 184, 71, .1); }
.p-act { display: flex; justify-content: flex-end; }
.mods-detail { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 22px; margin: -2px 0 4px 70px; padding: 18px 22px; border-radius: 15px; background: rgba(0, 0, 0, .24); border: 1px solid var(--line); }
.mods-detail h4 { margin: 0 0 10px; font-size: 12px; font-weight: 700; letter-spacing: .1em; text-transform: uppercase; color: var(--dim); }
.mods-detail ul { margin: 0; padding: 0; list-style: none; }
.mods-detail li { display: flex; justify-content: space-between; gap: 10px; padding: 5px 0; font-size: 14px; border-bottom: 1px solid var(--line); }
.mods-detail li:last-child { border-bottom: 0; }
.mods-detail li span { color: var(--dim); font-family: var(--mono); font-size: 13px; white-space: nowrap; }
.mods-detail .none { color: var(--faint); font-size: 14px; }

/* bags */
.bags { display: grid; grid-template-columns: 300px minmax(0, 1fr); gap: 22px; align-items: start; }
.bf { display: flex; align-items: center; gap: 12px; padding: 10px 14px 10px 10px; border-radius: 15px; border: 1px solid var(--line); background: rgba(0, 0, 0, .18); color: var(--text); text-align: left; cursor: pointer; transition: background .15s, border-color .15s; }
.bf:hover { background: rgba(255, 255, 255, .05); }
.bf.on { border-color: rgba(244, 184, 71, .55); background: rgba(244, 184, 71, .08); }
.bf em { font-style: normal; font-family: var(--mono); font-size: 14px; color: var(--dim); }
.chip { display: inline-flex !important; align-items: center; gap: 6px; font-size: 12px !important; font-weight: 700; letter-spacing: .06em; text-transform: uppercase; }
.chip::before { content: ''; width: 7px; height: 7px; border-radius: 50%; background: currentColor; }
.chip.online { color: var(--green) !important; } .chip.away { color: var(--amber) !important; } .chip.saved { color: var(--blue) !important; }
.bag-top { display: flex; align-items: center; gap: 16px; margin-bottom: 18px; }
.bag-top .grow b { font-size: 22px; }
.send-to { display: flex; align-items: center; gap: 12px; margin-bottom: 18px; }
.send-to > span { flex: none; font-size: 13px; font-weight: 700; letter-spacing: .08em; text-transform: uppercase; color: var(--dim); }
.targets { display: flex; flex-wrap: wrap; gap: 8px; max-height: 92px; overflow-y: auto; }
.target { display: inline-flex; align-items: center; gap: 7px; height: 36px; padding: 0 14px; border-radius: 18px; border: 1px solid var(--line2); background: transparent; color: var(--dim); font-size: 14px; font-weight: 600; cursor: pointer; }
.target svg { width: 15px; height: 15px; }
.target:hover { color: var(--text); background: rgba(255, 255, 255, .05); }
.target.on { background: var(--amber); border-color: var(--amber); color: #1d1404; }
.tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(112px, 1fr)); gap: 12px; }
.tile { position: relative; display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 14px 8px 10px; border-radius: 15px; border: 1px solid var(--line); background: radial-gradient(circle at 50% 32%, rgba(255, 255, 255, .075), rgba(0, 0, 0, .16) 72%); color: var(--text); cursor: pointer; overflow: hidden; transition: transform .12s, border-color .12s; }
.tile:hover { transform: translateY(-2px); border-color: rgba(244, 184, 71, .6); }
.ti-img { display: grid; place-items: center; width: 64px; height: 64px; }
.ti-img img { max-width: 64px; max-height: 64px; }
.ti-img svg { width: 38px; height: 38px; color: var(--faint); }
.ti-count { position: absolute; top: 8px; right: 10px; font-family: var(--mono); font-size: 14px; font-weight: 700; text-shadow: 0 1px 3px #000; }
.ti-name { width: 100%; font-size: 13px; color: var(--dim); text-align: center; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.ti-take { position: absolute; left: 0; right: 0; bottom: 0; display: flex; align-items: center; justify-content: center; gap: 6px; height: 34px; background: rgba(244, 184, 71, .92); color: #1d1404; font-size: 13px; font-weight: 800; transform: translateY(100%); transition: transform .14s; }
.ti-take svg { width: 16px; height: 16px; }
.tile:hover .ti-take { transform: none; }
.bag-note { display: flex; align-items: center; gap: 10px; margin-top: 18px; font-size: 14px; color: var(--faint); }
.bag-note svg { flex: none; width: 17px; height: 17px; }

/* skins */
.skin-ask { display: flex; align-items: center; gap: 12px; margin-bottom: 18px; padding: 14px 18px; border-radius: 13px; background: rgba(244, 184, 71, .08); border: 1px solid rgba(244, 184, 71, .32); color: #ffd98f; font-size: 16px; font-weight: 600; }
.skin-ask svg { flex: none; width: 20px; height: 20px; }
.skins { display: grid; grid-template-columns: repeat(auto-fill, minmax(132px, 1fr)); gap: 14px; }
.skin { position: relative; display: flex; flex-direction: column; align-items: center; gap: 10px; padding: 12px 10px; border-radius: 16px; border: 1px solid var(--line); background: radial-gradient(circle at 50% 30%, rgba(255, 255, 255, .07), rgba(0, 0, 0, .16) 72%); color: var(--text); cursor: pointer; transition: transform .12s, border-color .12s, background .12s; }
.skin:hover { transform: translateY(-2px); border-color: rgba(244, 184, 71, .55); }
.skin.on { border-color: var(--amber); background: rgba(244, 184, 71, .1); box-shadow: 0 0 0 3px rgba(244, 184, 71, .16); }
.sk-img { display: grid; place-items: center; width: 104px; height: 104px; border-radius: 13px; overflow: hidden; background: rgba(0, 0, 0, .28); }
.sk-img img { width: 100%; height: 100%; object-fit: cover; }
.sk-img svg { width: 48px; height: 48px; color: var(--faint); }
.sk-name { display: flex; align-items: center; justify-content: center; width: 100%; min-height: 36px; font-size: 14px; font-weight: 600; line-height: 1.3; text-align: center; color: var(--dim); }
.skin.on .sk-name { color: var(--text); }
.sk-tick { position: absolute; top: 7px; right: 7px; display: grid; place-items: center; width: 26px; height: 26px; border-radius: 50%; background: var(--amber); color: #1d1404; box-shadow: 0 2px 8px rgba(0, 0, 0, .4); }
.sk-tick svg { width: 16px; height: 16px; }

/* empty states and the notice */
.empty { display: flex; flex-direction: column; align-items: center; padding: 64px 20px; text-align: center; color: var(--dim); }
.empty .big-ico { display: grid; place-items: center; width: 92px; height: 92px; margin-bottom: 20px; border-radius: 28px; background: rgba(255, 255, 255, .04); border: 1px solid var(--line); color: var(--faint); }
.empty .big-ico svg { width: 44px; height: 44px; }
.empty b { font-size: 20px; color: var(--text); }
.empty span { max-width: 440px; margin-top: 8px; font-size: 15px; line-height: 1.55; }
#notice { position: absolute; left: 50%; bottom: 26px; padding: 12px 20px; border-radius: 13px; background: #23323a; border: 1px solid var(--line2); box-shadow: 0 12px 30px rgba(0, 0, 0, .5); font-size: 15px; font-weight: 600; white-space: nowrap; opacity: 0; transform: translate(-50%, 20px); pointer-events: none; transition: opacity .2s, transform .2s; }
#notice.show { opacity: 1; transform: translate(-50%, 0); }
#notice.error { background: #3a201d; border-color: rgba(239, 106, 91, .5); color: #ffc4bb; }
`;

  // ---------- the shell ----------
  const host = document.createElement('div');

  host.id = 'slmultiplayer-host';
  host.style.cssText = 'position:fixed;left:0;top:0;right:0;bottom:0;z-index:2147483000;display:none;';

  const root = host.attachShadow({ mode: 'open' });

  root.innerHTML = `<style>${CSS}</style>
<div id="stage">
  <div id="veil" data-act="close"></div>
  <section id="win" aria-label="Multiplayer">
    <nav id="rail"></nav>
    <main id="main"><header id="head"></header><div id="body"></div><div id="notice"></div></main>
  </section>
</div>`;

  const $ = (s) => root.querySelector(s);

  // Clicks, wheels and keys stay in the window, so the game under it never reacts to them.
  ['mousedown', 'mouseup', 'pointerdown', 'pointerup', 'click', 'wheel', 'keydown', 'keyup'].forEach((type) => host.addEventListener(type, (e) => e.stopPropagation()));

  // ---------- state ----------
  const state = {
    view: null,
    tab: 'host',
    isOpen: false,
    avatars: {},
    // Each skin's picture by row, sent once after the Skin tab opens.
    skinPics: {},
    // What the player typed and hasn't sent yet, by field. A box keeps it until the plugin's view says the same.
    drafts: {},
    // The address just copied, which shows a tick for a moment.
    copied: null,
    // The button waiting for its second click (stop hosting, a kick, leaving).
    armed: null,
    showPassword: false,
    // The open bag's items go here: the host's character or a box, by owner id.
    target: null,
    modsOpen: {},
  };
  const timers = {};
  // Fields the plugin keeps: sent when the box is left or Enter is pressed, and after a short pause in typing.
  const KEPT = { name: 'name', password: 'password', port: 'port' };

  const t = (key, vars) => {
    const words = TEXT[state.view && state.view.lang === 'zh' ? 'zh' : 'en'];
    let text = words[key] != null ? words[key] : TEXT.en[key] || key;

    if (vars) Object.keys(vars).forEach((k) => { text = text.split('{' + k + '}').join(String(vars[k])); });

    return text;
  };

  const esc = (value) => String(value == null ? '' : value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', '\'': '&#39;' }[c]));

  // ---------- drawing ----------
  function render() {
    const view = state.view;

    if (!view) return;
    if (state.tab === 'bags' && !view.bags) state.tab = 'players';

    morph($('#rail'), rail(view));
    morph($('#head'), head(view));
    morph($('#body'), body(view));
  }

  function rail(view) {
    const tabs = [
      { id: 'host', icon: ICON.host, label: t('tabHost') },
      { id: 'join', icon: ICON.join, label: t('tabJoin') },
      { id: 'players', icon: ICON.players, label: t('tabPlayers'), count: view.role === 'alone' ? 0 : view.players.length },
    ];

    if (view.bags) tabs.push({ id: 'bags', icon: ICON.bags, label: t('tabBags'), count: view.bags.friends.filter((f) => f.items > 0).length });

    tabs.push({ id: 'skin', icon: ICON.shirt, label: t('tabSkin') });

    return `<div class="brand">${ICON.host}<div><b>${esc(t('brand'))}</b><span>${esc(t('brandSub'))}</span></div></div>
${status(view)}
<div class="tabs">${tabs.map((tab) => `<button class="tab${tab.id === state.tab ? ' on' : ''}" data-act="tab" data-tab="${tab.id}">${tab.icon}<span>${esc(tab.label)}</span>${tab.count ? `<em>${tab.count}</em>` : ''}</button>`).join('')}</div>
<div class="foot"><span class="key">${view.hotkey ? `${esc(t('hotkey'))}<kbd>${esc(view.hotkey)}</kbd>` : esc(t('noHotkey'))}</span><button class="closer" data-act="close">${ICON.x}${esc(t('close'))}</button></div>`;
  }

  function status(view) {
    const hostName = hostOf(view);
    const lines = {
      alone: [t('alone'), t('aloneSub')],
      hosting: [t('hosting'), t('hostingSub', { n: view.host.friends, m: view.host.most })],
      joining: [t('joining'), view.join.progress ? view.join.progress.host : ''],
      joined: [t('joined'), t('joinedSub', { host: hostName })],
    }[view.role] || [view.role, ''];
    const isLive = view.role !== 'alone';

    return `<div class="status s-${esc(view.role)}${isLive ? ' live' : ''}"><i class="orb"></i><div><b>${esc(lines[0])}</b><span>${esc(lines[1])}</span></div></div>`;
  }

  function head(view) {
    const titles = { host: ['tabHost', 'subHost'], join: ['tabJoin', 'subJoin'], players: ['tabPlayers', 'subPlayers'], bags: ['tabBags', 'subBags'], skin: ['tabSkin', 'subSkin'] }[state.tab];
    const canInvite = state.tab === 'players' && view.role === 'hosting' && view.host.steam;

    return `<div><h1>${esc(t(titles[0]))}</h1><p>${esc(t(titles[1]))}</p></div>${canInvite ? `<button class="btn blue" data-act="invite">${ICON.send}${esc(t('invite'))}</button>` : ''}`;
  }

  function body(view) {
    switch (state.tab) {
      case 'join': return joinTab(view);
      case 'players': return playersTab(view);
      case 'bags': return bagsTab(view);
      case 'skin': return skinTab(view.skin);
      default: return hostTab(view);
    }
  }

  // ---------- host ----------
  function hostTab(view) {
    if (view.role === 'joining' || view.role === 'joined') return empty(ICON.host, t('inOther'), '');
    if (view.role === 'hosting') return hostingNow(view.host);

    return hostIdle(view.host);
  }

  function hostIdle(panel) {
    return `<div class="cols">
  <section class="card hero">
    <div class="beacon${panel.canHost ? '' : ' quiet'}"><i></i><i></i><i></i><span>${ICON.host}</span></div>
    <h2>${esc(t('heroTitle'))}</h2>
    <p>${esc(t('heroText'))}</p>
    <button class="btn primary big" data-act="host"${panel.canHost ? '' : ' disabled'}>${ICON.power}${esc(t('startHosting'))}</button>
    ${!panel.canHost && panel.why ? `<div class="why">${ICON.warn}<span>${esc(panel.why)}</span></div>` : ''}
  </section>
  <div class="stack">
    <section class="card">
      <h3>${ICON.lock}${esc(t('settings'))}</h3>
      ${passwordField(panel)}
      <label class="field"><span>${esc(t('port'))}</span><div class="box${timers.badPort ? ' bad' : ''}">${ICON.lan}<input class="mono" data-field="port" inputmode="numeric" maxlength="5" value="${esc(draft('port', panel.port))}"></div></label>
      <p class="hint">${esc(t('portHint'))}</p>
    </section>
    <section class="card">
      <h3>${ICON.players}${esc(t('friends'))}</h3>
      <div class="seat-note"><b>${esc(t('seats', { m: panel.most }))}</b></div>
      <p class="hint">${esc(t('seatsHint'))}</p>
    </section>
  </div>
</div>`;
  }

  function hostingNow(panel) {
    return `<div class="cols">
  <div class="stack">
    <section class="card">
      <h3>${ICON.send}${esc(t('share'))}</h3>
      <div class="addr-label first">${ICON.lan}${esc(t('lan'))}</div>
      ${panel.lan.length ? panel.lan.map((address) => lcd(address)).join('') : `<div class="lcd quiet"><span class="lcd-text">${esc(t('noLan'))}</span></div>`}
      <div class="addr-label">${ICON.globe}${esc(t('internet'))}</div>
      ${internet(panel.public)}
    </section>
    <section class="card">
      <div class="steam-row${panel.steam ? '' : ' off'}"><div class="ico">${ICON.steam}</div><p>${esc(t(panel.steam ? 'steamOn' : 'steamOff'))}</p>${panel.steam ? `<button class="btn blue" data-act="invite">${ICON.send}${esc(t('invite'))}</button>` : ''}</div>
    </section>
  </div>
  <div class="stack">
    <section class="card">
      <h3>${ICON.players}${esc(t('friends'))}</h3>
      <div class="seat-count"><b>${panel.friends}</b><span>/ ${panel.most}</span></div>
      <div class="seats">${seats(panel.friends, panel.most)}</div>
      <div class="seat-note">${esc(t('friendsIn'))}</div>
    </section>
    <section class="card">${passwordField(panel)}</section>
    ${armedButton('stop', 'btn danger wide', ICON.power, t('stopHosting'))}
  </div>
</div>`;
  }

  function passwordField(panel) {
    const shown = state.showPassword;

    return `<label class="field"><span>${esc(t('password'))}</span><div class="box">${ICON.lock}<input data-field="password" type="${shown ? 'text' : 'password'}" placeholder="${esc(t('passwordPh'))}" maxlength="64" value="${esc(draft('password', panel.password))}"><button class="icon-btn" data-act="peek" title="${esc(t('password'))}">${shown ? ICON.eyeOff : ICON.eye}</button></div></label>
<p class="hint">${esc(t('passwordHint'))}</p>`;
  }

  function lcd(address) {
    const isCopied = state.copied === address;

    return `<div class="lcd" data-mk="lcd-${esc(address)}"><span class="lcd-text">${esc(address)}</span><button class="copy${isCopied ? ' done' : ''}" data-act="copy" data-text="${esc(address)}">${isCopied ? ICON.check : ICON.copy}<span>${esc(t(isCopied ? 'copied' : 'copy'))}</span></button></div>`;
  }

  function internet(address) {
    switch (address.state) {
      case 'found': return lcd(address.address);
      case 'looking': return `<div class="lcd quiet"><span class="lcd-text">${esc(t('looking'))}</span><i class="spin"></i></div>`;
      case 'failed': return `<div class="lcd quiet bad"><span class="lcd-text">${esc(address.why)}</span><button class="copy" data-act="lookup">${esc(t('tryAgain'))}</button></div>`;
      default: return `<button class="btn ghost" data-act="lookup">${ICON.globe}${esc(t('showInternet'))}</button><p class="hint">${esc(t('internetNote'))}</p>`;
    }
  }

  function seats(friends, most) {
    let html = '';

    for (let i = 0; i < most; i++) html += `<i class="${i < friends ? 'on' : ''}"></i>`;

    return html;
  }

  // ---------- join ----------
  function joinTab(view) {
    const panel = view.join;

    if (panel.progress) return joining(panel.progress);
    if (view.role === 'joined') return joinedNow(view);
    if (view.role === 'hosting') return empty(ICON.join, t('hostingNow'), '');

    return `<div class="cols">
  <section class="card">
    <h3>${ICON.join}${esc(t('byAddress'))}</h3>
    ${panel.error ? `<div class="err">${ICON.warn}<span>${esc(panel.error)}</span></div>` : ''}
    <label class="field"><span>${esc(t('address'))}</span><div class="box">${ICON.lan}<input class="mono" data-field="address" placeholder="192.168.1.20:27960" maxlength="80" value="${esc(draft('address', panel.address))}"><button class="icon-btn" data-act="paste" title="${esc(t('paste'))}">${ICON.paste}</button></div></label>
    <div class="pair" style="margin-top:18px">
      <label class="field"><span>${esc(t('yourName'))}</span><div class="box"><input data-field="name" placeholder="${esc(t('namePh'))}" maxlength="32" value="${esc(draft('name', panel.name))}"></div></label>
      <label class="field"><span>${esc(t('joinPassword'))}</span><div class="box"><input data-field="joinpw" type="password" placeholder="${esc(t('joinPasswordPh'))}" maxlength="64" value="${esc(draft('joinpw', ''))}"></div></label>
    </div>
    <button class="btn primary big wide" style="margin-top:24px" data-act="join">${ICON.join}${esc(t('join'))}</button>
    ${panel.recent.length ? `<div class="recent-wrap"><div class="sub-head">${esc(t('recent'))}</div><div class="recent">${panel.recent.map(recentRow).join('')}</div></div>` : ''}
  </section>
  <section class="card">
    <h3>${ICON.steam}${esc(t('steamHosts'))}${panel.steamHosts.length ? `<span class="count">${panel.steamHosts.length}</span>` : ''}</h3>
    ${steamHosts(panel)}
  </section>
</div>`;
  }

  function recentRow(recent) {
    const isSteam = !!recent.steamId;

    return `<div class="recent-row" data-mk="rc-${esc(recent.address)}">
  <div class="rc-ico${isSteam ? ' steam' : ''}">${isSteam ? ICON.steam : ICON.lan}</div>
  <div class="grow"><b>${esc(recent.name || recent.address)}</b>${isSteam ? '<span>Steam</span>' : recent.name ? `<span class="mono">${esc(recent.address)}</span>` : ''}</div>
  <button class="btn ghost sm" data-act="joinrecent" data-addr="${esc(recent.address)}" data-steam="${esc(recent.steamId || '')}">${esc(t('join'))}</button>
  <button class="icon-btn" data-act="forget" data-addr="${esc(recent.address)}" title="${esc(t('forget'))}">${ICON.x}</button>
</div>`;
  }

  function steamHosts(panel) {
    if (!panel.steam) return `<div class="radar-wrap off"><div class="radar"><i class="cross"></i><i class="dot"></i></div><b>${esc(t('noSteam'))}</b></div>`;
    if (!panel.steamHosts.length) return `<div class="radar-wrap"><div class="radar"><i class="cross"></i><i class="sweep"></i><i class="dot"></i></div><b>${esc(t('listening'))}</b><span>${esc(t('listeningSub'))}</span></div>`;

    return `<div class="hosts">${panel.steamHosts.map((h) => `<div class="host-card" data-mk="sh-${esc(h.id)}">
  ${avatar(h.id, h.name)}
  <div class="grow"><b>${esc(h.name)}</b><span class="ver ${h.sameVersion ? 'ok' : 'bad'}">${esc(h.sameVersion ? t('sameVersion') : t('hostHas', { v: h.version }))}</span></div>
  <button class="btn primary" data-act="joinsteam" data-id="${esc(h.id)}"${h.sameVersion ? '' : ' disabled'}>${esc(t('join'))}</button>
</div>`).join('')}</div>`;
  }

  function joining(progress) {
    if (progress.step === 'rejoining') {
      return `<div class="connect"><div class="beacon blue"><i></i><i></i><i></i><span>${ICON.join}</span></div><h2>${esc(t('joiningHost', { host: progress.host }))}</h2><div class="again"><i class="spin"></i>${esc(t('rejoining'))}</div><button class="btn ghost" data-act="leave">${esc(t('cancel'))}</button></div>`;
    }

    const order = ['asking', 'receiving', 'loading'];
    const now = order.indexOf(progress.step);
    const part = Math.round(progress.part * 100);
    const steps = [t('stepAsk'), t('stepSave'), t('stepLoad')].map((label, i) => {
      const kind = i < now ? 'done' : i === now ? 'now' : '';
      const extra = i === 1 && i === now ? ` <em>${part}%</em>` : '';

      return `<li class="${kind}"><i>${i < now ? ICON.check : i + 1}</i><span>${esc(label)}${extra}</span></li>`;
    }).join('');
    const filled = now <= 0 ? 4 : now === 1 ? 8 + part * 0.8 : 92;

    return `<div class="connect"><div class="beacon blue"><i></i><i></i><i></i><span>${ICON.join}</span></div><h2>${esc(t('joiningHost', { host: progress.host }))}</h2><ol class="steps">${steps}</ol><div class="bar"><i style="width:${filled.toFixed(1)}%"></i></div><button class="btn ghost" data-act="leave">${esc(t('cancel'))}</button></div>`;
  }

  function joinedNow(view) {
    const name = hostOf(view);

    return `<section class="card joined">${avatar(hostIdOf(view), name)}<div class="grow"><b>${esc(t('joinedTitle', { host: name }))}</b><span>${esc(t('joinedText'))}</span></div>${armedButton('leave', 'btn danger', ICON.leave, t('leave'))}</section>`;
  }

  // ---------- players ----------
  function playersTab(view) {
    if (view.role === 'alone' || !view.players.length) return empty(ICON.players, t('nobody'), t('nobodySub'));

    const canKick = view.role === 'hosting';

    return `<div class="plist">${view.players.map((p) => playerRow(p, canKick)).join('')}</div>`;
  }

  function playerRow(p, canKick) {
    const isPlaying = p.state === 'playing';
    const badges = `${p.isHost ? `<span class="badge host">${esc(t('host'))}</span>` : ''}${p.isMe ? `<span class="badge me">${esc(t('you'))}</span>` : ''}`;
    const place = p.where ? `${ICON.pin}<span>${esc(p.where)}</span>` : '';
    const where = badges || place ? `<div class="p-where">${badges}${place}</div>` : '';
    const stateCell = isPlaying
      ? `<span class="live"><i></i>${esc(t('playing'))}</span>`
      : `<div class="p-join"><span>${esc(t('joiningPart', { p: Math.round(p.part * 100) }))}</span><div class="bar"><i style="width:${(p.part * 100).toFixed(1)}%"></i></div></div>`;
    const ping = p.ping == null ? '' : `${signal(p.ping)}<span>${p.ping} ms</span>`;
    const kick = canKick && !p.isMe && !p.isHost ? armedButton('kick-' + p.id, 'btn danger sm', ICON.x, t('kick'), { id: p.id }, t('kickSure')) : '';
    const isOpen = !!state.modsOpen[p.id];

    return `<div class="player${p.isMe ? ' me' : ''}" data-mk="p-${esc(p.id)}">
  ${avatar(p.id, p.name)}
  <div><div class="p-name"><b>${esc(p.name)}</b></div>${where}</div>
  <div>${stateCell}</div>
  <div class="p-ping">${ping}</div>
  <div>${modsPill(p, isOpen)}</div>
  <div class="p-act">${kick}</div>
</div>${isOpen && p.mods ? modsDetail(p.mods) : ''}`;
  }

  function modsPill(p, isOpen) {
    if (!p.mods) return '';

    const count = p.mods.onlyMine.length + p.mods.onlyTheirs.length + p.mods.different.length;

    if (!count) return `<span class="pill same">${ICON.check}${esc(t('modsSame'))}</span>`;

    return `<button class="pill diff${isOpen ? ' open' : ''}" data-act="mods" data-id="${esc(p.id)}">${ICON.layers}${esc(count === 1 ? t('modsDiff1') : t('modsDiff', { n: count }))}</button>`;
  }

  function modsDetail(mods) {
    const list = (rows, line) => rows.length ? `<ul>${rows.map(line).join('')}</ul>` : `<div class="none">${esc(t('none'))}</div>`;
    const mod = (m) => `<li><b>${esc(m.name)}</b><span>${esc(m.version)}</span></li>`;
    const gap = (g) => `<li><b>${esc(g.name)}</b><span>${esc(g.mine)} / ${esc(g.theirs)}</span></li>`;

    return `<div class="mods-detail">
  <div><h4>${esc(t('onlyMine'))}</h4>${list(mods.onlyMine, mod)}</div>
  <div><h4>${esc(t('onlyTheirs'))}</h4>${list(mods.onlyTheirs, mod)}</div>
  <div><h4>${esc(t('versions'))}</h4>${list(mods.different, gap)}</div>
</div>`;
  }

  function signal(ping) {
    const bars = ping < 60 ? 4 : ping < 120 ? 3 : ping < 220 ? 2 : 1;
    const tone = bars >= 3 ? 'good' : bars === 2 ? 'ok' : 'bad';

    return `<span class="sig ${tone}">${[1, 2, 3, 4].map((i) => `<i class="${i <= bars ? 'on' : ''}"></i>`).join('')}</span>`;
  }

  // ---------- bags ----------
  function bagsTab(view) {
    const bags = view.bags;

    if (!bags) return empty(ICON.bags, t('onlyHost'), '');
    if (!bags.friends.length) return empty(ICON.bags, t('noFriends'), t('noFriendsSub'));

    const open = bags.open;

    return `<div class="bags">
  <div class="bag-friends">${bags.friends.map((f) => `<button class="bf${open && open.name === f.name ? ' on' : ''}" data-act="bag" data-name="${esc(f.name)}" data-mk="bf-${esc(f.name)}">${avatar('', f.name, 'sm')}<div class="grow"><b>${esc(f.name)}</b><span class="chip ${esc(f.state)}">${esc(t(f.state))}</span></div><em>${f.items}</em></button>`).join('')}</div>
  <section class="card">${open ? openBag(open, bags.targets) : empty(ICON.bags, t('pickFriend'), '')}</section>
</div>`;
  }

  function openBag(open, targets) {
    const target = pickTarget(targets);
    const note = open.state === 'online' ? t('noteOnline') : t('noteAway');

    return `<div class="bag-top">${avatar('', open.name)}<div class="grow"><b>${esc(open.name)}</b><span class="chip ${esc(open.state)}">${esc(t(open.state))}</span></div><button class="btn primary" data-act="takeall"${open.items.length && target ? '' : ' disabled'}>${ICON.take}${esc(t('takeAll'))}</button></div>
<div class="send-to"><span>${esc(t('sendTo'))}</span><div class="targets">${targets.map((x) => `<button class="target${x.owner === target ? ' on' : ''}" data-act="target" data-owner="${esc(x.owner)}">${x.isMe ? ICON.user : ICON.box}${esc(x.isMe ? x.name || t('you') : x.name)}</button>`).join('')}</div></div>
${open.items.length ? `<div class="tiles">${open.items.map(tile).join('')}</div>` : `<div class="empty"><span>${esc(t('emptyBag'))}</span></div>`}
<div class="bag-note">${ICON.warn}<span>${esc(note)}</span></div>`;
  }

  function tile(item) {
    const image = item.icon ? `<img src="${esc(WEBUI + item.icon)}" alt="">` : ICON.box;

    return `<button class="tile" data-act="take" data-item="${esc(item.key)}" data-mk="it-${esc(item.key)}" title="${esc(item.name)}"><div class="ti-img">${image}</div>${item.count > 1 ? `<b class="ti-count">x${item.count}</b>` : ''}<span class="ti-name">${esc(item.name)}</span><span class="ti-take">${ICON.take}${esc(t('take'))}</span></button>`;
  }

  function pickTarget(targets) {
    if (!targets.some((x) => x.owner === state.target)) {
      const me = targets.find((x) => x.isMe) || targets[0];

      state.target = me ? me.owner : null;
    }

    return state.target;
  }

  // ---------- skin ----------
  // While the setting is on Ask nothing is picked yet, so no card is marked.
  function skinTab(skin) {
    const chosen = skin.asking ? null : skin.chosen;
    const normal = { id: 0, name: t('skinDefault'), sub: t('skinDefaultSub') };

    return `${skin.asking ? `<div class="skin-ask">${ICON.shirt}<span>${esc(t('skinAsk'))}</span></div>` : ''}
<div class="skins">${[normal].concat(skin.options).map((option) => skinCard(option, option.id === chosen)).join('')}</div>`;
  }

  function skinCard(option, isChosen) {
    const url = state.skinPics[option.id];
    const picture = url ? `<img src="${esc(url)}" alt="">` : option.id ? '' : ICON.user;

    return `<button class="skin${isChosen ? ' on' : ''}" data-act="skin" data-id="${option.id}" data-mk="sk-${option.id}" title="${esc(option.sub || option.name)}"><div class="sk-img">${picture}</div><span class="sk-name">${esc(option.name)}</span>${isChosen ? `<span class="sk-tick">${ICON.check}</span>` : ''}</button>`;
  }

  // ---------- small parts ----------
  function empty(icon, title, text) {
    return `<div class="empty"><div class="big-ico">${icon}</div><b>${esc(title)}</b>${text ? `<span>${esc(text)}</span>` : ''}</div>`;
  }

  function avatar(id, name, size) {
    const url = id ? state.avatars[id] : null;

    return `<span class="av${size ? ' ' + size : ''}" style="--h:${hue(name)}">${url ? `<img src="${esc(url)}" alt="">` : `<b>${esc(initials(name))}</b>`}</span>`;
  }

  // A button that asks for a second click within a few seconds before it does anything.
  function armedButton(id, classes, icon, label, data, sureLabel) {
    const isArmed = state.armed === id;
    const attrs = data ? Object.keys(data).map((k) => ` data-${k}="${esc(data[k])}"`).join('') : '';
    const verb = id.indexOf('kick-') === 0 ? 'kick' : id;

    return `<button class="${classes}${isArmed ? ' armed' : ''}" data-act="${verb}"${attrs}>${icon}${esc(isArmed ? sureLabel || t('sure') : label)}</button>`;
  }

  function initials(name) {
    const words = String(name || '?').trim().split(/\s+/).filter(Boolean);

    if (!words.length) return '?';
    if (/[　-鿿]/.test(words[0][0])) return words[0][0];

    return (words[0][0] + (words.length > 1 ? words[1][0] : '')).toUpperCase();
  }

  function hue(name) {
    let h = 0;

    for (const c of String(name || '')) h = (h * 31 + c.charCodeAt(0)) % 360;

    return h;
  }

  function hostOf(view) {
    const row = view.players.find((p) => p.isHost);

    return row ? row.name : view.join.progress ? view.join.progress.host : '';
  }

  function hostIdOf(view) {
    const row = view.players.find((p) => p.isHost);

    return row ? row.id : '';
  }

  // A box shows what the player typed until the plugin's view catches up, then the view again. The plugin keeps a
  // kept field without spaces at the ends, so the box drops them too once the player leaves it.
  function draft(field, fromView) {
    const typed = state.drafts[field];

    if (typed == null) return fromView;

    if (KEPT[field] && String(fromView) === typed.trim() && !isFocused(field)) {
      delete state.drafts[field];
      return fromView;
    }

    return typed;
  }

  function isFocused(field) {
    const el = root.activeElement;

    return !!(el && el.dataset && el.dataset.field === field);
  }

  // ---------- updating the page in place ----------
  // Swaps in new HTML by changing only what differs, so a box being typed in keeps its text and cursor, and the
  // beacon and radar keep turning instead of starting over twice a second.
  function morph(into, html) {
    const next = document.createElement('div');

    next.innerHTML = html;
    morphChildren(into, next);
  }

  function morphChildren(from, to) {
    const keyed = new Map();

    Array.from(from.children).forEach((child) => { if (child.dataset.mk) keyed.set(child.dataset.mk, child); });

    let current = from.firstChild;

    Array.from(to.childNodes).forEach((next) => {
      const key = next.nodeType === 1 ? next.dataset.mk : null;
      let match = null;

      if (key) {
        match = keyed.get(key) || null;
        keyed.delete(key);
      } else if (current && isSameKind(current, next) && !(current.nodeType === 1 && current.dataset.mk)) {
        match = current;
      }

      if (!match) {
        from.insertBefore(next, current);
        return;
      }

      if (match === current) current = current.nextSibling;
      else from.insertBefore(match, current);

      morphNode(match, next);
    });

    while (current) {
      const after = current.nextSibling;

      from.removeChild(current);
      current = after;
    }
  }

  function isSameKind(a, b) {
    return a.nodeType === b.nodeType && (a.nodeType !== 1 || a.tagName === b.tagName);
  }

  function morphNode(from, to) {
    if (from.nodeType !== 1) {
      if (from.nodeValue !== to.nodeValue) from.nodeValue = to.nodeValue;
      return;
    }

    Array.from(from.attributes).forEach((a) => { if (!to.hasAttribute(a.name)) from.removeAttribute(a.name); });
    Array.from(to.attributes).forEach((a) => { if (from.getAttribute(a.name) !== a.value) from.setAttribute(a.name, a.value); });

    if (from.tagName === 'INPUT') {
      const value = to.getAttribute('value') || '';

      if (root.activeElement !== from && from.value !== value) from.value = value;
      return;
    }

    morphChildren(from, to);
  }

  // ---------- what the player does ----------
  const ACTS = {
    tab: (el) => showTab(el.dataset.tab),
    close: () => send('close'),
    host: () => send('host'),
    stop: () => armThen('stop', () => send('stop')),
    leave: () => (state.view && state.view.role === 'joined' ? armThen('leave', () => send('leave')) : send('leave')),
    kick: (el) => armThen('kick-' + el.dataset.id, () => send('kick', el.dataset.id)),
    copy: (el) => copy(el.dataset.text),
    lookup: () => send('lookup'),
    invite: () => send('invite'),
    paste: () => send('paste'),
    peek: () => { state.showPassword = !state.showPassword; render(); },
    join: () => joinByAddress(),
    joinsteam: (el) => send('joinsteam', el.dataset.id, state.drafts.joinpw || ''),
    joinrecent: (el) => (el.dataset.steam ? send('joinsteam', el.dataset.steam, state.drafts.joinpw || '') : send('join', el.dataset.addr, state.drafts.joinpw || '')),
    forget: (el) => send('forget', el.dataset.addr),
    mods: (el) => { state.modsOpen[el.dataset.id] = !state.modsOpen[el.dataset.id]; render(); },
    bag: (el) => send('bag', el.dataset.name),
    target: (el) => { state.target = el.dataset.owner; render(); },
    take: (el) => { if (state.target) send('take', el.dataset.item, state.target); },
    takeall: () => { if (state.target) send('takeall', state.target); },
    skin: (el) => send('skin', el.dataset.id),
  };

  function showTab(tab) {
    if (tab === state.tab) return;

    state.tab = tab;
    send('tab', tab);
    render();
    $('#body').scrollTop = 0;
  }

  function armThen(id, run) {
    clearTimeout(timers.armed);

    if (state.armed === id) {
      state.armed = null;
      run();
    } else {
      state.armed = id;
      timers.armed = setTimeout(() => { state.armed = null; render(); }, 3000);
    }

    render();
  }

  function copy(text) {
    send('copy', text);
    state.copied = text;
    clearTimeout(timers.copied);
    timers.copied = setTimeout(() => { state.copied = null; render(); }, 1600);
    render();
  }

  function joinByAddress() {
    const address = String(draft('address', state.view ? state.view.join.address : '') || '').trim();

    if (!address) {
      notice(t('needAddress'), 'error');
      return;
    }

    commit('name');
    send('join', address, state.drafts.joinpw || '');
  }

  // Sends a kept field the player changed. A port outside the range goes back to what it was.
  function commit(field) {
    clearTimeout(timers['type-' + field]);

    const typed = state.drafts[field];

    if (typed == null || !state.view) return;

    if (field === 'port') {
      const port = Number(typed);

      if (!/^\d{4,5}$/.test(typed.trim()) || port < 1024 || port > 65535) {
        delete state.drafts.port;
        notice(t('badPort'), 'error');
        render();
        return;
      }

      if (port !== state.view.host.port) send('port', port);
      return;
    }

    const current = field === 'name' ? state.view.join.name : state.view.host.password;
    const kept = typed.trim();

    if (kept !== current) send(field, kept);
  }

  function notice(text, kind) {
    const el = $('#notice');

    el.textContent = text;
    el.className = 'show' + (kind === 'error' ? ' error' : '');
    clearTimeout(timers.notice);
    timers.notice = setTimeout(() => { el.className = kind === 'error' ? 'error' : ''; }, 3200);
  }

  function wire() {
    root.addEventListener('click', (e) => {
      const el = e.target.closest && e.target.closest('[data-act]');

      if (!el || el.disabled || !ACTS[el.dataset.act]) return;

      e.preventDefault();
      ACTS[el.dataset.act](el);
    });
    root.addEventListener('input', (e) => {
      const field = e.target.dataset && e.target.dataset.field;

      if (!field) return;

      state.drafts[field] = e.target.value;

      if (KEPT[field]) {
        clearTimeout(timers['type-' + field]);
        timers['type-' + field] = setTimeout(() => commit(field), field === 'port' ? 1200 : 700);
      }
    });
    root.addEventListener('change', (e) => {
      const field = e.target.dataset && e.target.dataset.field;

      if (field && KEPT[field]) commit(field);
    });
    host.addEventListener('keydown', (e) => {
      const target = e.composedPath()[0];
      const field = target && target.dataset ? target.dataset.field : null;

      if (e.key === 'Escape') {
        send('close');
        return;
      }

      if (e.key !== 'Enter' || !field) return;

      if (field === 'address' || field === 'joinpw') joinByAddress();
      else if (KEPT[field]) target.blur();
    });
    // The game sends keys to the web UI only while it is told a text box is in use, so a focused box says so.
    const isTextBox = (el) => !!(el && el.matches && el.matches('input'));

    host.addEventListener('focusin', (e) => { if (isTextBox(e.composedPath()[0])) send('focus', 1); });
    host.addEventListener('focusout', (e) => { if (isTextBox(e.composedPath()[0])) send('focus', 0); });
    addEventListener('resize', fitStage);
  }

  function fitStage() {
    const scale = Math.min(innerWidth / 1920, innerHeight / 1080);

    $('#stage').style.transform = `scale(${scale}) translate(-50%, -50%)`;
  }

  function replay(el) {
    el.classList.remove('opening');
    void el.offsetWidth;
    el.classList.add('opening');
  }

  // Runs once the Toolkit's page API is there: at once when its script ran first, else when it runs. The stage fills
  // the screen at any size, so the window on it is what follows the UI size.
  function startWithToolkit(api) {
    etk = api;
    etk.addStyle(document, FONTS_ID, FONTS);
    etk.size($('#win'), { mod: 'Multiplayer' });
    send('ready');
  }

  (document.body || document.documentElement).appendChild(host);
  wire();

  // ---------- what the plugin calls ----------
  window.__slmultiplayer = {
    open(view) {
      state.view = view;
      state.tab = view.tab;
      state.armed = null;

      if (!state.isOpen) {
        state.isOpen = true;
        host.style.display = 'block';
        replay($('#win'));
        replay($('#veil'));
      }

      fitStage();
      render();
    },
    update(view) {
      state.view = view;
      if (state.isOpen) render();
    },
    close() {
      state.isOpen = false;
      if (root.activeElement && root.activeElement.blur) root.activeElement.blur();
      host.style.display = 'none';
    },
    avatar(id, url) {
      state.avatars[id] = url;
      if (state.isOpen) render();
    },
    // All the pictures come in the same frame, so they draw once after the last one.
    skinPic(id, url) {
      state.skinPics[id] = url;
      clearTimeout(timers.skinPics);
      if (state.isOpen) timers.skinPics = setTimeout(render, 20);
    },
    pasted(text) {
      state.drafts.address = String(text || '').trim();
      if (state.isOpen) render();
    },
    notice(text, kind) {
      if (state.isOpen) notice(text, kind);
    },
  };

  (window.ExiledToolkitReady = window.ExiledToolkitReady || []).push(startWithToolkit);
})();
