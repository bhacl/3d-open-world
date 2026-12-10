mergeInto(LibraryManager.library, {
    TownPrototype_EnableTouchCanvas: function () {
        var flagged = !!(window.__townWeb && window.__townWeb.touchDetected);
        var coarse = window.matchMedia && (
            window.matchMedia('(pointer: coarse)').matches ||
            window.matchMedia('(any-pointer: coarse)').matches
        );
        var ua = navigator.userAgent || '';
        var mobileUa = /iPhone|iPad|iPod|Android|HarmonyOS|Mobile|Tablet/i.test(ua);
        var ipadDesktop = /Macintosh/i.test(ua) && (navigator.maxTouchPoints || 0) > 1;
        var touch = !!(flagged || coarse || mobileUa || ipadDesktop || ('ontouchstart' in window && (navigator.maxTouchPoints || 0) > 0));
        if (touch && Module.canvas) {
            Module.canvas.style.touchAction = 'none';
            Module.canvas.style.userSelect = 'none';
            Module.canvas.style.webkitUserSelect = 'none';
            Module.canvas.style.webkitTouchCallout = 'none';
        }
        return touch ? 1 : 0;
    },

    TownPrototype_HasTouchOccurred: function () {
        var flagged = !!(window.__townWeb && window.__townWeb.touchDetected);
        if (flagged && Module.canvas) {
            Module.canvas.style.touchAction = 'none';
        }
        return flagged ? 1 : 0;
    },

    TownPrototype_SetMaxDevicePixelRatio: function (maxDpr) {
        if (window.__townWeb && typeof window.__townWeb.setMaxDpr === 'function') {
            window.__townWeb.setMaxDpr(maxDpr);
            return 1;
        }
        return 0;
    },

    TownPrototype_RequestLandscapeFullscreen: function () {
        if (window.__townWeb && typeof window.__townWeb.requestLandscapeFullscreen === 'function') {
            window.__townWeb.requestLandscapeFullscreen();
            return 1;
        }
        var el = document.documentElement || Module.canvas;
        if (el) {
            var fn = el.requestFullscreen || el.webkitRequestFullscreen;
            if (fn) {
                try { fn.call(el); } catch (e) {}
            }
        }
        if (screen.orientation && screen.orientation.lock) {
            try { screen.orientation.lock('landscape').catch(function () {}); } catch (e) {}
        }
        return 1;
    },

    TownPrototype_GetSafeInsetLeft: function () {
        return (window.__townWeb && window.__townWeb.getSafeInsets) ? (window.__townWeb.getSafeInsets().left || 0) : 0;
    },

    TownPrototype_GetSafeInsetRight: function () {
        return (window.__townWeb && window.__townWeb.getSafeInsets) ? (window.__townWeb.getSafeInsets().right || 0) : 0;
    },

    TownPrototype_GetSafeInsetTop: function () {
        return (window.__townWeb && window.__townWeb.getSafeInsets) ? (window.__townWeb.getSafeInsets().top || 0) : 0;
    },

    TownPrototype_GetSafeInsetBottom: function () {
        return (window.__townWeb && window.__townWeb.getSafeInsets) ? (window.__townWeb.getSafeInsets().bottom || 0) : 0;
    }
});
