// A fake game page for page.js. Every element keeps the HTML put in it. The window draws each part into a new div
// before it swaps it in, so every part it ever drew stays in made. The shadow root's querySelector gives one element
// per selector, and the Toolkit's page API records what the window sends.
var window = this;
var location = { href: 'file:///D:/Game/WebUI/Root.html' };
var innerWidth = 1920;
var innerHeight = 1080;

// Timers never fire on their own. A test runs them with wait(), as if the player stopped typing for a while.
var queued = {};
var lastTimer = 0;

function setTimeout(fn) {
  queued[++lastTimer] = fn;

  return lastTimer;
}

function clearTimeout(id) { delete queued[id]; }
function addEventListener() {}

function wait() {
  var due = queued;

  queued = {};
  Object.keys(due).forEach(function (id) { due[id](); });
}

class FakeEl {
  constructor(tag) {
    this.tagName = String(tag).toUpperCase();
    this.nodeType = 1;
    this.innerHTML = '';
    this.children = [];
    this.childNodes = [];
    this.firstChild = null;
    this.style = {};
    this.dataset = {};
    this.classList = { add: function () {}, remove: function () {} };
    this.offsetWidth = 0;
    this.activeElement = null;
    this.found = {};
    this.listeners = {};
  }

  appendChild(child) {
    this.children.push(child);

    return child;
  }

  addEventListener(type, fn) {
    (this.listeners[type] = this.listeners[type] || []).push(fn);
  }

  querySelector(selector) {
    return this.found[selector] || (this.found[selector] = new FakeEl('div'));
  }

  attachShadow() {
    shadow = new FakeEl('#shadow-root');

    return shadow;
  }
}

var shadow = null;
var made = [];

var document = {
  documentElement: new FakeEl('html'),
  body: new FakeEl('body'),
  createElement: function (tag) {
    var el = new FakeEl(tag);

    made.push(el);
    return el;
  }
};

var sent = [];
var toolkit = { send: function (prefix, msg) { sent.push(prefix + msg); }, addStyle: function () {}, size: function () {} };

// The Toolkit already ran, so the window gets its page API the moment it asks.
window.ExiledToolkitReady = { push: function (start) { start(toolkit); } };

// Everything the window drew, from the first frame on.
function drawn() {
  return [shadow.innerHTML].concat(made.map(function (el) { return el.innerHTML; })).join('\n');
}

// The last part drawn with this text in it.
function lastWith(text) {
  for (var i = made.length - 1; i >= 0; i--) {
    if (made[i].innerHTML.indexOf(text) >= 0) return made[i].innerHTML;
  }

  return '';
}

function fire(type, target) {
  var e = { type: type, target: target, preventDefault: function () {}, stopPropagation: function () {} };

  (shadow.listeners[type] || []).forEach(function (fn) { fn(e); });
}

// A click on a button with these data- attributes.
function press(data) {
  var button = { dataset: data, disabled: false };

  fire('click', { closest: function () { return button; } });
}

// The player types into a box and is still in it.
function type(field, value) {
  var box = { dataset: { field: field }, value: value };

  shadow.activeElement = box;
  fire('input', box);
}

// The player leaves the box.
function leave(field) {
  shadow.activeElement = null;
  fire('change', { dataset: { field: field } });
}
