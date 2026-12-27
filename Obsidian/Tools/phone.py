# Drives a hidden (headless) Edge / Chrome with its own empty profile through the DevTools protocol:
# phone emulation (size, pixel ratio, notch), real multi-touch, keys, mouse, screenshots, console.
import base64, json, os, shutil, socket, struct, subprocess, sys, tempfile, threading, time, urllib.request

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
HERE = os.path.dirname(os.path.abspath(__file__))

IPHONE = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Mobile/15E148 Safari/604.1"
ANDROID = "Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36"
IPAD = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Safari/605.1.15"

# name: width, height, pixel ratio, insets (left, right, top, bottom), user agent
PHONES = {
    "iphone-land":   (844, 390, 3, (47, 47, 0, 21), IPHONE),      # iPhone 13/14, opened from the home screen
    "iphone-safari": (844, 340, 3, (47, 47, 0, 21), IPHONE),      # the same in Safari with its bar showing
    "iphone-port":   (390, 844, 3, (0, 0, 47, 34), IPHONE),
    "iphone-port-safari": (390, 664, 3, (0, 0, 0, 0), IPHONE),
    "promax-land":   (932, 430, 3, (59, 59, 0, 21), IPHONE),
    "promax-port":   (430, 932, 3, (0, 0, 59, 34), IPHONE),
    "se-land":       (667, 375, 2, (0, 0, 0, 0), IPHONE),
    "se-land-safari":(667, 325, 2, (0, 0, 0, 0), IPHONE),
    "se-port":       (375, 553, 2, (0, 0, 0, 0), IPHONE),
    "small-land":    (640, 360, 3, (0, 0, 0, 0), ANDROID),        # small Android phone
    "small-land-bar":(640, 304, 3, (0, 0, 0, 0), ANDROID),        # the same with Chrome's bar
    "small-port":    (360, 560, 3, (0, 0, 0, 0), ANDROID),
    "pixel-land":    (915, 412, 2.625, (40, 0, 0, 0), ANDROID),   # hole-punch camera on one side
    "fold-land":     (882, 344, 3, (0, 0, 0, 0), ANDROID),        # very long
    "fold-open":     (720, 798, 2.5, (0, 0, 0, 0), ANDROID),      # nearly square
    "ipad-land":     (1180, 820, 2, (0, 0, 24, 20), IPAD),
    "ipad-port":     (820, 1180, 2, (0, 0, 24, 20), IPAD),
}


class Socket:
    """A minimal WebSocket client."""
    def __init__(self, url):
        host, path = url[5:].split("/", 1)
        name, port = host.split(":")
        self.s = socket.create_connection((name, int(port)), timeout=60)
        key = base64.b64encode(os.urandom(16)).decode()
        self.s.sendall((f"GET /{path} HTTP/1.1\r\nHost: {host}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                        f"Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n").encode())
        self.buf = b""
        while b"\r\n\r\n" not in self.buf: self.buf += self.s.recv(4096)
        head, self.buf = self.buf.split(b"\r\n\r\n", 1)
        assert b" 101 " in head.split(b"\r\n")[0], head
        self.s.settimeout(None)
        self.lock = threading.Lock()

    def _read(self, n):
        while len(self.buf) < n:
            more = self.s.recv(1 << 20)
            if not more: raise EOFError
            self.buf += more
        out, self.buf = self.buf[:n], self.buf[n:]
        return out

    def send(self, text):
        data = text.encode(); mask = os.urandom(4); n = len(data)
        head = b"\x81" + (bytes([0x80 | n]) if n < 126 else bytes([0x80 | 126]) + struct.pack(">H", n) if n < 65536 else bytes([0x80 | 127]) + struct.pack(">Q", n))
        body = bytes(b ^ mask[i & 3] for i, b in enumerate(data))
        with self.lock: self.s.sendall(head + mask + body)

    def recv(self):
        out = b""
        while True:
            a, b = self._read(2)
            n = b & 127
            if n == 126: n = struct.unpack(">H", self._read(2))[0]
            elif n == 127: n = struct.unpack(">Q", self._read(8))[0]
            data = self._read(n); op = a & 15
            if op == 8: raise EOFError
            if op in (9, 10): continue
            out += data
            if a & 128: return out.decode("utf-8", "replace")


class Browser:
    def __init__(self, exe=EDGE, extra=(), size=(1280, 800)):
        self.profile = tempfile.mkdtemp(prefix="profile_", dir=HERE)
        args = [exe, "--headless=new", "--remote-debugging-port=0", f"--user-data-dir={self.profile}", "--no-first-run",
                "--no-default-browser-check", "--mute-audio", "--disable-background-timer-throttling", "--disable-renderer-backgrounding",
                "--disable-backgrounding-occluded-windows", "--disable-extensions", "--disable-sync", "--disable-component-update",
                "--disable-features=msEdgeUpdate,Translate", "--enable-gpu", "--use-angle=d3d11", "--ignore-gpu-blocklist",
                f"--window-size={size[0]},{size[1]}", "--touch-events=enabled", *extra, "about:blank"]
        self.p = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=0x00004000)  # below normal
        port_file = os.path.join(self.profile, "DevToolsActivePort")
        for _ in range(200):
            if os.path.exists(port_file) and open(port_file).read().count("\n") >= 1: break
            time.sleep(0.1)
        self.port = int(open(port_file).read().split("\n")[0])
        for _ in range(100):
            pages = [t for t in json.load(urllib.request.urlopen(f"http://127.0.0.1:{self.port}/json")) if t["type"] == "page"]
            if pages: break
            time.sleep(0.1)
        self.ws = Socket(pages[0]["webSocketDebuggerUrl"])
        self.n = 0; self.answers = {}; self.cv = threading.Condition(); self.log = []; self.requests = []
        threading.Thread(target=self._reader, daemon=True).start()
        self.call("Page.enable"); self.call("Runtime.enable"); self.call("Log.enable"); self.call("Network.enable")
        self.fingers = {}

    def _reader(self):
        try:
            while True:
                m = json.loads(self.ws.recv())
                if "id" in m:
                    with self.cv: self.answers[m["id"]] = m; self.cv.notify_all()
                elif m["method"] == "Runtime.consoleAPICalled":
                    self.log.append((m["params"]["type"], " ".join(str(a.get("value", a.get("description", ""))) for a in m["params"]["args"])))
                elif m["method"] == "Runtime.exceptionThrown":
                    d = m["params"]["exceptionDetails"]; self.log.append(("exception", d.get("text", "") + " " + str(d.get("exception", {}).get("description", ""))))
                elif m["method"] == "Log.entryAdded": self.log.append((m["params"]["entry"]["level"], m["params"]["entry"]["text"]))
                elif m["method"] == "Page.javascriptDialogOpening":
                    self.log.append(("dialog", m["params"]["message"])); self.send("Page.handleJavaScriptDialog", accept=True)
        except (EOFError, OSError, ValueError): pass

    def send(self, method, **params):
        self.n += 1
        self.ws.send(json.dumps({"id": self.n, "method": method, "params": params}))
        return self.n

    def call(self, method, _timeout=60, **params):
        i = self.send(method, **params)
        with self.cv:
            if not self.cv.wait_for(lambda: i in self.answers, _timeout): raise TimeoutError(method)
            m = self.answers.pop(i)
        if "error" in m: raise RuntimeError(f"{method}: {m['error']}")
        return m["result"]

    def js(self, code, timeout=60):
        r = self.call("Runtime.evaluate", _timeout=timeout, expression=code, awaitPromise=True, returnByValue=True, userGesture=False)
        if "exceptionDetails" in r: raise RuntimeError(r["exceptionDetails"].get("exception", {}).get("description") or r["exceptionDetails"]["text"])
        return r["result"].get("value")

    # ------------------------------------------------------------ what it is
    def phone(self, name=None, size=None, dpr=None, insets=None, ua=None):
        w, h, d, i, u = PHONES[name] if name else (*size, dpr or 3, insets or (0, 0, 0, 0), ua or IPHONE)
        self.w, self.h = w, h
        self.call("Emulation.setUserAgentOverride", userAgent=u, platform="MacIntel" if u == IPAD else "iPhone" if "iPhone" in u else "Linux armv8l")
        self.call("Emulation.setTouchEmulationEnabled", enabled=True, maxTouchPoints=5)
        self.size(w, h, d, i)

    def size(self, w, h, dpr, insets=(0, 0, 0, 0), mobile=True):
        self.w, self.h = w, h
        land = w > h
        self.call("Emulation.setDeviceMetricsOverride", width=w, height=h, deviceScaleFactor=dpr, mobile=mobile, screenWidth=w, screenHeight=h,
                  screenOrientation={"type": "landscapePrimary" if land else "portraitPrimary", "angle": 90 if land else 0})
        l, r, t, b = insets
        self.call("Emulation.setSafeAreaInsetsOverride", insets={"top": t, "topMax": t, "left": l, "leftMax": l, "bottom": b, "bottomMax": b, "right": r, "rightMax": r})

    def computer(self, w=1280, h=800, dpr=1):
        self.w, self.h = w, h
        self.call("Emulation.setDeviceMetricsOverride", width=w, height=h, deviceScaleFactor=dpr, mobile=False)

    def open(self, url): self.call("Page.navigate", url=url)

    def shot(self, path):
        data = self.call("Page.captureScreenshot", format="png", captureBeyondViewport=False)["data"]
        os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
        open(path, "wb").write(base64.b64decode(data))
        return path

    # ------------------------------------------------------------ fingers: every change of a finger is its own event, as on a phone
    def _touch(self, kind):
        pts = [{"x": x, "y": y, "id": i, "radiusX": 12, "radiusY": 12, "force": 1} for i, (x, y) in self.fingers.items()]
        self.call("Input.dispatchTouchEvent", type=kind, touchPoints=pts)

    def down(self, i, x, y): self.fingers[i] = (x, y); self._touch("touchStart")
    def move(self, i, x, y): self.fingers[i] = (x, y); self._touch("touchMove")
    def up(self, i):
        self.fingers.pop(i, None)
        self._touch("touchMove" if self.fingers else "touchEnd")
    def cancel(self): self.fingers.clear(); self._touch("touchCancel")
    def tap(self, x, y, seconds=0.08, i=9): self.down(i, x, y); time.sleep(seconds); self.up(i)
    def slide(self, i, points, seconds):
        for x, y in points: time.sleep(seconds / max(1, len(points))); self.move(i, x, y)

    # ------------------------------------------------------------ keys and mouse
    CODES = {"Tab": 9, "Enter": 13, "Escape": 27, "Space": 32}
    def key(self, k, down=True):
        code = "Key" + k.upper() if len(k) == 1 and k.isalpha() else "Digit" + k if k.isdigit() else k
        vk = self.CODES.get(k, ord(k.upper()) if len(k) == 1 else 0)
        self.call("Input.dispatchKeyEvent", type="rawKeyDown" if down else "keyUp", key=k, code=code, windowsVirtualKeyCode=vk, nativeVirtualKeyCode=vk)
    def press(self, k, seconds=0.06): self.key(k); time.sleep(seconds); self.key(k, False)
    def mouse(self, kind, x, y, button="none", clicks=0): self.call("Input.dispatchMouseEvent", type=kind, x=x, y=y, button=button, clickCount=clicks)
    def click(self, x, y):
        self.mouse("mouseMoved", x, y); time.sleep(0.05); self.mouse("mousePressed", x, y, "left", 1); time.sleep(0.06); self.mouse("mouseReleased", x, y, "left", 1)

    def fps(self, seconds=2.0):
        return self.js("new Promise(r=>{let n=0;const t=performance.now();(function f(){n++;const d=performance.now()-t;d>%d?r(Math.round(n*1000/d)):requestAnimationFrame(f)})()})" % int(seconds * 1000))

    def close(self):
        try: self.send("Browser.close"); self.p.wait(8)
        except Exception: self.p.kill()
        time.sleep(0.5); shutil.rmtree(self.profile, ignore_errors=True)

    def __enter__(self): return self
    def __exit__(self, *a): self.close()
