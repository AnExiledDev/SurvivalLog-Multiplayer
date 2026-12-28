// Just enough of Root.html for page.js and Exiled's Toolkit's page API (api.js) to run in Jint: the root document, the
// vuplex bridge, focus, and events that bubble. Test code only; nothing here ships.
var window = this;

var location = { protocol: 'https:', href: 'https://game.local/WebUI/Root.html' };

function setInterval() { return 1; }

// Held until wait() runs them, as a pause in typing would.
var timers = {};
var nextTimer = 1;

function setTimeout(callback) {
  timers[nextTimer] = callback;

  return nextTimer++;
}

function clearTimeout(id) {
  delete timers[id];
}

function wait() {
  var due = timers;

  timers = {};
  Object.keys(due).forEach(function (id) { due[id](); });
}

var FakeElement = class {
  constructor(tagName) {
    var element = this;

    // Browsers report HTML tag names in capitals, and page.js checks them that way.
    this.tagName = tagName.charAt(0) === '#' ? tagName : tagName.toUpperCase();
    this.id = '';
    this.parentElement = null;
    this.children = [];
    this.text = '';
    this.attrs = {};
    this.classes = [];
    this.listeners = {};
    this.style = {};
    this.value = '';
    this.disabled = false;
    this.scrollTop = 0;
    this.classList = {
      contains: function (name) { return element.classes.indexOf(name) >= 0; },
      add: function (name) { if (element.classes.indexOf(name) < 0) element.classes.push(name); }
    };
  }

  get parentNode() { return this.parentElement; }

  get firstChild() { return this.children.length ? this.children[0] : null; }

  get lastChild() { return this.children.length ? this.children[this.children.length - 1] : null; }

  get nextSibling() {
    var siblings = this.parentElement ? this.parentElement.children : [];

    return siblings[siblings.indexOf(this) + 1] || null;
  }

  get ownerDocument() { return document; }

  // In the page while some ancestor is a document's head or body.
  get isConnected() {
    for (var element = this; element; element = element.parentElement) {
      if (element.isDocumentRoot) return true;
    }

    return false;
  }

  get nextElementSibling() {
    var siblings = this.parentElement ? this.parentElement.children : [];

    for (var i = siblings.indexOf(this) + 1; i > 0 && i < siblings.length; i++) {
      if (siblings[i].tagName !== '#text') return siblings[i];
    }

    return null;
  }

  get className() { return this.classes.join(' '); }

  set className(value) { this.classes = String(value).split(' ').filter(function (name) { return name !== ''; }); }

  // As in a browser: an element's text is all of its descendants' text, and setting it replaces the children.
  get textContent() {
    return this.text + this.children.map(function (child) { return child.textContent; }).join('');
  }

  set textContent(value) {
    this.children.slice().forEach(function (child) { this.removeChild(child); }, this);
    this.text = value == null ? '' : String(value);
  }

  hasAttribute(name) { return Object.prototype.hasOwnProperty.call(this.attrs, name); }

  getAttribute(name) { return this.hasAttribute(name) ? this.attrs[name] : null; }

  setAttribute(name, value) { this.attrs[name] = String(value); }

  // Focus moves the way it does in a browser: the box that had it hears focusout first.
  focus() {
    if (document.activeElement) document.activeElement.blur();

    document.activeElement = this;
    fire(this, 'focusin');
  }

  blur() {
    if (document.activeElement !== this) return;

    document.activeElement = null;
    fire(this, 'change');
    fire(this, 'focusout');
  }

  // The page may only put its icons in as markup, so every other text in it is safe from names with tags in them.
  set innerHTML(markup) {
    if (markup.indexOf('<svg') !== 0) throw new Error('only icons go in as markup, not ' + markup);
  }

  removeAttribute(name) { delete this.attrs[name]; }

  addEventListener(type, listener) {
    (this.listeners[type] = this.listeners[type] || []).push(listener);
  }

  // A fragment's children move into the parent, as in a browser.
  appendChild(child) {
    if (child.tagName === '#fragment') {
      child.children.slice().forEach(function (moved) { this.appendChild(moved); }, this);

      return child;
    }

    if (child.parentElement) child.parentElement.removeChild(child);

    child.parentElement = this;
    this.children.push(child);

    return child;
  }

  insertBefore(child, before) {
    if (!before) return this.appendChild(child);

    if (child.parentElement) child.parentElement.removeChild(child);

    child.parentElement = this;
    this.children.splice(this.children.indexOf(before), 0, child);

    return child;
  }

  replaceChild(child, old) {
    if (child.parentElement) child.parentElement.removeChild(child);

    this.children[this.children.indexOf(old)] = child;
    child.parentElement = this;
    old.parentElement = null;

    return old;
  }

  removeChild(child) {
    this.children = this.children.filter(function (c) { return c !== child; });
    child.parentElement = null;

    return child;
  }

  remove() {
    if (this.parentElement) this.parentElement.removeChild(this);
  }

  contains(other) {
    for (var element = other; element; element = element.parentElement) {
      if (element === this) return true;
    }

    return false;
  }

  matches(selector) {
    var element = this;

    return selectorSteps(selector).every(function (step) { return matchesStep(element, step); });
  }

  closest(selector) {
    for (var element = this; element; element = element.parentElement) {
      if (element.matches(selector)) return element;
    }

    return null;
  }

  querySelectorAll(selector) {
    return descendantsOf([this]).filter(function (element) { return element.matches(selector); });
  }

  querySelector(selector) {
    return this.querySelectorAll(selector)[0] || null;
  }
};


// Compound selectors of a tag, classes, ids and attributes (".ex-row", "[data-act]"); the script uses
// nothing else.
function selectorSteps(selector) {
  var steps = selector.match(/^[a-z]+|\.[\w-]+|#[\w-]+|\[[\w-]+\]/g) || [];

  if (steps.join('') !== selector) throw new Error('the fake page does not know the selector "' + selector + '"');

  return steps;
}

function matchesStep(element, step) {
  switch (step.charAt(0)) {
    case '.':
      return element.classList.contains(step.slice(1));
    case '#':
      return element.id === step.slice(1);
    case '[':
      return element.hasAttribute(step.slice(1, -1));
    default:
      return element.tagName === step.toUpperCase();
  }
}

function descendantsOf(roots) {
  var found = [];

  roots.forEach(function (root) {
    root.children.forEach(function walk(child) {
      found.push(child);
      child.children.forEach(walk);
    });
  });

  return found;
}

var FakeDocument = class {
  constructor(href) {
    this.head = new FakeElement('head');
    this.body = new FakeElement('body');
    this.activeElement = null;
    this.head.isDocumentRoot = true;
    this.body.isDocumentRoot = true;
    this.defaultView = { location: { href: href || 'about:blank' } };
  }


  getElementsByTagName(tagName) { return this.querySelectorAll(tagName); }

  createElement(tagName) { return new FakeElement(tagName); }

  createElementNS(namespace, tagName) { return new FakeElement(tagName); }

  createTextNode(text) {
    var node = new FakeElement('#text');

    node.textContent = text;

    return node;
  }

  createDocumentFragment() { return new FakeElement('#fragment'); }

  getElementById(id) {
    return descendantsOf([this.head, this.body]).filter(function (element) { return element.id === id; })[0] || null;
  }

  querySelectorAll(selector) {
    return descendantsOf([this.head, this.body]).filter(function (element) { return element.matches(selector); });
  }

  querySelector(selector) {
    return this.querySelectorAll(selector)[0] || null;
  }
};

// Root.html's own document.
var document = new FakeDocument(location.href);

// What the script posts to the plugin.
var posted = [];

window.vuplex = {
  postMessage: function (message) { posted.push(message); }
};

// Whether the player can see the element: nothing it sits in is hidden.
function isShown(element) {
  for (var node = element; node; node = node.parentElement) {
    if (node.style.display === 'none') return false;
  }

  return true;
}

// The text of the element that the player can see.
function shownText(element) {
  if (element.style.display === 'none') return '';

  return element.text + element.children.map(shownText).join('');
}

// An event of any type, bubbling from the target as focusin, focusout and input do in a browser.
function fire(target, type, extra) {
  var isStopped = false;
  var event = { type: type, target: target, preventDefault: function () {}, stopPropagation: function () { isStopped = true; } };

  Object.keys(extra || {}).forEach(function (key) { event[key] = extra[key]; });

  for (var node = target; node && !isStopped; node = node.parentElement) {
    (node.listeners[type] || []).slice().forEach(function (listener) { listener(event); });
  }
}

// Everything the player can read in the window.
function drawn() {
  return shownText(document.getElementById('slmultiplayer'));
}

function box(name) {
  return document.querySelectorAll('[data-field]').filter(function (input) { return input.getAttribute('data-field') === name; })[0];
}

// Typing into a text box: it takes focus, its value changes, and the page hears the input.
function type(name, text) {
  if (document.activeElement !== box(name)) box(name).focus();

  box(name).value = text;
  fire(box(name), 'input');
}

function button(action, id) {
  return document.querySelectorAll('[data-act]').filter(function (node) {
    return node.getAttribute('data-act') === action && (id == null || node.getAttribute('data-id') === String(id)) && isShown(node);
  })[0];
}

function press(action, id) {
  fire(button(action, id), 'click');
}
