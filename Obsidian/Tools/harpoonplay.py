# The harpoon in the real game, from the first level on, against both opponents: python harpoonplay.py <url> <pc|phone name>
# Real keys (M, P, J, K...) or real fingers. The probe only looks, freezes a picture, and shortens the fight between two tries.
from tour import *
import sys
url, kind = sys.argv[1:3]; D = os.path.join(HERE, "shots", "harpoon", kind); os.makedirs(D, exist_ok=True)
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
    def shot(name):
        b.shot(os.path.join(D, name + ".png"))
    def wait(what, seconds, why):
        try: return t.until(lambda s: what(s["fight"]), seconds, .01, why)["fight"]
        except AssertionError as e: say("  !", str(e)[:140]); return None
    def fight(n):
        s = talk()["fight"]; say(f"fight {n}: number {s['number']}, its chance to jump over a harpoon {s['jumps']}")
        result = []
        for i in range(3 if n == 1 else 16):
            t.do("stopat never 0"); t.do("go"); t.do("health 0 10000"); t.do("health 1 10000"); t.do("guard 1")
            # both free and apart: walk back if he is close
            t0 = time.time()
            while time.time() - t0 < 14:
                f = F(); gap = f["foe"]["x"] - f["me"]["x"]
                if f["me"]["state"] in ("Idle", "Walk") and (i > 0 or abs(gap) > 75): break
                t.back(True, 1 if gap > 0 else -1); time.sleep(.05)
            t.back(False, 1); time.sleep(.05)
            if i > 0: # from a known distance, while he goes on fighting
                wait(lambda f: f["me"]["state"] in ("Idle", "Walk") and f["foe"]["state"] in ("Idle", "Walk", "Crouch"), 6, "both on their feet")
                far = (50, 70, 90, 60)[i % 4]; t.do(f"place {-far} {far}"); stop("Flying", 11)
            f = F(); before = (f["me"]["health"], f["foe"]["health"]); foe_was = f["foe"]["state"]; gap = abs(f["foe"]["x"] - f["me"]["x"])
            first = i == 0
            if first: stop("WindUp", 15)
            t.down("Harpoon"); time.sleep(.05); t.up("Harpoon")
            if first and wait(lambda f: f["stopped"], 3, "wind-up"):
                shot(f"fight{n}_1_windup"); say("   wind-up: health", F()["me"]["health"], "of", before[0]); stop("Flying", 8); t.do("go")
                if wait(lambda f: f["stopped"] or f["foe"]["state"] == "Hooked", 3, "flight"): shot(f"fight{n}_2_flight")
                stop("impact", 6); t.do("go")
                if wait(lambda f: f["stopped"] or f["me"]["phase"] == "Returning", 3, "impact") and F()["stopped"]: shot(f"fight{n}_3_impact")
                stop("Pulling", 9); t.do("go")
                if wait(lambda f: f["stopped"] or f["me"]["state"] != "Harpoon", 3, "pull") and F()["stopped"]: shot(f"fight{n}_4_pull")
                stop("hold", 30); t.do("go")
                if wait(lambda f: f["stopped"] or f["foe"]["state"] != "Hooked", 3, "hold") and F()["stopped"]: shot(f"fight{n}_5_hooked")
                stop("foe", 0)
                t.down("Medium"); t.do("go"); time.sleep(.06); t.up("Medium")
                if wait(lambda f: f["stopped"] or f["foe"]["state"] in ("Idle", "Walk"), 2, "follow-up") and F()["stopped"]: shot(f"fight{n}_6_followup")
                t.do("stopat never 0"); t.do("go")
            elif i > 0:
                if wait(lambda f: f["stopped"] or f["me"]["state"] in ("Hurt", "Airborne", "Grabbed"), 2, "flight") and F()["stopped"] and F()["foe"]["state"] in ("Jump", "JumpForward", "Fall"): shot(f"fight{n}_jump{i}")
                t.do("stopat never 0"); t.do("go")
            # what happens, as fast as it can be asked
            seen = []; hit = False; pressed = 0; closest = 999; t0 = time.time()
            while time.time() - t0 < 4:
                f = F(); m, o = f["me"], f["foe"]; e = (m["state"] + m["phase"], o["state"])
                if not seen or seen[-1] != e: seen.append(e)
                if o["state"] == "Hooked": closest = min(closest, abs(o["x"] - m["x"]))
                if o["state"] == "Hooked" and m["state"] == "Idle" and pressed == 0 and i % 3 != 2: t.down("Medium"); time.sleep(.05); t.up("Medium"); pressed = 1
                if o["combo"] >= 2: hit = True
                if m["state"] in ("Idle", "Walk") and o["state"] != "Hooked" and time.time() - t0 > .7: break
            f = F(); hooked = first or any(o == "Hooked" for _, o in seen)
            result.append((round(gap), foe_was, "hooked" if hooked else "missed", "follow-up hit" if hit or first else "", ))
            say(f"  try {i+1}: from {gap:.0f} while he was in {foe_was}: {result[-1][2]} {result[-1][3]}; closest {closest:.0f}; health me {before[0]} > {f['me']['health']}, foe {before[1]} > {f['foe']['health']}")
            say("     ", " | ".join(m + "/" + o for m, o in seen)[:420])
            if not f["run"]: t.until(lambda s: s["fight"]["run"], 40)
        # too little health
        t.do("health 0 2500"); wait(lambda f: f["me"]["state"] in ("Idle", "Walk", "Crouch"), 6, "free"); t.do("cpu off"); time.sleep(.6); t.do("health 0 2500"); e = F()["me"]["entered"]
        t.down("Harpoon"); time.sleep(.12); shot(f"fight{n}_7_refused"); t.up("Harpoon"); f = F()
        say(f"  at 2500 health: label '{f['label']}', health {f['me']['health']}, state {f['me']['state']}")
        t.do("health 0 2501"); t.do("guard 1"); time.sleep(1.6); t.do("guard 1"); t.down("Harpoon"); time.sleep(.1); t.up("Harpoon"); f = F(); say(f"  at 2501 health: state {f['me']['state']}, health {f['me']['health']}")
        wait(lambda f: f["me"]["state"] == "Idle" and f["foe"]["state"] != "Hooked", 6, "over"); t.do("health 0 9000"); t.do("burst full"); time.sleep(.2)
        t.down("Burst"); time.sleep(.1); say("  burst button:", F()["me"]["state"]); t.up("Burst")
        t.do("cpu on"); return result
    def level():
        """Through the level until the next opponent talks."""
        end = time.time() + 110
        while time.time() < end:
            a = t.ask(); p = a.get("platformer")
            if a.get("fight", {}).get("dialogue") or a["scene"] == "Intro": return
            if not p or p["locked"]: time.sleep(.2); continue
            if not p["grounded"]: time.sleep(.05); continue
            platformer(t, p["part"], 30, say=say)
        say("  ! never got through the level")
    level()
    r1 = fight(1)
    # win: two rounds, each with the last bit of health taken by real hits
    def win():
        for k in range(2):
            t.until(lambda s: not s.get("fight") or s["fight"]["run"], 60); end = time.time() + 40
            while time.time() < end:
                s = t.ask()
                if not s.get("fight") or not s["fight"]["run"]: break
                t.do("health 0 10000"); f = s["fight"]; t.do("health 1 60"); gap = f["foe"]["x"] - f["me"]["x"]
                t.do("guard 1"); t.down("Harpoon"); time.sleep(.06); t.up("Harpoon"); time.sleep(.75)
                for _ in range(6): t.down("Light"); time.sleep(.05); t.up("Light"); time.sleep(.09)
            say("  round over"); time.sleep(3)
            if t.ask().get("platformer"): return
        t.until(lambda s: s.get("platformer"), 60, say="the level never came back")
    win(); say("won, back in the level"); time.sleep(1.5)
    level()
    r2 = fight(2)
    say("first opponent:", r1); say("second opponent:", r2)
    say("problems:", [l for l in b.log if l[0] in ("dialog", "exception", "error")][:4])
