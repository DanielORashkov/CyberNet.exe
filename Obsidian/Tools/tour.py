# Plays the whole game with fingers in the hidden browser: platformer, dialogue, fight, menus. Pictures go to shots/<tag>.
import sys, os, json, time, math
from touchplay import *
URL = "http://localhost:8124/"
OUT = os.path.join(HERE, "shots")

def platformer(t, part, timeout=40, say=print):
    """Runs right and jumps whenever the ground ahead is missing or higher than his feet, until the part changes or the fight begins."""
    s = json.loads(t.b.js("(()=>{window.unityInstance.SendMessage('Probe','Ask','ground');return window.probeAnswer})()"))
    ground = s["ground"]; width = ground[1][0] - ground[0][0]
    def tops(x):
        for c in ground:
            if c[0] <= x < c[0] + width: return c[1:]
        return []
    t.run(True); end = time.time() + timeout; jumps = 0; jumping = False; since = 0
    while time.time() < end:
        s = t.ask()
        p = s.get("platformer")
        if not p or p["part"] != part or p["locked"]: break
        feet = p["y"] - 0.0; x = p["x"]
        if jumping and (time.time() - since > 0.42): t.jump(False); jumping = False
        if p["grounded"] and not jumping:
            here = [y for y in tops(x) if y <= feet + 0.3]
            level = max(here) if here else feet
            ahead = tops(x + 0.55)
            blocked = any(level + 0.2 < y < level + 2.8 for y in ahead)
            pit = not any(level - 0.2 <= y <= level + 0.2 for y in ahead)
            if blocked or pit: t.jump(True); jumping = True; since = time.time(); jumps += 1
        time.sleep(0.004)
    if jumping: t.jump(False)
    t.run(False)
    say(f"part {part} left after {time.time() - end + timeout:.1f} s with {jumps} jumps, now", s.get("platformer") or s["scene"], s["pressed"], s["fingers"], s["touch"])
    return s

def skip_dialogue(t):
    t.until(lambda s: s["scene"] == "Intro", 40, say="no dialogue"); time.sleep(0.5)
    end = time.time() + 40
    while time.time() < end:
        t.b.tap(t.b.w / 2, t.b.h / 2)
        time.sleep(0.25)
        if t.ask()["scene"] != "Intro": break
    return t.until(lambda s: s["scene"] == "Fight" and s["fight"]["started"], 40, say="the round never started")

def ready(t, x=(-50, 50)):
    t.until(lambda s: s["fight"]["me"]["state"] == "Idle" and s["fight"]["foe"]["state"] in ("Idle", "Walk"), 12, say="he never stands still")
    t.do(f"place {x[0]} {x[1]}"); t.do("burst full"); t.do("meter 3000"); time.sleep(0.25)

def states(t, seconds):
    """Every state and move he goes through in this time."""
    seen = []; end = time.time() + seconds
    while time.time() < end:
        s = t.ask()["fight"]["me"]; m = s["state"] + ":" + s["move"]
        if not seen or seen[-1] != m: seen.append(m)
    return seen

def every_move(t, say=print):
    """All of the moves, as a player would do them. Returns what did not come out."""
    wrong = []
    def check(what, seen, wanted):
        ok = any(wanted in m for m in seen); say(("  ok   " if ok else "  WRONG"), what, seen[:7])
        if not ok: wrong.append(what)
    for what, direction, button, wanted in [
        ("light", 5, "Light", "5L"), ("medium", 5, "Medium", "5M"), ("heavy", 5, "Heavy", "5H"),
        ("crouching light", 2, "Light", "2L"), ("crouching medium", 2, "Medium", "2M"), ("crouching heavy", 2, "Heavy", "2H"),
        ("overhead", 6, "Medium", "6M"), ("grab", 5, "Grab", "Grab")]:
        ready(t); t.stick(direction); time.sleep(0.1); t.down(button); seen = states(t, 0.35); t.up(button); t.stick(5); check(what, seen, wanted)
    for button, wanted in [("Light", "JL"), ("Medium", "JM"), ("Heavy", "JH")]:
        for direction in (8, 9, 7):
            ready(t); t.stick(direction); time.sleep(0.15); t.stick(5); time.sleep(0.1); t.down(button); seen = states(t, 0.3); t.up(button)
            check(f"jump {direction} {button}", seen, wanted)
    for button, cost in [("Light", 0), ("Medium", 0), ("Heavy", 0), ("Boost", 250), ("Super", 500)]:
        ready(t); t.until(lambda s: True); time.sleep(2.2); before = t.ask()["fight"]["me"]["meter"]
        t.quarter(4); t.down(button); time.sleep(0.12); after = t.ask()["fight"]["me"]["meter"]; seen = states(t, 0.3); t.up(button); t.stick(5)
        ok = before - after == cost and not any(":5" in m or ":2" in m or ":6" in m for m in seen); say(("  ok   " if ok else "  WRONG"), f"fireball {button}: meter {before}->{after}", seen[:6])
        if not ok: wrong.append(f"fireball {button}")
    for button, wanted, cost in [("Heavy", "6H", 0), ("Boost", "9H", 250), ("Super", "8H", 1000)]:
        ready(t); time.sleep(2.2); before = t.ask()["fight"]["me"]["meter"]
        t.quarter(6); t.down(button); time.sleep(0.08); after = t.ask()["fight"]["me"]["meter"]; seen = states(t, 0.4); t.up(button); t.stick(5)
        check(f"uppercut {button}: meter {before}->{after}", seen, wanted)
        if before - after != cost: wrong.append(f"uppercut {button} cost {before - after}")
    ready(t); t.down("Burst"); seen = states(t, 0.3); t.up("Burst"); check("burst", seen, "Burst")
    for direction, wanted in [(6, "Dash:"), (4, "DashBack:")]:
        ready(t); t.stick(direction); time.sleep(0.05); t.stick(5); time.sleep(0.05); t.stick(direction); seen = states(t, 0.2); t.stick(5); check(f"dash {direction}", seen, wanted)
    ready(t, (-12, 12)); t.press("Grab"); seen = states(t, 0.8); check("throw", seen, "Throw")
    return wrong

def console(b):
    bad = [l for l in b.log if l[0] in ("error", "exception", "warning", "dialog")]
    return bad
