// CyberNet: what the page does on phones and tablets. A computer gets Unity's usual page, unchanged.
var CyberNetTouchPage = (function () {
  'use strict';

  // The main pointer is a finger, or it says it is a phone (some do not know what their pointer is).
  // An iPad says it is a Mac, but its pointer is a finger.
  var isTouchDevice = !!(window.matchMedia && matchMedia('(pointer: coarse)').matches) || /iPhone|iPad|iPod|Android/i.test(navigator.userAgent);
  var page = { isTouchDevice: isTouchDevice, setUp: function () {}, progress: function () {}, ready: function () {} };
  if (!isTouchDevice) return page;

  // An iPhone has no full screen for web pages, and an iPad leaves it when a finger flicks downwards, as in every quarter circle.
  var isApple = /iPhone|iPad|iPod|Macintosh/i.test(navigator.userAgent);
  // More than two pixels per point cannot be seen on a small screen, but cost a phone a lot of time.
  var MOST_PIXELS_PER_POINT = 2;

  document.documentElement.classList.add('touch');

  // Only here, so that a browser on a computer does not offer to install the game.
  function head(tag, attributes) {
    var element = document.createElement(tag);
    for (var name in attributes) element.setAttribute(name, attributes[name]);
    document.head.appendChild(element);
  }
  head('meta', { name: 'theme-color', content: '#000000' });
  head('link', { rel: 'manifest', href: 'manifest.webmanifest' });

  // ---- sound: a browser only starts it in a tap. The game's sound is caught when it is made, to be started then.
  var sounds = [];
  ['AudioContext', 'webkitAudioContext'].forEach(function (name) {
    var Native = window[name];
    if (!Native) return;
    window[name] = class extends Native {
      constructor(options) {
        if (options === undefined) super(); else super(options);
        sounds.push(this);
      }
    };
  });
  function wake() {
    if (document.hidden) return;
    sounds.forEach(function (sound) {
      if (sound.state !== 'running' && sound.state !== 'closed') {
        var started = sound.resume();
        if (started && started.catch) started.catch(function () {});
      }
    });
  }
  // Always, not only the first time: a phone call or a locked phone stops it again.
  ['touchend', 'pointerup', 'click', 'keydown'].forEach(function (name) {
    window.addEventListener(name, wake, { capture: true, passive: true });
  });
  document.addEventListener('visibilitychange', function () {
    if (!document.hidden) { wake(); return; }
    sounds.forEach(function (sound) { if (sound.state === 'running') sound.suspend(); }); // no music from a locked phone
  });

  // ---- nothing but the game answers to a finger
  function no(event) { if (event.cancelable) event.preventDefault(); }
  ['touchmove', 'gesturestart', 'gesturechange', 'gestureend', 'contextmenu', 'selectstart', 'dblclick', 'dragstart'].forEach(function (name) {
    document.addEventListener(name, no, { passive: false });
  });

  // ---- the game stands still while the page is not in focus. Not every browser says when it is back: then a finger does.
  var away = false;
  window.addEventListener('blur', function () { away = true; });
  window.addEventListener('focus', function () { away = false; });
  window.addEventListener('touchstart', function () {
    if (away) window.dispatchEvent(new Event('focus'));
  }, { capture: true, passive: true });

  // ---- the loading screen
  function fromHomeScreen() {
    return navigator.standalone || window.matchMedia('(display-mode: standalone), (display-mode: fullscreen)').matches;
  }

  function fullScreen() {
    var root = document.documentElement, ask = root.requestFullscreen || root.webkitRequestFullscreen;
    if (!ask || isApple || fromHomeScreen()) return;
    try {
      var asked = ask.call(root, { navigationUI: 'hide' });
      if (asked && asked.catch) asked.catch(function () {});
    } catch (e) { /* it stays in the browser's window */ }
  }

  page.setUp = function (canvas, config) {
    document.querySelector('#unity-container').className = 'unity-mobile';
    canvas.className = 'unity-mobile';
    config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, MOST_PIXELS_PER_POINT);
    canvas.requestPointerLock = undefined; // the fight hides the mouse: a phone has none, and would only complain
    canvas.requestFullscreen = canvas.webkitRequestFullscreen = undefined; // nor does it have a window, whose size the fight sets
    if (isApple && !fromHomeScreen())
      document.querySelector('#touch-hint').textContent = 'For the full screen: Share, then "Add to Home Screen", and start it from there.';
  };

  page.progress = function (share) {
    document.querySelector('#touch-bar-full').style.width = 100 * share + '%';
  };

  page.ready = function () {
    var start = document.querySelector('#touch-start');
    start.classList.add('ready');
    start.addEventListener('click', function () {
      if (start.classList.contains('gone')) return;
      start.classList.add('gone');
      wake();
      fullScreen();
    });
  };

  return page;
})();
