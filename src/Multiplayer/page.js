// The Multiplayer window, drawn over the game's web UI in Root.html with the look the mods share (window.ExiledLook).
// The plugin sends the whole view (open, update) and this page draws it. Every button sends a short message back,
// and the plugin does the work. Nothing here changes the game by itself.
(function () {
  if (window.__slmultiplayer) return;

  const PREFIX = 'slmod|multiplayer|';
  // The name the Toolkit's UI size setting knows this window by.
  const UI_SIZE_NAME = 'Multiplayer';
  const STYLE_ID = 'slmultiplayer-style';
  const look = window.ExiledLook;
  // Exiled's Toolkit's page API, once its script has run (see startWithToolkit).
  let etk = null;
  // Each argument is URI-encoded, so a password or a name can hold any character, a bar included.
  const send = (verb, ...args) => {
    if (etk) etk.send(PREFIX, [verb].concat(args.map((a) => encodeURIComponent(String(a)))).join('|'));
  };

  // ---------- icons ----------
  const svg = (paths) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
  const ICON = {
    host: svg('<circle cx="12" cy="12" r="2"/><path d="M8.5 15.5a5 5 0 0 1 0-7M15.5 8.5a5 5 0 0 1 0 7M5.6 18.4a9 9 0 0 1 0-12.8M18.4 5.6a9 9 0 0 1 0 12.8"/>'),
    join: svg('<path d="M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4"/><path d="M4 12h11M11 8l4 4-4 4"/>'),
    players: svg('<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><path d="M16 4.5a3.5 3.5 0 0 1 0 7M18 14a6 6 0 0 1 3.5 6"/>'),
    bags: svg('<path d="M6 10a6 6 0 0 1 12 0v9a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2z"/><path d="M9 6.5V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v1.5"/><path d="M9 14h6v3H9z"/>'),
    check: svg('<path d="M5 12.5l4.5 4.5L19 7.5"/>'),
    eye: svg('<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>'),
    eyeOff: svg('<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/><path d="M4 4l16 16"/>'),
    globe: svg('<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>'),
    lan: svg('<rect x="9" y="3" width="6" height="5" rx="1"/><rect x="3" y="16" width="6" height="5" rx="1"/><rect x="15" y="16" width="6" height="5" rx="1"/><path d="M12 8v4M6 16v-2h12v2"/>'),
    power: svg('<path d="M12 3v9"/><path d="M6.3 7.5a8 8 0 1 0 11.4 0"/>'),
    warn: svg('<path d="M12 3l10 18H2z"/><path d="M12 10v5M12 18v.5"/>'),
    user: svg('<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>'),
    box: svg('<path d="M3 7l9-4 9 4v10l-9 4-9-4z"/><path d="M3 7l9 4 9-4M12 11v10"/>'),
    steam: svg('<circle cx="12" cy="12" r="9"/><circle cx="15" cy="10" r="2.5"/><path d="M3.5 14.5l6 2.5M9.5 17a2 2 0 1 0 0-.1"/>'),
    shirt: svg('<path d="M9 3L3 6.5l2 4.5 3-1.2V21h8V9.8l3 1.2 2-4.5L15 3a3 3 0 0 1-6 0z"/>'),
  };

  // ---------- look ----------
  const CSS = `
#slmultiplayer{z-index:2147483000}
#slmultiplayer [hidden]{display:none}
.mp-win{width:min(1240px,96vw);height:min(780px,92vh)}
.mp-win svg{width:20px;height:20px;flex:none}
.mp-win .ex-logo svg{width:24px;height:24px}
.mp-title{display:flex;align-items:center;gap:8px}
.mp-win .ex-tabs{align-self:stretch;margin:-8px 0;background:none}
.mp-win .ex-tab{display:flex;align-items:center;flex:none;height:auto;padding:0 14px}
.mp-pane{display:flex;flex:1;min-width:0;min-height:0}
.mp-grow{flex:1;min-width:0}
.mp-side{width:360px;padding:14px 8px 0 14px}
.mp-side .ex-scroll,.mp-main .ex-scroll{display:flex;flex-direction:column;gap:12px;padding-bottom:14px}
.mp-side .ex-scroll>*,.mp-main .ex-scroll>*{flex:none}
.mp-main{padding-top:14px}
.mp-block{display:flex;flex-direction:column;gap:8px}
.mp-block+.mp-block{padding-top:12px;border-top:1px solid #ffffff1c}
.mp-field{display:flex;flex-direction:column;gap:5px;color:#d9cfc0}
.mp-box{display:flex;gap:6px}
.mp-box .ex-in{flex:1;height:34px}
.mp-box .ex-btn{height:34px}
.mp-peek{display:flex;align-items:center;padding:0 8px}
.mp-wide{width:100%}
.mp-warn{display:flex;align-items:center;gap:10px;padding:10px 12px;border-radius:8px;background:#4a2620;color:#ffd9d1}
.mp-warn svg{color:#ff8a78}
.mp-ico{display:flex;align-items:center;justify-content:center;width:40px;height:40px;flex:none;border-radius:10px;background:#0f0c0a;color:#c9a46a}
.mp-av{position:relative;display:flex;align-items:center;justify-content:center;width:40px;height:40px;flex:none;overflow:hidden;border-radius:10px;color:#fff;font-size:14px;font-weight:700}
.mp-av img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}
.mp-av.big{width:76px;height:76px;border-radius:14px;font-size:24px}
.mp-av.free{border:2px dashed #5a4d3e}
.mp-list{display:flex;flex-direction:column;gap:6px}
.mp-list .ex-row{min-height:56px;padding:7px 10px;background:#211b16;contain:content}
.mp-list .ex-two>*{white-space:normal;overflow-wrap:anywhere}
.mp-code{flex:1;min-width:0;font-size:16px;font-weight:700;overflow-wrap:anywhere;user-select:text}
.mp-code.soft{color:#a9a196;font-size:13px;font-weight:400}
.mp-both{display:inline-grid;justify-items:center}
.mp-both>*{grid-area:1/1;visibility:hidden}
.mp-both>.now{visibility:visible}
.mp-hero{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:12px;margin:auto;max-width:520px;padding:16px;text-align:center}
.mp-hero .ex-name{font-size:22px}
.mp-hero .ex-go{height:46px;padding:0 34px;font-size:16px}
.mp-hero p{margin:0;color:#d9cfc0;font-size:14px;line-height:1.5}
.mp-badge{display:flex;align-items:center;justify-content:center;width:84px;height:84px;border-radius:18px;background:#211b16;color:#ffc933}
.mp-win .mp-badge svg{width:46px;height:46px}
.mp-seats{display:flex;flex-wrap:wrap;gap:6px}
.mp-steps{display:flex;flex-direction:column;gap:6px;width:380px;text-align:left}
.mp-steps .ex-row{background:#211b16;color:#a9a196}
.mp-steps .now{color:#f4efe6;font-weight:700}
.mp-num{display:flex;align-items:center;justify-content:center;width:28px;height:28px;flex:none;border-radius:14px;background:#40372d;font-weight:700}
.mp-steps .now .mp-num{background:#ffc933;color:#17110a}
.mp-steps .done .mp-num{background:#74d162;color:#17110a}
.mp-steps .ex-bar{height:6px}
.mp-names{display:flex;flex-wrap:wrap;align-items:center;gap:6px}
.mp-names b{overflow-wrap:anywhere}
.mp-state{width:150px;flex:none}
.mp-state .ex-bar{margin-top:5px}
.mp-ping{display:flex;align-items:center;gap:7px;width:86px;flex:none;color:#d9cfc0}
.mp-sig{display:flex;align-items:flex-end;gap:2px;height:14px;color:#74d162}
.mp-sig.ok{color:#ffb02e}.mp-sig.bad{color:#ff6b57}
.mp-sig i{width:4px;border-radius:1px;background:#40372d}
.mp-sig i:nth-child(1){height:5px}.mp-sig i:nth-child(2){height:8px}.mp-sig i:nth-child(3){height:11px}.mp-sig i:nth-child(4){height:14px}
.mp-sig.n1 i:nth-child(-n+1),.mp-sig.n2 i:nth-child(-n+2),.mp-sig.n3 i:nth-child(-n+3),.mp-sig.n4 i{background:currentColor}
.mp-mods{width:170px;flex:none;text-align:right}
.mp-mods .ex-btn{height:auto;min-height:28px;white-space:normal}
.mp-mods .same{color:#74d162}
.mp-kick{width:110px;flex:none;text-align:right}
.mp-diff{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px;margin:-2px 0 4px;padding:10px 14px 12px;border-radius:8px;background:#1b1612}
.mp-diff .ex-h{margin-bottom:6px}
.mp-mod{display:flex;gap:8px;padding:3px 0;color:#d9cfc0}
.mp-mod span{flex:1;min-width:0;overflow-wrap:anywhere}
.mp-mod small{flex:none;max-width:50%;color:#a9a196;font-size:12px;overflow-wrap:anywhere}
.mp-friends{width:250px}
.mp-friends .ex-scroll{display:flex;flex-direction:column;gap:4px;padding-bottom:12px}
.mp-friend{display:flex;align-items:center;gap:10px;width:100%;min-height:54px;flex:none;padding:7px 10px;border:0;border-radius:8px;background:#14181b;color:inherit;font:inherit;text-align:left;cursor:pointer}
.mp-friend:hover{background:#2c251e}.mp-friend.on{background:#51442f}
.mp-friend .ex-two>*{white-space:normal;overflow-wrap:anywhere}
.mp-top{display:flex;align-items:center;flex:none;gap:12px;padding-right:8px}
.mp-send{display:flex;align-items:flex-start;flex:none;gap:10px}
.mp-send>span{flex:none;line-height:30px;color:#a9a196}
.mp-send .ex-chips{flex:1;min-width:0;max-height:102px;overflow-y:auto}
.mp-tiles{display:grid;grid-template-columns:repeat(auto-fill,minmax(128px,1fr));gap:8px}
.mp-tile{position:relative;display:flex;flex-direction:column;align-items:center;gap:6px;min-height:142px;padding:10px 6px 8px;border:0;border-radius:10px;background:#211b16;color:inherit;font:inherit;text-align:center;cursor:pointer;contain:content}
.mp-tile:hover{background:#352d25}
.mp-pic{display:flex;align-items:center;justify-content:center;width:60px;height:60px;color:#a9a196}
.mp-pic img{width:100%;height:100%;object-fit:contain}
.mp-pic.none img,.mp-pic svg{display:none}
.mp-pic.none svg{display:block;width:34px;height:34px}
.mp-tile em{position:absolute;right:8px;top:54px;padding:0 6px;border-radius:6px;background:#0f0c0a;color:#fff;font-size:14px;font-style:normal;font-weight:700;line-height:20px}
.mp-tile em:empty{display:none}
.mp-tile b{flex:1;overflow-wrap:anywhere}
.mp-tile small{color:#a9a196;font-size:12px}
.mp-tile:hover small{color:#ffc933}
.mp-skins{display:grid;grid-template-columns:repeat(auto-fill,minmax(160px,1fr));gap:10px;padding-right:4px}
.mp-skin{display:flex;flex-direction:column;align-items:center;gap:6px;min-height:176px;padding:12px 8px 10px;border:2px solid transparent;border-radius:10px;background:#211b16;color:inherit;font:inherit;text-align:center;cursor:pointer;contain:content}
.mp-skin:hover{background:#2c251e}
.mp-skin.on{border-color:#ffc933;background:#2c251e}
.mp-skin .mp-pic{width:104px;height:104px;border-radius:10px;background:#0f0c0a}
.mp-skin .mp-pic.none svg{width:54px;height:54px}
.mp-foot{gap:10px;min-height:50px}
.mp-foot .ex-say.sub{color:#a9a196;font-size:12px}
.mp-foot .ex-go{height:36px}
.mp-foot .ex-go.danger{background:#5a2b22;color:#ffd9d1}
.mp-foot .ex-go.danger:hover{background:#74372b}`;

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
    // The address just copied; its button says so for a moment.
    copied: null,
    // The button waiting for its second click (stop hosting, a kick, leaving).
    armed: null,
    showPassword: false,
    // The open bag's items go here: the host's character or a box, by owner id.
    target: null,
    modsOpen: {},
    // The bag on show, what is searched for in it, and how many of its items are drawn.
    bag: null,
    find: '',
    shown: 0,
    // The item just clicked, so a double click does not ask for it twice.
    taking: null,
  };
  const timers = {};
  // Fields the plugin keeps: sent when the box is left or Enter is pressed, and after a short pause in typing.
  const KEPT = { name: 'name', password: 'password', port: 'port' };
  // Items drawn at first, and added each time the list is scrolled near its end.
  const ITEM_STEP = 48;
  const COPIED_MS = 1600;
  const NOTICE_MS = 5000;
  const SURE_MS = 3000;
  const TAKE_AGAIN_MS = 600;

  let ui = null;
  // The boxes the player types in, by field.
  const boxes = {};
  // Labels that only change with the language, each { node, name, attribute }.
  const labels = [];
  let seenWords = null;

  // ---------- words ----------
  // The plugin sends the words in the game's language (Core/PageTexts.cs) before it draws the window, and the page
  // reads them by name. A missing word shows its name, so a gap is easy to spot.
  const words = () => window.__slmultiplayerWords || {};
  const fill = (text, args) => String(text).replace(/\{(\d+)\}/g, (slot, i) => (i < args.length ? String(args[i]) : slot));

  // A word by name, with {0}, {1}... filled from the rest of the arguments.
  const t = (name, ...args) => fill(Object.prototype.hasOwnProperty.call(words(), name) ? words()[name] : name, args);

  // A line that changes with a count, such as "1 friend" and "2 friends". The count is {0}, the rest {1} and on.
  const counted = (name, count, ...more) => window.ExiledText.countNamed(words(), name, count, ...more);

  // A label that stays the same until the language changes.
  function word(node, name, attribute) {
    labels.push({ node, name, attribute });

    return node;
  }

  function drawLabels() {
    if (seenWords === words()) return;

    seenWords = words();
    labels.forEach((label) => {
      if (label.attribute) look.attr(label.node, label.attribute, t(label.name));
      else look.text(label.node, t(label.name));
    });
  }

  // ---------- making nodes ----------
  const el = (tag, className) => look.el(document, tag, className);

  function put(parent, ...kids) {
    kids.forEach((kid) => { if (kid) parent.appendChild(kid); });

    return parent;
  }

  function act(node, action, id) {
    look.attr(node, 'data-act', action);
    look.attr(node, 'data-id', id);

    return node;
  }

  function icon(node, name) {
    if (node.mpIcon === name) return node;

    node.mpIcon = name;
    node.innerHTML = ICON[name];

    return node;
  }

  // A button with two lines on one spot, so it keeps its width when it changes from one to the other.
  function twoLineButton(className) {
    const button = el('button', className);

    button.mpFirst = el('span');
    button.mpSecond = el('span');
    put(button, put(el('span', 'mp-both'), button.mpFirst, button.mpSecond));

    return button;
  }

  function drawTwoLines(button, first, second, isSecond) {
    look.text(button.mpFirst, first);
    look.text(button.mpSecond, second);
    look.cls(button.mpFirst, isSecond ? '' : 'now');
    look.cls(button.mpSecond, isSecond ? 'now' : '');
  }

  function avatar(className) {
    const node = el('span', 'mp-av ' + (className || ''));

    node.mpLetters = el('span');
    node.mpImage = el('img');
    node.mpImage.style.display = 'none';

    return put(node, node.mpLetters, node.mpImage);
  }

  // A friend's Steam picture, or their initials on a colour made from the name.
  function drawAvatar(node, id, name) {
    look.text(node.mpLetters, initials(name));
    look.img(node.mpImage, id ? state.avatars[id] : '');

    if (node.mpName === name) return;

    node.mpName = name;
    node.style.background = `hsl(${hue(name)},35%,34%)`;
  }

  function initials(name) {
    const parts = String(name || '?').trim().split(/\s+/).filter(Boolean);

    if (!parts.length) return '?';
    if (/[\u3000-\u9fff]/.test(parts[0][0])) return parts[0][0];

    return (parts[0][0] + (parts.length > 1 ? parts[1][0] : '')).toUpperCase();
  }

  function hue(name) {
    let h = 0;

    for (const c of String(name || '')) h = (h * 31 + c.charCodeAt(0)) % 360;

    return h;
  }

  // A picture in a box of a fixed size; the icon shows when there is none or it is broken.
  function picture(iconName) {
    const node = icon(el('span', 'mp-pic none'), iconName);

    node.mpImage = el('img');
    node.appendChild(node.mpImage);

    return node;
  }

  // Only a new address is drawn, so a picture found broken stays an icon.
  function drawPicture(node, src) {
    if (node.mpSrc === src) return;

    node.mpSrc = src;
    look.cls(node, src ? 'mp-pic' : 'mp-pic none');

    if (src) node.mpImage.src = src;
  }

  function onBrokenPicture(e) {
    const box = e.target && e.target.tagName === 'IMG' && e.target.parentNode;

    if (box && box.mpSrc) look.cls(box, 'mp-pic none');
  }

  // A labelled text box. The page keeps one of each for good, so typing is never cut off by a redraw.
  function field(name, label, options) {
    const input = boxes[name] = el('input', 'ex-in');

    input.setAttribute('data-field', name);
    input.setAttribute('maxlength', options.max);
    if (options.isSecret) input.type = 'password';
    if (options.hint) word(input, options.hint, 'placeholder');

    return put(el('label', 'mp-field'), word(el('span'), label), put(el('div', 'mp-box'), input, options.button));
  }

  function side(...blocks) {
    return put(el('div', 'ex-det mp-side'), put(el('div', 'ex-scroll'), ...blocks));
  }

  // ---------- the window ----------
  const TABS = { host: ['tabHost', 'subHost'], join: ['tabJoin', 'subJoin'], players: ['tabPlayers', 'subPlayers'], bags: ['tabBags', 'subBags'], skin: ['tabSkin', 'subSkin'] };

  function build() {
    const root = el('div', 'ex-ui ex-mask');

    root.id = 'slmultiplayer';
    root.style.display = 'none';
    ui = { root, win: el('div', 'ex-win mp-win unity-interactive'), panes: {} };
    ui.role = el('span', 'ex-pill');
    ui.sub = el('div', 'ex-sub');
    ui.tabs = el('div', 'ex-tabs');
    ui.body = el('div', 'ex-cols');
    ui.say = el('div', 'ex-say sub');
    ui.hotkey = el('span', 'ex-soft');
    ui.invite = act(word(el('button', 'ex-go'), 'invite'), 'invite');
    ui.end = twoLineButton('ex-go danger');

    put(ui.win,
      put(el('div', 'ex-head'), icon(el('div', 'ex-logo'), 'host'), put(el('div'), put(el('div', 'mp-title'), word(el('span', 'ex-title'), 'brand'), ui.role), ui.sub),
        el('div', 'ex-gap'), ui.tabs, act(look.el(document, 'button', 'ex-x', '\u2715'), 'close')),
      ui.body,
      put(el('div', 'ex-foot mp-foot'), ui.say, ui.hotkey, ui.invite, ui.end));
    root.appendChild(ui.win);
    (document.body || document.documentElement).appendChild(root);
    wire(root);
  }

  // Each pane is made the first time it shows, then only hidden and shown again.
  const PANES = { host: hostPane, join: joinPane, joining: joiningPane, joined: joinedPane, players: playersPane, bags: bagsPane, skin: skinPane, note: notePane };

  function paneFor(view) {
    const isAway = view.role === 'joining' || view.role === 'joined';

    switch (state.tab) {
      case 'join':
        if (view.join.progress) return 'joining';
        if (view.role === 'joined') return 'joined';

        return view.role === 'hosting' ? 'note' : 'join';
      case 'players': return view.role === 'alone' || !view.players.length ? 'note' : 'players';
      case 'bags': return view.bags.friends.length ? 'bags' : 'note';
      case 'skin': return 'skin';
      default: return isAway ? 'note' : 'host';
    }
  }

  function render() {
    const view = state.view;

    if (!view) return;
    if (state.tab === 'bags' && !view.bags) state.tab = 'players';

    const name = paneFor(view);

    // A box that goes out of sight must let go of the keyboard, or the game keeps sending it the keys.
    if (ui.pane !== name) letGo();

    if (!ui.panes[name]) {
      ui.panes[name] = PANES[name]();
      seenWords = null;
      ui.body.appendChild(ui.panes[name].node);
    }

    ui.pane = name;
    drawLabels();
    drawShell(view);
    Object.keys(ui.panes).forEach((key) => look.show(ui.panes[key].node, key === name));
    ui.panes[name].draw(view);
  }

  function drawShell(view) {
    const tabs = Object.keys(TABS).filter((id) => id !== 'bags' || view.bags);
    const counts = { players: view.role === 'alone' ? 0 : view.players.length, bags: view.bags ? view.bags.friends.filter((f) => f.items > 0).length : 0 };

    look.list(ui.tabs, tabs, (id) => id, (id) => {
      const tab = act(el('button'), 'tab', id);

      tab.mpLabel = el('span');
      tab.mpCount = el('b');

      return put(tab, tab.mpLabel, tab.mpCount);
    }, (tab, id) => {
      look.cls(tab, 'ex-tab' + (id === state.tab ? ' on' : ''));
      look.text(tab.mpLabel, t(TABS[id][0]));
      look.text(tab.mpCount, counts[id] || '');
    });

    drawStatus(view);
    look.text(ui.hotkey, view.hotkey ? t('hotkey') + ' ' + view.hotkey : t('noHotkey'));
    look.show(ui.invite, view.role === 'hosting' && view.host.steam);
    drawEnd(view.role);
    drawSay();
  }

  function drawStatus(view) {
    switch (view.role) {
      case 'hosting':
        look.text(ui.role, t('hosting'));
        look.text(ui.sub, counted('hostingSub', view.host.most, view.host.friends));
        break;
      case 'joining':
        look.text(ui.role, t('joining'));
        look.text(ui.sub, view.join.progress ? view.join.progress.host : '');
        break;
      case 'joined':
        look.text(ui.role, t('joined'));
        look.text(ui.sub, t('joinedSub', hostOf(view).name));
        break;
      default:
        look.text(ui.role, t('alone'));
        look.text(ui.sub, t('aloneSub'));
    }

    look.cls(ui.role, 'ex-pill' + (view.role === 'alone' ? '' : view.role === 'joining' ? ' warn' : ' good'));
  }

  // The button that ends what is going on, on every tab: stop hosting, leave, or give up joining.
  function drawEnd(role) {
    look.show(ui.end, role !== 'alone');

    if (role === 'hosting') {
      act(ui.end, 'stop');
      drawTwoLines(ui.end, t('stopHosting'), t('sure'), state.armed === 'stop');
    } else if (role === 'joined') {
      act(ui.end, 'leave');
      drawTwoLines(ui.end, t('leave'), t('sure'), state.armed === 'leave');
    } else {
      act(ui.end, 'cancel');
      drawTwoLines(ui.end, t('cancel'), '', false);
    }
  }

  // The last thing that happened, or what the open tab is for.
  function drawSay() {
    const said = state.notice;

    look.text(ui.say, said ? said.text : t(TABS[state.tab][1]));
    look.cls(ui.say, 'ex-say' + (said ? said.isError ? ' bad' : '' : ' sub'));
  }

  // ---------- host ----------
  function hostPane() {
    const bits = {
      idle: el('div', 'ex-main mp-main'), now: el('div', 'ex-main mp-main'),
      start: act(word(el('button', 'ex-go'), 'startHosting'), 'host'), why: el('div', 'mp-warn'), whyText: el('span'),
      steam: [], lan: el('div', 'mp-list'), noLan: word(el('div', 'ex-soft'), 'noLan'), net: addressRow(), netNote: word(el('div', 'ex-soft'), 'internetNote'),
      seatCount: el('b'), seats: el('div', 'mp-seats'), most: el('span'), port: null,
    };

    bits.peek = act(el('button', 'ex-btn mp-peek'), 'peek');
    put(bits.why, icon(el('span'), 'warn'), bits.whyText);
    put(bits.idle, put(el('div', 'ex-scroll'),
      put(el('div', 'mp-hero'), icon(el('div', 'mp-badge'), 'host'), word(el('div', 'ex-name'), 'heroTitle'), word(el('p'), 'heroText'), bits.start, bits.why),
      steamRow(bits)));
    put(bits.now, put(el('div', 'ex-scroll'),
      word(el('div', 'ex-h'), 'share'),
      put(el('div', 'mp-block'), word(el('div', 'ex-soft'), 'lan'), bits.lan, bits.noLan),
      put(el('div', 'mp-block'), word(el('div', 'ex-soft'), 'internet'), put(el('div', 'mp-list'), bits.net), bits.netNote),
      put(el('div', 'mp-block'), word(el('div', 'ex-soft'), 'steam'), steamRow(bits))));
    bits.port = put(el('div', 'mp-block'), field('port', 'port', { max: 5 }), word(el('div', 'ex-soft'), 'portHint'));

    const friends = put(el('div', 'mp-block'),
      put(el('div', 'ex-h'), word(el('span', 'mp-grow'), 'friends'), bits.seatCount), bits.seats, bits.most, word(el('div', 'ex-soft'), 'seatsHint'));
    const password = put(el('div', 'mp-block'), field('password', 'password', { max: 64, hint: 'passwordPh', isSecret: true, button: bits.peek }), word(el('div', 'ex-soft'), 'passwordHint'));

    return { node: put(el('div', 'mp-pane'), bits.idle, bits.now, side(friends, password, bits.port)), draw: (view) => drawHost(bits, view) };
  }

  function steamRow(bits) {
    const text = el('div', 'mp-grow');

    bits.steam.push(text);

    return put(el('div', 'mp-list'), put(el('div', 'ex-row'), icon(el('span', 'mp-ico'), 'steam'), text));
  }

  function drawHost(bits, view) {
    const panel = view.host;
    const isHosting = view.role === 'hosting';

    look.show(bits.idle, !isHosting);
    look.show(bits.now, isHosting);
    look.show(bits.port, !isHosting);
    bits.steam.forEach((node) => look.text(node, t(panel.steam ? 'steamOn' : 'steamOff')));

    if (isHosting) {
      look.list(bits.lan, panel.lan, (address) => address, addressRow, (row, address) => drawAddress(row, { icon: 'lan', address }));
      look.show(bits.noLan, !panel.lan.length);
      drawAddress(bits.net, internet(panel.public));
      look.show(bits.netNote, panel.public.state === 'hidden');
    } else {
      look.off(bits.start, !panel.canHost);
      look.show(bits.why, !panel.canHost && panel.why);
      look.text(bits.whyText, panel.why);
    }

    drawSeats(bits, view, isHosting);
    fillBox('password', panel.password);
    fillBox('port', panel.port);
    boxes.password.type = state.showPassword ? 'text' : 'password';
    icon(bits.peek, state.showPassword ? 'eyeOff' : 'eye');
  }

  function drawSeats(bits, view, isHosting) {
    const friends = isHosting ? view.players.filter((p) => !p.isHost) : [];
    const seats = friends.slice();

    while (seats.length < view.host.most) seats.push(null);

    look.text(bits.seatCount, isHosting ? t('ofSeats', view.host.friends, view.host.most) : '');
    look.text(bits.most, counted('seats', view.host.most));
    look.list(bits.seats, seats, (p, i) => (p ? p.id : 'free' + i), (p) => avatar(p ? '' : 'free'), (node, p) => { if (p) drawAvatar(node, p.id, p.name); });
  }

  // One address a friend can type, with its button.
  function addressRow() {
    const row = el('div', 'ex-row');

    row.mpIcon2 = el('span', 'mp-ico');
    row.mpCode = el('span');
    row.mpCopy = twoLineButton('ex-btn');
    row.mpAsk = act(el('button', 'ex-btn'), 'lookup');

    return put(row, row.mpIcon2, row.mpCode, row.mpCopy, row.mpAsk);
  }

  function drawAddress(row, is) {
    icon(row.mpIcon2, is.icon);
    look.text(row.mpCode, is.address || is.text);
    look.cls(row.mpCode, 'mp-code' + (is.address ? '' : is.isBad ? ' soft ex-bad' : ' soft'));
    look.show(row.mpCopy, is.address);
    look.show(row.mpAsk, is.ask);
    look.text(row.mpAsk, is.ask);

    if (!is.address) return;

    act(row.mpCopy, 'copy', is.address);
    drawTwoLines(row.mpCopy, t('copy'), t('copied'), state.copied === is.address);
  }

  function internet(address) {
    switch (address.state) {
      case 'found': return { icon: 'globe', address: address.address };
      case 'looking': return { icon: 'globe', text: t('looking') };
      case 'failed': return { icon: 'globe', text: address.why, isBad: true, ask: t('tryAgain') };
      default: return { icon: 'globe', text: t('netHidden'), ask: t('showInternet') };
    }
  }

  // ---------- join ----------
  function joinPane() {
    const bits = {
      error: el('div', 'mp-warn'), errorText: el('span'), count: el('em'), hosts: el('div', 'mp-list'),
      quiet: el('div', 'mp-list'), quietTitle: el('b'), quietText: el('small'), recentTop: word(el('div', 'ex-h'), 'recent'), recent: el('div', 'mp-list'),
    };
    const paste = act(word(el('button', 'ex-btn'), 'paste'), 'paste');

    put(bits.error, icon(el('span'), 'warn'), bits.errorText);
    put(bits.quiet, put(el('div', 'ex-row'), icon(el('span', 'mp-ico'), 'steam'), put(el('div', 'ex-two'), bits.quietTitle, bits.quietText)));

    const main = put(el('div', 'ex-main mp-main'), put(el('div', 'ex-scroll'),
      bits.error, put(el('div', 'ex-h'), word(el('span'), 'steamHosts'), bits.count), bits.quiet, bits.hosts, bits.recentTop, bits.recent));
    const you = put(el('div', 'mp-block'), word(el('div', 'ex-h'), 'settings'),
      field('name', 'yourName', { max: 32, hint: 'namePh' }), field('joinpw', 'joinPassword', { max: 64, hint: 'joinPasswordPh', isSecret: true }));
    const address = put(el('div', 'mp-block'), word(el('div', 'ex-h'), 'byAddress'),
      field('address', 'address', { max: 80, button: paste }), act(word(el('button', 'ex-go mp-wide'), 'join'), 'join'));

    boxes.address.setAttribute('placeholder', '192.168.1.20:27960');

    return { node: put(el('div', 'mp-pane'), main, side(you, address)), draw: (view) => drawJoin(bits, view.join) };
  }

  function drawJoin(bits, panel) {
    const isQuiet = !panel.steam || !panel.steamHosts.length;

    look.show(bits.error, panel.error);
    look.text(bits.errorText, panel.error);
    look.text(bits.count, panel.steamHosts.length || '');
    look.show(bits.quiet, isQuiet);
    look.text(bits.quietTitle, t(panel.steam ? 'listening' : 'noSteam'));
    look.text(bits.quietText, panel.steam ? t('listeningSub') : '');
    look.list(bits.hosts, panel.steam ? panel.steamHosts : [], (h) => h.id, makeHost, drawSteamHost);
    look.show(bits.recentTop, panel.recent.length);
    look.list(bits.recent, panel.recent, (r) => r.address, makeRecent, drawRecent);
    fillBox('address', panel.address);
    fillBox('name', panel.name);
    fillBox('joinpw', '');
  }

  function makeHost() {
    const row = el('div', 'ex-row');

    row.mpBits = { avatar: avatar(), name: el('b'), version: el('small'), join: el('button', 'ex-btn on') };

    return put(row, row.mpBits.avatar, put(el('div', 'ex-two'), row.mpBits.name, row.mpBits.version), row.mpBits.join);
  }

  function drawSteamHost(row, h) {
    const bits = row.mpBits;

    drawAvatar(bits.avatar, h.id, h.name);
    look.text(bits.name, h.name);
    look.text(bits.version, h.sameVersion ? t('sameVersion') : t('hostHas', h.version));
    look.cls(bits.version, h.sameVersion ? '' : 'ex-bad');
    look.text(act(bits.join, 'joinsteam', h.id), t('join'));
    look.off(bits.join, !h.sameVersion);
  }

  function makeRecent() {
    const row = el('div', 'ex-row');

    row.mpBits = { icon: el('span', 'mp-ico'), name: el('b'), where: el('small'), join: el('button', 'ex-btn on'), forget: el('button', 'ex-btn') };

    return put(row, row.mpBits.icon, put(el('div', 'ex-two'), row.mpBits.name, row.mpBits.where), row.mpBits.join, row.mpBits.forget);
  }

  function drawRecent(row, r) {
    const bits = row.mpBits;

    icon(bits.icon, r.steamId ? 'steam' : 'lan');
    look.text(bits.name, r.name || r.address);
    look.text(bits.where, r.steamId ? t('steam') : r.name ? r.address : '');
    look.text(r.steamId ? act(bits.join, 'joinsteam', r.steamId) : act(bits.join, 'joinrecent', r.address), t('join'));
    look.text(act(bits.forget, 'forget', r.address), t('forget'));
  }

  function joiningPane() {
    const bits = { title: el('div', 'ex-name'), text: word(el('p'), 'rejoining'), steps: el('div', 'mp-steps'), rows: [], bar: put(el('div', 'ex-bar'), el('i')) };

    ['stepAsk', 'stepSave', 'stepLoad'].forEach(() => {
      const row = el('div');

      row.mpBits = { mark: el('span', 'mp-num'), label: el('span', 'mp-grow'), part: el('b') };
      bits.rows.push(row);
      put(bits.steps, put(row, row.mpBits.mark, row.mpBits.label, row.mpBits.part));
    });
    put(bits.steps, bits.bar);

    return {
      node: put(el('div', 'mp-pane'), put(el('div', 'mp-hero'), icon(el('div', 'mp-badge'), 'join'), bits.title, bits.text, bits.steps)),
      draw: (view) => drawJoining(bits, view.join.progress),
    };
  }

  function drawJoining(bits, progress) {
    const isAgain = progress.step === 'rejoining';
    const now = ['asking', 'receiving', 'loading'].indexOf(progress.step);
    const part = Math.round(progress.part * 100);
    const names = [t('stepAsk'), t('stepSave'), t('stepLoad')];

    look.text(bits.title, t('joiningHost', progress.host));
    look.show(bits.text, isAgain);
    look.show(bits.steps, !isAgain);

    bits.rows.forEach((row, i) => {
      look.cls(row, 'ex-row' + (i < now ? ' done' : i === now ? ' now' : ''));
      look.text(row.mpBits.mark, i < now ? '\u2713' : i + 1);
      look.text(row.mpBits.label, names[i]);
      look.text(row.mpBits.part, i === 1 && i === now ? part + '%' : '');
    });
    // Getting the save is the long part, so it takes most of the bar.
    look.bar(bits.bar, now <= 0 ? 0.04 : now === 1 ? 0.08 + part * 0.008 : 0.92);
  }

  function joinedPane() {
    const bits = { avatar: avatar('big'), title: el('div', 'ex-name') };

    return {
      node: put(el('div', 'mp-pane'), put(el('div', 'mp-hero'), bits.avatar, bits.title, word(el('p'), 'joinedText'))),
      draw: (view) => {
        const host = hostOf(view);

        drawAvatar(bits.avatar, host.id, host.name);
        look.text(bits.title, t('joinedTitle', host.name));
      },
    };
  }

  // ---------- players ----------
  function playersPane() {
    const list = el('div', 'mp-list');

    return { node: put(el('div', 'ex-main mp-main'), put(el('div', 'ex-scroll'), list)), draw: (view) => look.list(list, view.players, (p) => p.id, makePlayer, (node, p) => drawPlayer(node, p, view.role === 'hosting')) };
  }

  function makePlayer() {
    const node = el('div');
    const bits = node.mpBits = {
      avatar: avatar(), name: el('b'), host: el('span', 'ex-pill warn'), me: el('span', 'ex-pill'), where: el('small'),
      state: el('span'), bar: put(el('div', 'ex-bar'), el('i')), ping: el('div', 'mp-ping'), signal: el('span'), ms: el('span'),
      same: el('span', 'same'), differ: el('button', 'ex-btn'), kick: twoLineButton('ex-btn danger'), diff: null,
    };

    for (let i = 0; i < 4; i++) bits.signal.appendChild(el('i'));

    put(bits.ping, bits.signal, bits.ms);

    return put(node, put(el('div', 'ex-row'),
      bits.avatar, put(el('div', 'ex-two'), put(el('div', 'mp-names'), bits.name, bits.host, bits.me), bits.where),
      put(el('div', 'mp-state'), bits.state, bits.bar), bits.ping, put(el('div', 'mp-mods'), bits.same, bits.differ), put(el('div', 'mp-kick'), bits.kick)));
  }

  function drawPlayer(node, p, canKick) {
    const bits = node.mpBits;
    const isPlaying = p.state === 'playing';
    const count = p.mods ? p.mods.onlyMine.length + p.mods.onlyTheirs.length + p.mods.different.length : 0;

    drawAvatar(bits.avatar, p.id, p.name);
    look.text(bits.name, p.name);
    look.text(bits.host, t('host'));
    look.show(bits.host, p.isHost);
    look.text(bits.me, t('you'));
    look.show(bits.me, p.isMe);
    look.text(bits.where, p.where);
    look.text(bits.state, isPlaying ? t('playing') : t('joiningPart', Math.round(p.part * 100)));
    look.cls(bits.state, isPlaying ? 'ex-good' : 'ex-warn');
    look.show(bits.bar, !isPlaying);
    look.bar(bits.bar, p.part);
    drawPing(bits, p.ping);

    look.text(bits.same, t('modsSame'));
    look.show(bits.same, p.mods && !count);
    look.show(bits.differ, count);
    look.text(act(bits.differ, 'mods', p.id), count ? counted('modsDiff', count) : '');
    look.cls(bits.differ, 'ex-btn' + (state.modsOpen[p.id] ? ' on' : ''));

    look.show(bits.kick, canKick && !p.isMe && !p.isHost);
    act(bits.kick, 'kick', p.id);
    drawTwoLines(bits.kick, t('kick'), t('kickSure'), state.armed === 'kick-' + p.id);
    drawDiff(node, p.mods, count > 0 && state.modsOpen[p.id]);
  }

  function drawPing(bits, ping) {
    // A visible but empty cell keeps the columns lined up for a player without a ping.
    look.show(bits.signal, ping != null);
    look.text(bits.ms, ping == null ? '' : ping + ' ms');

    if (ping == null) return;

    const bars = ping < 60 ? 4 : ping < 120 ? 3 : ping < 220 ? 2 : 1;

    look.cls(bits.signal, 'mp-sig n' + bars + (bars >= 3 ? '' : bars === 2 ? ' ok' : ' bad'));
  }

  // The three lists of mods that differ, made the first time they are opened.
  function drawDiff(node, mods, isOpen) {
    const bits = node.mpBits;

    if (!isOpen) {
      if (bits.diff) look.show(bits.diff, false);

      return;
    }

    if (!bits.diff) {
      bits.lists = [el('div'), el('div'), el('div')];
      bits.titles = [el('div', 'ex-h'), el('div', 'ex-h'), el('div', 'ex-h')];
      bits.diff = put(el('div', 'mp-diff'), ...bits.lists.map((list, i) => put(el('div'), bits.titles[i], list)));
      node.appendChild(bits.diff);
    }

    look.show(bits.diff, true);
    [t('onlyMine'), t('onlyTheirs'), t('versions')].forEach((title, i) => look.text(bits.titles[i], title));
    drawMods(bits.lists[0], mods.onlyMine, (m) => m.version);
    drawMods(bits.lists[1], mods.onlyTheirs, (m) => m.version);
    drawMods(bits.lists[2], mods.different, (m) => m.mine + ' / ' + m.theirs);
  }

  function drawMods(list, mods, versionOf) {
    const rows = mods.length ? mods : [{ name: t('none'), isNone: true }];

    look.list(list, rows, (m) => m.name, () => {
      const row = el('div', 'mp-mod');

      row.mpName = el('span');
      row.mpVersion = el('small');

      return put(row, row.mpName, row.mpVersion);
    }, (row, m) => {
      look.text(row.mpName, m.name);
      look.text(row.mpVersion, m.isNone ? '' : versionOf(m));
    });
  }

  // ---------- bags ----------
  function bagsPane() {
    const bits = {
      friends: el('div', 'ex-scroll'), main: el('div', 'ex-main mp-main'), pick: word(el('div', 'ex-note'), 'pickFriend'), open: [],
      avatar: avatar(), name: el('div', 'ex-name'), state: el('div', 'ex-sub'), all: act(word(el('button', 'ex-go'), 'takeAll'), 'takeall'),
      targets: el('div', 'ex-chips'), scroll: el('div', 'ex-scroll'), tiles: el('div', 'mp-tiles'), empty: el('div', 'ex-note'),
    };

    bits.find = word(el('input'), 'findItems', 'placeholder');
    bits.find.setAttribute('data-find', '1');
    bits.open = [
      put(el('div', 'mp-top'), bits.avatar, put(el('div', 'mp-grow'), bits.name, bits.state), bits.all),
      put(el('div', 'mp-send'), word(el('span'), 'sendTo'), bits.targets),
      put(el('div', 'ex-find'), bits.find),
      put(bits.scroll, bits.tiles, bits.empty),
    ];
    bits.grow = look.grow(bits.scroll, () => {
      if (state.shown >= bits.total) return;

      state.shown += ITEM_STEP;
      drawItems(bits, state.view.bags.open);
      bits.grow.again();
    });
    ui.bagBits = bits;
    put(bits.main, bits.pick, ...bits.open);

    return { node: put(el('div', 'mp-pane'), put(el('div', 'ex-side mp-friends'), bits.friends), bits.main), draw: (view) => drawBags(bits, view.bags) };
  }

  function drawBags(bits, bags) {
    const open = bags.open;

    look.list(bits.friends, bags.friends, (f) => f.name, makeBagFriend, (node, f) => {
      drawAvatar(node.mpBits.avatar, '', f.name);
      look.text(node.mpBits.name, f.name);
      look.text(node.mpBits.state, t(f.state));
      look.cls(node.mpBits.state, f.state === 'online' ? 'ex-good' : '');
      look.text(node.mpBits.items, f.items);
      look.cls(node, 'mp-friend' + (open && open.name === f.name ? ' on' : ''));
      act(node, 'bag', f.name);
    });
    look.show(bits.pick, !open);
    bits.open.forEach((node) => look.show(node, open));

    if (!open) return;

    if (state.bag !== open.name) {
      state.bag = open.name;
      bits.find.value = '';
      search('');
    }

    drawAvatar(bits.avatar, '', open.name);
    look.text(bits.name, open.name);
    look.text(bits.state, open.state === 'online' ? t('noteOnline') : t('noteAway'));
    drawTargets(bits, bags.targets);
    drawItems(bits, open);
  }

  function makeBagFriend() {
    const node = el('button');

    node.mpBits = { avatar: avatar(), name: el('b'), state: el('small'), items: el('b') };

    return put(node, node.mpBits.avatar, put(el('span', 'ex-two'), node.mpBits.name, node.mpBits.state), node.mpBits.items);
  }

  function drawTargets(bits, targets) {
    const target = pickTarget(targets);

    look.list(bits.targets, targets, (x) => x.owner, () => el('button'), (chip, x) => {
      act(chip, 'target', x.owner);
      look.cls(chip, 'ex-chip' + (x.owner === target ? ' on' : ''));
      look.text(chip, x.isMe ? x.name || t('you') : x.name);
    });
  }

  function pickTarget(targets) {
    if (!targets.some((x) => x.owner === state.target)) {
      const me = targets.find((x) => x.isMe) || targets[0];

      state.target = me ? me.owner : null;
    }

    return state.target;
  }

  function drawItems(bits, open) {
    const found = state.find ? open.items.filter((item) => item.name.toLowerCase().includes(state.find)) : open.items;

    bits.total = found.length;
    // Take all takes the whole bag, so it waits while a search hides part of it.
    look.off(bits.all, !open.items.length || !state.target || state.find !== '');
    look.show(bits.empty, !found.length);
    look.text(bits.empty, open.items.length ? t('noMatch') : t('emptyBag'));
    look.list(bits.tiles, found.slice(0, state.shown), (item) => item.key, makeTile, drawTile);
  }

  function makeTile() {
    const tile = el('button', 'mp-tile');

    tile.mpBits = { picture: picture('box'), count: el('em'), name: el('b'), take: el('small') };

    return put(tile, tile.mpBits.picture, tile.mpBits.count, tile.mpBits.name, tile.mpBits.take);
  }

  function drawTile(tile, item) {
    act(tile, 'take', item.key);
    drawPicture(tile.mpBits.picture, item.icon || '');
    look.text(tile.mpBits.count, item.count > 1 ? item.count : '');
    look.text(tile.mpBits.name, item.name);
    look.text(tile.mpBits.take, t('take'));
  }

  function search(text) {
    state.find = text.trim().toLowerCase();
    state.shown = ITEM_STEP;
    ui.bagBits.scroll.scrollTop = 0;
  }

  // ---------- skin ----------
  function skinPane() {
    const bits = { ask: word(el('div', 'ex-h'), 'skinAsk'), skins: el('div', 'mp-skins') };

    return { node: put(el('div', 'ex-main mp-main'), put(el('div', 'ex-scroll'), bits.ask, bits.skins)), draw: (view) => drawSkins(bits, view.skin) };
  }

  // While the setting is on Ask nothing is picked yet, so no card is marked.
  function drawSkins(bits, skin) {
    const chosen = skin.asking ? null : skin.chosen;
    const normal = { id: 0, name: t('skinDefault'), sub: t('skinDefaultSub') };

    look.show(bits.ask, skin.asking);
    look.list(bits.skins, [normal].concat(skin.options), (option) => option.id, () => {
      const card = el('button');

      card.mpBits = { picture: picture('user'), name: el('b'), sub: el('small', 'ex-soft') };

      return put(card, card.mpBits.picture, card.mpBits.name, card.mpBits.sub);
    }, (card, option) => {
      act(card, 'skin', option.id);
      look.cls(card, 'mp-skin' + (option.id === chosen ? ' on' : ''));
      drawPicture(card.mpBits.picture, state.skinPics[option.id] || '');
      look.text(card.mpBits.name, option.name);
      look.text(card.mpBits.sub, option.sub);
    });
  }

  // ---------- a tab with nothing to do on it ----------
  function notePane() {
    const bits = { badge: el('div', 'mp-badge'), title: el('div', 'ex-name'), text: el('p') };

    return {
      node: put(el('div', 'mp-pane'), put(el('div', 'mp-hero'), bits.badge, bits.title, bits.text)),
      draw: () => {
        const note = noteFor(state.tab);

        icon(bits.badge, state.tab);
        look.text(bits.title, note[0]);
        look.text(bits.text, note[1]);
      },
    };
  }

  function noteFor(tab) {
    switch (tab) {
      case 'join': return [t('hostingNow'), ''];
      case 'players': return [t('nobody'), t('nobodySub')];
      case 'bags': return [t('noFriends'), t('noFriendsSub')];
      default: return [t('inOther'), ''];
    }
  }

  // ---------- small parts ----------
  function hostOf(view) {
    return view.players.find((p) => p.isHost) || { id: '', name: view.join.progress ? view.join.progress.host : '' };
  }

  // A box shows what the player typed until the plugin's view catches up, then the view again. The plugin keeps a
  // kept field without spaces at the ends, so the box drops them too once the player leaves it.
  function draft(name, fromView) {
    const typed = state.drafts[name];

    if (typed == null) return fromView;

    if (KEPT[name] && String(fromView) === typed.trim() && !isFocused(name)) {
      delete state.drafts[name];

      return fromView;
    }

    return typed;
  }

  function fillBox(name, fromView) {
    const value = String(draft(name, fromView));

    if (!isFocused(name) && boxes[name].value !== value) boxes[name].value = value;
  }

  function isFocused(name) {
    return !!boxes[name] && document.activeElement === boxes[name];
  }

  function letGo() {
    const active = document.activeElement;

    if (active && active.blur && ui.root.contains(active)) active.blur();
  }

  // ---------- what the player does ----------
  const ACTS = {
    tab: (id) => showTab(id),
    close: () => send('close'),
    host: () => send('host'),
    stop: () => armThen('stop', () => send('stop')),
    leave: () => armThen('leave', () => send('leave')),
    cancel: () => send('leave'),
    kick: (id) => armThen('kick-' + id, () => send('kick', id)),
    copy: (id) => copy(id),
    lookup: () => send('lookup'),
    invite: () => send('invite'),
    paste: () => send('paste'),
    peek: () => { state.showPassword = !state.showPassword; render(); },
    join: () => joinByAddress(),
    joinsteam: (id) => joinWith('joinsteam', id),
    joinrecent: (id) => joinWith('join', id),
    forget: (id) => send('forget', id),
    mods: (id) => { state.modsOpen[id] = !state.modsOpen[id]; render(); },
    bag: (id) => send('bag', id),
    target: (id) => { state.target = id; render(); },
    take: (id) => take(id),
    takeall: () => { if (state.target) send('takeall', state.target); },
    skin: (id) => send('skin', id),
  };

  function showTab(tab) {
    if (tab === state.tab) return;

    state.tab = tab;
    send('tab', tab);
    render();
  }

  function armThen(id, run) {
    clearTimeout(timers.armed);

    if (state.armed === id) {
      state.armed = null;
      run();
    } else {
      state.armed = id;
      timers.armed = setTimeout(() => { state.armed = null; render(); }, SURE_MS);
    }

    render();
  }

  function copy(text) {
    send('copy', text);
    state.copied = text;
    clearTimeout(timers.copied);
    timers.copied = setTimeout(() => { state.copied = null; render(); }, COPIED_MS);
    render();
  }

  function take(key) {
    if (!state.target || state.taking === key) return;

    state.taking = key;
    clearTimeout(timers.taking);
    timers.taking = setTimeout(() => { state.taking = null; }, TAKE_AGAIN_MS);
    send('take', key, state.target);
  }

  function joinByAddress() {
    const address = String(draft('address', state.view.join.address) || '').trim();

    if (!address) {
      notice(t('needAddress'), 'error');

      return;
    }

    joinWith('join', address);
  }

  function joinWith(verb, where) {
    commit('name');
    send(verb, where, state.drafts.joinpw || '');
  }

  // Sends a kept field the player changed. A port outside the range goes back to what it was.
  function commit(name) {
    clearTimeout(timers['type-' + name]);

    const typed = state.drafts[name];

    if (typed == null || !state.view) return;

    if (name === 'port') {
      commitPort(typed.trim());

      return;
    }

    const current = name === 'name' ? state.view.join.name : state.view.host.password;
    const kept = typed.trim();

    if (kept !== current) send(name, kept);
  }

  function commitPort(typed) {
    const port = Number(typed);

    if (!/^\d{4,5}$/.test(typed) || port < 1024 || port > 65535) {
      delete state.drafts.port;
      notice(t('badPort'), 'error');
      render();

      return;
    }

    if (port !== state.view.host.port) send('port', port);
  }

  function notice(text, kind) {
    state.notice = { text, isError: kind === 'error' };
    drawSay();
    clearTimeout(timers.notice);
    timers.notice = setTimeout(() => { state.notice = null; drawSay(); }, NOTICE_MS);
  }

  function onClick(e) {
    // A click beside the window closes it.
    if (e.target === ui.root) {
      send('close');

      return;
    }

    const button = e.target.closest('[data-act]');

    if (!button || button.disabled) return;

    e.preventDefault();
    ACTS[button.getAttribute('data-act')](button.getAttribute('data-id'));
  }

  function onInput(e) {
    if (e.target.hasAttribute('data-find')) {
      search(e.target.value);
      drawItems(ui.bagBits, state.view.bags.open);

      return;
    }

    const name = e.target.getAttribute('data-field');

    if (!name) return;

    state.drafts[name] = e.target.value;

    if (!KEPT[name]) return;

    clearTimeout(timers['type-' + name]);
    timers['type-' + name] = setTimeout(() => commit(name), name === 'port' ? 1200 : 700);
  }

  function onKeyDown(e) {
    if (e.key === 'Escape') {
      send('close');

      return;
    }

    const name = e.target.getAttribute('data-field');

    if (e.key !== 'Enter' || !name) return;

    if (name === 'address' || name === 'joinpw') joinByAddress();
    else e.target.blur();
  }

  function wire(root) {
    root.addEventListener('click', onClick);
    root.addEventListener('input', onInput);
    root.addEventListener('change', (e) => {
      const name = e.target.getAttribute('data-field');

      if (KEPT[name]) commit(name);
    });
    root.addEventListener('keydown', onKeyDown);
    // Error events do not bubble, so they are caught on the way down.
    root.addEventListener('error', onBrokenPicture, true);
    // The game sends keys to the web UI only while it is told a text box is in use, so a focused box says so.
    root.addEventListener('focusin', (e) => { if (e.target.tagName === 'INPUT') send('focus', 1); });
    root.addEventListener('focusout', (e) => { if (e.target.tagName === 'INPUT') send('focus', 0); });
    // Clicks, wheels and keys stay in the window, so the game under it never reacts to them.
    ['mousedown', 'mouseup', 'pointerdown', 'pointerup', 'click', 'wheel', 'keydown', 'keyup'].forEach((type) => root.addEventListener(type, (e) => e.stopPropagation()));
  }

  // Runs once the Toolkit's page API is there: at once when its script ran first, else when it runs. The mask always
  // fills the screen, so the window on it is what must fit.
  function startWithToolkit(api) {
    etk = api;
    look.dress(document);
    etk.addStyle(document, STYLE_ID, CSS);
    etk.size(ui.root, { mod: UI_SIZE_NAME, fit: ui.win });
    send('ready');
  }

  build();

  // ---------- what the plugin calls ----------
  window.__slmultiplayer = {
    open(view) {
      state.view = view;
      state.tab = view.tab;
      state.armed = null;
      state.isOpen = true;
      render();
      look.show(ui.root, true);
    },
    update(view) {
      state.view = view;
      if (state.isOpen) render();
    },
    close() {
      state.isOpen = false;
      letGo();
      look.show(ui.root, false);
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
