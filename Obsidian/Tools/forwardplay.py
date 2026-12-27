# The harpoon in the real game, from the first level on, against both opponents: python harpoonplay.py <url> <pc|phone name>
# Real keys (M, P, J, K...) or real fingers. The probe only looks, freezes a picture, and shortens the fight between two tries.
from tour import *
import sys
url, kind = sys.argv[1:3]; D = os.path.join(HERE, "shots", "forward", kind); os.makedirs(D, exist_ok=True)
start = time.time()
def say(*a): print(f"[{kind} {time.time()-start:5.1f}s]", *a, flush=True)

class Pc(Touch):
    def ask(self):
        s = super().ask(); s.setdefault("pressed", []); s.setdefault("fingers", 0); return s
    KEY = {"Light": "j", "Medium": "k", "Heavy": "l", "Grab": "i", "Burst": "p", "Harpoon": "m"}
    def down(self, button): self.b.key(self.KEY[button])
    def up(self, button): self.b.key(self.KEY[button], False)
    def run(self, on): self.b.key("d", on)
    def jump(self, on): self.b.key("w", on)
    def back(self, on, side): self.b.key("a" if side > 0 else "d", on)
class Phone(Touch):
    def back(self, on, side): self.stick((4 if side > 0 else 6) if on else 5)

with Browser() as b:
    if kind == "pc": b.computer(1280, 800); load(b, url, 1); t = Pc(b)
    else: b.phone(kind); b.open(url); tap_to_play(b); t = Touch.__new__(Phone); Touch.__init__(t, b)
    F = lambda: t.ask()["fight"]
    def talk():
        t.until(lambda s: s.get("fight", {}).get("dialogue"), 60, say="no dialogue"); time.sleep(.4)
        for i in range(120):
            if kind == "pc": b.press("j")
            else: b.tap(b.w/2, b.h/2)
            time.sleep(.2); s = t.ask()
            if not s["fight"]["dialogue"] and s["scene"] != "Intro": break
        return t.until(lambda s: s.get("fight", {}).get("started") and s["fight"]["run"], 40, say="the round never began")
    def stop(phase, frame): t.do(f"stopat {phase} {frame}")
    def shot(name): b.shot(os.path.join(D, name + ".png"))
    def forward(on):
        f = F(); right = f["foe"]["x"] > f["me"]["x"]
        if kind == "pc": b.key("d" if right else "a", on)
        elif on: t.stick(6 if right else 4)
        else: t.stick(5)
    def free(seconds=8): t.until(lambda s: s["fight"]["me"]["state"] == "Idle" and s["fight"]["foe"]["state"] in ("Idle", "Walk", "Crouch"), seconds, .02, "both free")
    def level():
        end = time.time() + 110
        while time.time() < end:
            a = t.ask(); p = a.get("platformer")
            if a.get("fight", {}).get("dialogue") or a["scene"] == "Intro": return
            if not p or p["locked"]: time.sleep(.2); continue
            if not p["grounded"]: time.sleep(.05); continue
            platformer(t, p["part"], 30, say=lambda *a: None)
    level(); s = talk()["fight"]; say(f"fight {s['number']} begins, score '{s['score']}'")
    t.do("cpu off"); time.sleep(.5); free(); t.do("place -60 60"); time.sleep(.2)
    t.down("Harpoon"); time.sleep(.3); t.up("Harpoon"); f = F(); say("M alone:", f["me"]["state"], "health", f["me"]["health"]); time.sleep(.3)
    for n in range(2):
        t.do("guard 1"); free(); t.do("place -60 60"); time.sleep(1.7); before = F()["me"]["health"]
        forward(True); time.sleep(.12); walking = F()["me"]["state"]; stop("Flying", 8); t.down("Harpoon"); time.sleep(.08); t.up("Harpoon"); forward(False)
        t.until(lambda s: s["fight"]["stopped"], 3, .01, "it never flew"); shot(f"throw{n+1}"); t.do("stopat never 0"); t.do("go")
        a = F()["me"]["health"]; t.until(lambda s: s["fight"]["foe"]["state"] == "Hooked", 3, .01, "never hooked"); say(f"forward and M out of {walking}: hooked, health {before} > {a} ({(before-a)/before:.1%})")
    # a round for me, then one for him, by real knockouts
    def round_(mine):
        global_wait = 90
        t.until(lambda s: s["fight"]["run"] and s["fight"]["started"], 40); time.sleep(.3); free(12); t.do("place -14 14"); t.do("health %d 60" % (1 if mine else 0)); before = F()["score"]
        if mine:
            t.do("cpu off")
            for _ in range(12):
                t.down("Medium"); time.sleep(.07); t.up("Medium"); time.sleep(.45)
                if not F()["run"]: break
        else:
            t.do("health 0 3000"); time.sleep(.2); t.do("timeout") # the time is up, he has more health
        t.until(lambda s: s["fight"]["score"] != before, 12, .02, "the score never changed"); f = F(); time.sleep(.5); shot(f"score_{f['score'].replace(' ','')}")
        say(f"round for {'me' if mine else 'him'}: score '{before}' > '{f['score']}'")
    round_(True); round_(False)
    t.until(lambda s: s["fight"]["run"] and s["fight"]["started"], 40); time.sleep(1.2); shot("score_next_round"); say("the last round begins with", F()["score"])
    say("problems:", [l for l in b.log if l[0] in ("dialog", "exception", "error")][:3])
