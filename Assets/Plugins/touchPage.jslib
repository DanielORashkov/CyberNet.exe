// What the page knows about the screen, for TouchPage.cs: the size of the picture in CSS pixels, the notch and rounded
// corners, whether the main pointer is a finger, the fingers on the glass, and when the browser took them away.
mergeInto(LibraryManager.library, {
    $CyberNetTouch: {
        started: false, fingers: 0, lost: 0, hidden: 0, probe: null, measured: -1e9, size: [0, 0, 0, 0, 0, 0],

        start: function () {
            var t = CyberNetTouch;
            t.started = true;
            // An invisible box whose padding is what the notch, the corners and the home bar take away.
            t.probe = document.createElement('div');
            t.probe.style.cssText = 'position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;' +
                'padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px)';
            document.body.appendChild(t.probe);

            var again = function () { t.measured = -1e9; };
            window.addEventListener('resize', again);
            if (window.visualViewport) window.visualViewport.addEventListener('resize', again);

            var count = function (e) { t.fingers = e.touches.length; };
            ['touchstart', 'touchend', 'touchcancel'].forEach(function (name) {
                window.addEventListener(name, count, { capture: true, passive: true });
            });
            var lose = function () { t.lost++; t.fingers = 0; };
            window.addEventListener('blur', lose);
            window.addEventListener('pagehide', lose);
            window.addEventListener('orientationchange', function () { lose(); again(); });
            document.addEventListener('visibilitychange', function () {
                if (!document.hidden) return;
                t.hidden++;
                lose();
            });
        },

        measure: function () {
            var t = CyberNetTouch, canvas = Module['canvas'];
            t.measured = performance.now();
            var box = canvas.getBoundingClientRect(), pad = getComputedStyle(t.probe);
            var inset = function (name, edge) { return Math.max(0, (parseFloat(pad[name]) || 0) - Math.max(0, edge)); };
            t.size = [box.width, box.height,
                inset('paddingLeft', box.left), inset('paddingRight', window.innerWidth - box.right),
                inset('paddingTop', box.top), inset('paddingBottom', window.innerHeight - box.bottom)];
        }
    },

    CyberNetTouchPage__deps: ['$CyberNetTouch'],
    CyberNetTouchPage: function (values, length) {
        var t = CyberNetTouch;
        if (!t.started) t.start();
        if (performance.now() - t.measured > 500) t.measure();
        var finger = window.matchMedia && window.matchMedia('(pointer: coarse)').matches ? 1 : 0;
        var all = t.size.concat([finger, t.fingers, t.lost, t.hidden]);
        for (var i = 0; i < length && i < all.length; i++) HEAPF32[(values >> 2) + i] = all[i];
    }
});
