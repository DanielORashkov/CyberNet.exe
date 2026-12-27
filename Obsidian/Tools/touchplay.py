# Plays the game with fingers in the hidden browser. Where the buttons are, and what the game does, comes from the probe of
# the trial build (window.unityInstance and window.probeAnswer).
import json, time, math
from play import *

class Touch:
    THUMB = 1
    def __init__(self, b): self.b = b; self.held = {}; self.next = 2
    # ---- the game's state
    def ask(self):
        t = self.b.js("(()=>{window.unityInstance.SendMessage('Probe','Ask','');return window.probeAnswer})()")
        return json.loads(t)
    def do(self, command): self.b.js("window.unityInstance.SendMessage('Probe','Do',%s)" % json.dumps(command))
    def until(self, what, seconds=20, every=0.05, say=""):
        end = time.time() + seconds; s = None
        while time.time() < end:
            s = self.ask()
            if what(s): return s
            time.sleep(every)
        raise AssertionError(f"not within {seconds} s: {say}\n{json.dumps(s)[:1500]}")
    # ---- fingers
    def center(self, r): return r[0] + r[2] / 2, r[1] + r[3] / 2
    def down(self, button):
        s = self.ask(); r = s["buttons"][button]; i = self.next; self.next = 2 + (self.next - 1) % 4
        while i in self.b.fingers: i += 1
        self.held[button] = i; self.b.down(i, *self.center(r))
    def up(self, button): self.b.up(self.held.pop(button))
    def press(self, button, seconds=0.07): self.down(button); time.sleep(seconds); self.up(button)
    def ui(self, name, seconds=0.08):
        s = self.until(lambda s: any(k.startswith(name) for k in s["ui"]), 6, say=f"no {name} in the menu")
        r = next(v for k, v in s["ui"].items() if k.startswith(name))
        self.b.tap(*self.center(r), seconds=seconds, i=9); return r
    def rim(self, s, direction, share=0.95):
        x, y, radius = s["stick"]; dx = (direction - 1) % 3 - 1; dy = (direction - 1) // 3 - 1; n = math.hypot(dx, dy) or 1
        return x + dx / n * radius * share, y - dy / n * radius * share
    def stick(self, direction):
        if direction == 5:
            if self.THUMB in self.b.fingers: self.b.up(self.THUMB)
            return
        s = self.ask()
        if self.THUMB not in self.b.fingers: self.b.down(self.THUMB, s["stick"][0], s["stick"][1])
        self.b.move(self.THUMB, *self.rim(s, direction))
    def quarter(self, to, seconds=0.16, steps=7, share=0.95):
        """The thumb lands, goes down and rolls to one side, like a real one."""
        s = self.ask(); x, y, radius = s["stick"]
        self.b.down(self.THUMB, x, y); time.sleep(0.02)
        self.b.move(self.THUMB, x, y + radius * share); time.sleep(0.03)
        for i in range(1, steps + 1):
            a = math.radians(90 * i / steps); side = 1 if to == 6 else -1
            time.sleep(seconds / steps)
            self.b.move(self.THUMB, x + side * math.sin(a) * radius * share, y + math.cos(a) * radius * share)
    # ---- the platformer, with the same calls as Keys
    def run(self, on): self.down("Right") if on else self.up("Right")
    def jump(self, on): self.down("Jump") if on else self.up("Jump")

def tap_to_play(b):
    """The loading screen of the phone page."""
    t0 = time.time()
    while time.time() - t0 < 120:
        if b.js("!!document.querySelector('#touch-start.ready')"): break
        time.sleep(0.25)
    print("ready after", round(time.time() - t0, 1), "s")
    b.tap(b.w / 2, b.h / 2)
    t = Touch(b); t.until(lambda s: s["scene"] in ("Platformer", "Intro"), 60, say="the logo never went"); time.sleep(0.6)
    use_page_touches(b)

def walk_part1(t, say=print):
    """Runs and jumps by where he is, not by the clock: works on slow machines too."""
    t.run(True)
    t.until(lambda s: s["platformer"]["x"] > -2.4, 8, 0.005, "never got to the first pit"); t.jump(True); time.sleep(0.45); t.jump(False)
    t.until(lambda s: s["platformer"]["grounded"], 3, 0.02, "never landed")

# The browser's own test fingers cannot lift one of several: these are the page's touch events, made as a phone makes them.
class Fingers:
    JS = """(()=>{const c=document.elementFromPoint(%f,%f)||document.querySelector('#unity-canvas');window.__f=window.__f||{};const f=window.__f,id=%d,kind='%s';
      const T=(i,x,y,t)=>new Touch({identifier:i,target:t,clientX:x,clientY:y,pageX:x,pageY:y,screenX:x,screenY:y,radiusX:12,radiusY:12,force:1});
      if(kind=='touchstart')f[id]=T(id,%f,%f,c); else if(!f[id])return; const old=f[id]; if(kind!='touchstart')f[id]=T(id,%f,%f,old.target);
      const changed=f[id]; if(kind=='touchend'||kind=='touchcancel')delete f[id];
      const all=Object.values(f); changed.target.dispatchEvent(new TouchEvent(kind,{bubbles:true,cancelable:true,composed:true,touches:all,targetTouches:all.filter(t=>t.target==changed.target),changedTouches:[changed]}))})()"""
    def __init__(self, b): self.b = b
    def send(self, kind, i, x, y): self.b.js(self.JS % (x, y, i, kind, x, y, x, y))
def use_page_touches(b):
    f = Fingers(b)
    def down(i, x, y): b.fingers[i] = (x, y); f.send("touchstart", i, x, y)
    def move(i, x, y): b.fingers[i] = (x, y); f.send("touchmove", i, x, y)
    def up(i): x, y = b.fingers.pop(i); f.send("touchend", i, x, y)
    def cancel():
        for i, (x, y) in list(b.fingers.items()): b.fingers.pop(i); f.send("touchcancel", i, x, y)
    b.down, b.move, b.up, b.cancel = down, move, up, cancel
