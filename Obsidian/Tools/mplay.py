# Vines and truck in the real game, with real keys or real fingers: python mplay.py <url> <pc|phone name>
# The probe looks, freezes a picture, places both, and makes the opponent block, dash or mash. The attacks themselves are pressed for real.
from tour import *
import sys, re
url, kind = sys.argv[1:3]; TAG = sys.argv[3] if len(sys.argv) > 3 else "m1"; D = os.path.join(HERE, "shots", TAG, kind.replace(" ", "_")); os.makedirs(D, exist_ok=True)
start = time.time(); bad = []
def say(*a): print(f"[{kind} {time.time()-start:5.1f}s]", *a, flush=True)
def check(ok, *a):
    say("  ok   " if ok else "  WRONG", *a)
    if not ok: bad.append(" ".join(map(str, a)))

class Pc(Touch):
    def ask(self):
        s = super().ask(); s.setdefault("pressed", []); s.setdefault("fingers", 0); return s
    KEY = {"Light": "j", "Medium": "k", "Heavy": "l", "Grab": "i", "Burst": "p", "Harpoon": "m"}
    def down(self, button): self.b.key(self.KEY[button])
    def up(self, button): self.b.key(self.KEY[button], False)
    def run(self, on): self.b.key("d", on)
    def jump(self, on): self.b.key("w", on)

with Browser() as b:
    if kind == "pc": b.computer(1280, 800); load(b, url, 1); t = Pc(b)
    else: b.phone(kind); b.open(url); tap_to_play(b); t = Touch(b)
    F = lambda: t.ask()["fight"]
    def trace(): return json.loads(b.js("(()=>{window.unityInstance.SendMessage('Probe','Ask','trace');return window.probeAnswer})()"))["fight"]
    def talk():
        t.until(lambda s: s.get("fight", {}).get("dialogue"), 60, say="no dialogue"); time.sleep(.4)
        for i in range(120):
            if kind == "pc": b.press("j")
            else: b.tap(b.w/2, b.h/2)
            time.sleep(.2); s = t.ask()
            if not s["fight"]["dialogue"] and s["scene"] != "Intro": break
        return t.until(lambda s: s.get("fight", {}).get("started") and s["fight"]["run"], 40, say="the round never began")
    def level():
        end = time.time() + 110
        while time.time() < end:
            a = t.ask(); p = a.get("platformer")
            if a.get("fight", {}).get("dialogue") or a["scene"] == "Intro": return
            if not p or p["locked"]: time.sleep(.2); continue
            if not p["grounded"]: time.sleep(.05); continue
            platformer(t, p["part"], 30, say=lambda *a: None)
    def shot(name): b.shot(os.path.join(D, name + ".png"))
    def hold(way, on):
        """Towards him, away from him, or nothing: real key or real thumb."""
        if way == "none": return
        f = F(); right = (f["foe"]["x"] > f["me"]["x"]) == (way == "forward")
        if kind == "pc": b.key("d" if right else "a", on)
        elif on: t.stick(6 if right else 4)
        else: t.stick(5)
    def free(seconds=40): t.until(lambda s: s["fight"]["run"] and s["fight"]["me"]["state"] == "Idle" and s["fight"]["foe"]["state"] in ("Idle", "Walk", "Crouch"), seconds, .02, "both free")
    WAIT = {"none": 3.3, "back": 6.3, "forward": 1.8}; used = {}
    def cooled(way): # by the game's own clock: it stands still while a picture is taken
        t.until(lambda s: s["fightFrame"] < used.get(way, -9999) or s["fightFrame"] >= used.get(way, -9999) + WAIT[way] * 60, 30, .02, "cooldown")
    def ready(way, x=(-50, 50), health=(10000, 10000)):
        t.do("clock"); t.do("foe free"); free(); cooled(way)
        t.do(f"place {x[0]} {x[1]}"); t.do("guard 1"); t.do(f"health 0 {health[0]}"); t.do(f"health 1 {health[1]}"); time.sleep(.9)
    def press(way, seconds=.08):
        hold(way, True); t.down("Harpoon"); time.sleep(seconds); t.up("Harpoon"); hold(way, False); used[way] = t.ask()["fightFrame"]
    def film(way, name, stops, x=(-50, 50), foe="free", health=(10000, 10000), before=None):
        """One attack, stopped for a picture at every one of these moments. Returns what happened."""
        ready(way, x, health); t.do("trace"); t.do("foe " + foe)
        if before: before()
        if stops: t.do(f"stopat {stops[0][0]} {stops[0][1]}")
        press(way)
        for i, (phase, frame) in enumerate(stops):
            try: t.until(lambda s: s["fight"]["stopped"], 6, .01, f"{name}: never {phase} {frame}")
            except AssertionError as e: check(False, str(e)[:120], trace()["trace"][-400:]); break
            time.sleep(.15); shot(f"{name}_{i+1}_{phase.replace(':', '_')}_{frame}")
            t.do(f"stopat {stops[i+1][0]} {stops[i+1][1]}" if i + 1 < len(stops) else "stopat never 0"); t.do("go")
        t.do("stopat never 0"); t.do("go"); time.sleep(.5)
        t.until(lambda s: s["fight"]["me"]["state"] == "Idle" and s["fight"]["foe"]["state"] in ("Idle", "Walk", "Crouch", "Block", "BlockLow", "Attack", "Dash", "Run", "Grab"), 8, .02, name + ": free again")
        t.do("foe free"); return trace()
    def states(f, who=1): return [w for w in dict.fromkeys(x.split(": ", 1)[1].split(" ")[who] for x in f["trace"].split(";") if x)]
    # ------------------------------------------------------------------ from the first level into the fight
    level(); s = talk()["fight"]; say(f"fight {s['number']} begins"); t.do("cpu off"); time.sleep(.5)
    ready("none")
    # ---- the vines
    f = film("none", "vines", [("vine:Growing", 3), ("vine:Growing", 4), ("vine:Holding", 1), ("vine:Holding", 16), ("vine:Holding", 60)])
    check(f["me"]["health"] == 8500 and f["foe"]["health"] == 10000, "vines, standing: cost", 10000 - f["me"]["health"], "damage", 10000 - f["foe"]["health"], "held", f["rooted"], "frames =", round(f["rooted"]/60, 2), "s", states(f), "| me", states(f, 0))
    check(89 <= f["rooted"] <= 91, "the stun is 1.5 s")
    f = film("none", "vines_left", [("vine:Holding", 16)], x=(50, -50)); check("Rooted" in states(f) and "Vines" in states(f, 0) and "Truck" not in states(f, 0) and "Harpoon" not in states(f, 0), "vines with him on my left", states(f), states(f, 0))
    f = film("none", "vines_blocked", [("vine:Blocked", 2)], foe="block"); check("Rooted" not in states(f) and "Block" in states(f), "vines, he blocks", states(f), "damage", 10000 - f["foe"]["health"])
    f = film("none", "vines_blocked_low", [], foe="low"); check("Rooted" not in states(f) and "BlockLow" in states(f), "vines, he blocks low", states(f))
    for way in ("dashin", "dashaway"):
        f = film("none", "vines_" + way, [("vine:Holding", 1)], foe=way + " 6"); check(89 <= f["rooted"] <= 91 and "Dash" in states(f), "vines,", way, states(f), "held", f["rooted"])
    f = film("none", "vines_jump", [("vine:Holding", 1), ("vine:Holding", 20)], foe="jump 5"); check(89 <= f["rooted"] <= 91, "vines, he jumps off late", states(f), "held", f["rooted"], "+ dragged down for", f["rootedAir"])
    f = film("none", "vines_jump_early", [], foe="jump 1"); say("  ", "vines, he jumps at once:", states(f), "held", f["rooted"])
    def hook():
        press("forward"); t.until(lambda s: s["fight"]["foe"]["state"] == "Hooked", 3, .01, "never hooked"); time.sleep(.12)
    f = film("none", "vines_pulled", [("vine:Growing", 5), ("vine:Holding", 1), ("vine:Holding", 20)], x=(-90, 90), before=hook); check(89 <= f["rooted"] <= 91 and "Hooked" in states(f), "harpoon into vines", states(f), "| me", states(f, 0), "held", f["rooted"], "cost", 10000 - f["me"]["health"], "damage", 10000 - f["foe"]["health"])
    def mash(): time.sleep(.0)
    ready("none"); t.do("trace"); press("none"); t.until(lambda s: s["fight"]["foe"]["state"] == "Rooted", 2, .01, "never held"); t.do("foe mash"); t.until(lambda s: s["fight"]["foe"]["state"] != "Rooted", 4, .01, "never let go"); f = trace(); t.do("foe free")
    first = [x for x in f["trace"].split(";") if x]; inside = [x.split(" ")[2] for x in first if " Rooted " in x]; check(89 <= f["rooted"] <= 91 and set(inside) == {"Rooted"}, "held, he mashes everything: held", f["rooted"], "health", f["foe"]["health"], states(f)[:4])
    # ---- pressed together, but M a moment before the direction
    for way, state in (("forward", "Harpoon"), ("back", "Truck")):
        ready(way); ready("none"); t.do("trace"); t.down("Harpoon"); hold(way, True); time.sleep(.08); t.up("Harpoon"); hold(way, False); used[way] = used["none"] = t.ask()["fightFrame"]; time.sleep(.3); f = trace()
        say("  ", f"M, and {way} right after it:", states(f, 0), "cost", 10000 - f["me"]["health"])
    # ---- signs
    ready("none"); press("none"); time.sleep(1.4); free(); before = F()["me"]["health"]; press("none"); time.sleep(.14); f = F(); shot("sign_not_ready"); check("NOT READY" in f["label"] and f["me"]["health"] == before, "again too early:", f["label"], f["me"]["state"])
    ready("back", health=(3333, 10000)); press("back"); time.sleep(.12); f = F(); shot("sign_health"); check(f["me"]["health"] == 3333 and f["me"]["state"] == "Idle", "truck with 3333 health:", f["label"], f["me"]["state"]); used["back"] = -9999
    # ---- the truck
    f = film("back", "truck", [("truck:Warning", 14), ("truck:Falling", 8), ("truck:Falling", 9), ("truck:Landed", 1), ("truck:Landed", 20), ("truck:Leaving", 12)])
    check(f["me"]["health"] == 6667 and f["foe"]["health"] == 7500, "truck, standing: cost", 10000 - f["me"]["health"], "damage", 10000 - f["foe"]["health"], states(f), "| me", states(f, 0))
    t.until(lambda s: s["fight"]["left"] == 0, 5, .05, "something of it is left"); shot("truck_7_gone")
    f = film("back", "truck_left", [("truck:Falling", 14), ("truck:Landed", 3)], x=(50, -50)); check(f["foe"]["health"] == 7500 and "Truck" in states(f, 0) and "Vines" not in states(f, 0), "truck with him on my left", states(f, 0), 10000 - f["foe"]["health"])
    f = film("back", "truck_blocked", [("truck:Landed", 3)], foe="block"); check(f["foe"]["health"] == 9375, "truck, he blocks: damage", 10000 - f["foe"]["health"], states(f))
    f = film("back", "truck_dodged", [("truck:Landed", 3)], foe="dashaway 32"); check(f["foe"]["health"] == 10000, "truck, he dashes away: damage", 10000 - f["foe"]["health"], states(f))
    f = film("back", "truck_wall", [("truck:Falling", 14), ("truck:Landed", 3), ("truck:Leaving", 12)], x=(20, 110)); check(f["foe"]["health"] == 7500, "truck at the wall: damage", 10000 - f["foe"]["health"], states(f))
    # ---- the whole combo, played through without stopping
    ready("back"); ready("none", (-90, 90)); t.do("trace"); press("forward"); t.until(lambda s: s["fight"]["foe"]["state"] == "Hooked", 3, .01, "never hooked")
    time.sleep(.45); press("none"); t.until(lambda s: s["fight"]["foe"]["state"] == "Rooted", 3, .01, "vines out of the pull"); t.until(lambda s: s["fight"]["me"]["state"] == "Idle", 3, .01); press("back"); t.until(lambda s: s["fight"]["foe"]["state"] not in ("Rooted", "Hooked"), 4, .01, "the truck")
    time.sleep(.1); shot("combo_truck"); f = trace(); check("Airborne" in states(f), "harpoon > vines > truck: cost", 10000 - f["me"]["health"], "damage", 10000 - f["foe"]["health"], states(f), "| me", states(f, 0))
    # ---- everything else still works
    for button, wanted in (("Light", "5L"), ("Medium", "5M"), ("Heavy", "5H"), ("Grab", "Grab")):
        t.do("foe free"); free(); t.do("place -12 12"); time.sleep(.5); t.down(button); seen = set(); end = time.time() + .4
        while time.time() < end: x = F()["me"]; seen.add(x["state"] + ":" + x["move"])
        t.up(button); check(any(wanted in x or wanted in ("Grab",) and "Throw" in x for x in seen), button, sorted(seen))
    ready("forward"); press("forward"); t.until(lambda s: s["fight"]["foe"]["state"] == "Hooked", 3, .01, "harpoon"); say("  ok    harpoon alone")
    # ---- the round ends while he is held; the next one is clean
    ready("none", (-14, 14), (10000, 60)); press("none"); t.until(lambda s: s["fight"]["foe"]["state"] == "Rooted", 2, .01, "held"); time.sleep(.4); before = F()["score"]
    for _ in range(8):
        t.press("Medium"); time.sleep(.3)
        if not F()["run"]: break
    time.sleep(.3); shot("knocked_out_in_the_vines"); f = t.until(lambda s: s["fight"]["score"] != before, 12, .02, "the score never changed")["fight"]; say("knocked out while held: score", before, ">", f["score"])
    s = t.until(lambda s: s["fight"]["run"] and s["fight"]["me"]["state"] == "Idle", 40, .05, "the next round")["fight"]; check(s["left"] == 0 and s["foe"]["state"] != "Rooted" and s["foe"]["health"] == 10000, "next round: left over", s["left"], s["foe"]["state"], s["foe"]["health"])
    # ... and with the truck in the air
    ready("back", (-14, 14), (10000, 60)); press("back"); t.until(lambda s: s["fight"]["me"]["state"] == "Idle", 4, .01); t.until(lambda s: not s["fight"]["run"], 6, .02, "the truck should knock him out"); time.sleep(.15); shot("knocked_out_by_the_truck"); say("the truck knocks him out:", F()["foe"]["state"])
    # ------------------------------------------------------------------ the second opponent, fighting for real
    t.until(lambda s: s.get("platformer") or s["fight"]["number"] == 2 or s["fight"].get("dialogue"), 60, .2, "after the first fight"); t.do("cpu on"); level(); s = talk()["fight"]; say(f"fight {s['number']} begins"); shot("second_begins")
    count = {}
    for n in range(10):
        way = "back" if n % 3 == 2 else "none"
        t.until(lambda s: s["fight"]["run"] and s["fight"]["me"]["state"] in ("Idle", "Walk") and s["fight"]["foe"]["state"] in ("Idle", "Walk", "Crouch", "Run"), 30, .01, "a quiet moment"); cooled(way)
        t.do("health 0 10000"); t.do("health 1 10000"); t.do("guard 1")
        try: t.until(lambda s: s["fight"]["run"] and s["fight"]["me"]["state"] in ("Idle", "Walk"), 10, .01, "free")
        except AssertionError: continue
        t.do("trace"); press(way); time.sleep(1.2); f = trace(); x = f["trace"]
        what = "vines " + ("not cast" if "Vines" not in x else "held him" if "Rooted" in x else "blocked" if "vines Blocked" in x else "missed" if "vines Missed" in x else "I was hit") if way == "none" else "truck " + ("not cast" if "Truck" not in x else "hit, blocked" if " hit" in x and "Block" in x else "hit" if " hit" in x else "avoided" if "truck Landed" in x else "I was hit")
        count[what] = count.get(what, 0) + 1
    say("second opponent:", count)
    say("problems:", [l for l in b.log if l[0] in ("dialog", "exception", "error")][:3], "WRONG:", bad)
