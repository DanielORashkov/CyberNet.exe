"""Plays fights with the simulator in parallel and adds them up.
   sim.py run <config.json> [-n fights per cell] [-p processes] [-s seed] [-c cells]   cells: 1:average:never,2:expert:smart ... or all
   sim.py show <name> [<name> ...]"""
import json, os, subprocess, sys, time, collections, math, argparse
HERE = os.path.dirname(os.path.abspath(__file__))
EXE = os.environ.get("SIM_EXE", r"C:\cntest\Builds\Sim\Sim.exe")
OFF = "CinemachineBrain,CinemachineVirtualCamera,CinemachinePixelPerfect,CinemachineConfiner2D,CinemachineBasicMultiChannelPerlin,CinemachineFramingTransposer,CinemachineGroupComposer,CinemachinePipeline,LaunchCamera,TouchFightCamera,TouchLevelCamera,TouchHud,TouchView,TouchControls,TouchMenus,TouchBlocker,CollisionVisualizer,CanvasScaler,GraphicRaycaster,TextMeshPro,TextMeshProUGUI,Image,Mask,Volume,EventSystem,InputSystemUIInputModule,HorizontalLayoutGroup,Slider,SpriteRenderer,Animator,AudioSource,Light"
SKILLS = ["novice", "average", "expert", "master"]
def cells_of(text):
    if text == "main": return [(l, s, a) for l in (1, 2) for s in SKILLS for a in ("never", "smart", "mash")]
    if text == "phone": return [(l, "phone", a) for l in (1, 2) for a in ("never", "smart", "mash")]
    if text == "single": return [(l, s, a) for l in (1, 2) for s in ("average", "expert") for a in ("harpoon", "vines", "truck")]
    out = []
    for c in text.split(","):
        if ":" not in c: out += cells_of(c); continue
        l, s, a = c.split(":"); out.append((int(l), s, a))
    return out
def run(a):
    cfg = json.load(open(a.config, encoding="utf-8"))
    name = cfg.get("name") or os.path.splitext(os.path.basename(a.config))[0]
    out_dir = os.path.join(HERE, "out", name); os.makedirs(out_dir, exist_ok=True)
    cells = cells_of(a.cells)
    for f in os.listdir(out_dir):
        if f.split("_")[0] in ("r", "cfg", "log") and f.split("_")[1] == str(a.seed): os.remove(os.path.join(out_dir, f))
    base = {k: json.dumps(cfg[k]) for k in ("harpoon", "vines", "truck", "first", "second") if cfg.get(k)}
    base["name"] = name; base["off"] = cfg.get("off", OFF)
    # Small pieces, shared out: every process takes the next one when it is done.
    piece = a.piece
    jobs = []
    for k in range(math.ceil(a.n / piece)):
        for c in cells: jobs.append((c, min(piece, a.n - k * piece), a.seed * 1000 + len(jobs) + 1))
    # one process plays several pieces in a row, so that loading the program counts little
    per = [jobs[i::a.p] for i in range(a.p)]
    procs = []; t0 = time.time()
    for i, js in enumerate(per):
        if not js: continue
        c = dict(base); c["runs"] = [dict(level=l, skill=s, ai=x, fights=n) for (l, s, x), n, _ in js]; c["dump"] = int(a.dump and i == 0); c["trace"] = int(a.trace); c["patience"] = cfg.get("patience", 0.75)
        cp = os.path.join(out_dir, f"cfg_{a.seed}_{i}.json"); json.dump(c, open(cp, "w"))
        op = os.path.join(out_dir, f"r_{a.seed}_{i}.jsonl")
        if os.path.exists(op): os.remove(op)
        lp = os.path.join(out_dir, f"log_{a.seed}_{i}.txt")
        procs.append((subprocess.Popen([EXE, "-batchmode", "-nographics", "-sim", cp, "-out", op, "-seed", str(a.seed * 100 + i), "-logFile", lp], creationflags=0x4000), op, lp))  # below normal priority
    while any(p.poll() is None for p, _, _ in procs):  # a fight that throws an error in every frame never ends and fills the disk
        time.sleep(1)
        for p, op, lp in procs:
            if p.poll() is None and (time.time() - t0 > a.limit or os.path.exists(lp) and os.path.getsize(lp) > 20e6): p.kill(); print("STOPPED (too slow, or an error in every frame):", lp)
    for p, op, lp in procs:
        bad = [l for l in open(lp, encoding="utf-8", errors="replace") if "Exception:" in l and not l.startswith("NullReferenceException")]
        if bad: print("ERRORS in the game:", len(bad), bad[0].strip(), lp)
        if p.returncode: print("exit", p.returncode, lp)
    print(f"{name}: {time.time() - t0:.0f} s")
    show([name])
def load(name):
    d = os.path.join(HERE, "out", name); fights = []
    for f in sorted(os.listdir(d)):
        if f.startswith("r_"):
            for line in open(os.path.join(d, f), encoding="utf-8"):
                x = json.loads(line)
                if "error" in x: print("ERROR", f, x["error"]); continue
                fights.append(x)
    return fights
def mean(v): v = list(v); return sum(v) / len(v) if v else 0
def stats(fs):
    rounds = [r for f in fs for r in f["rounds"]]; n = len(fs); rn = max(1, len(rounds))
    beh = [r for r in rounds if r["behind"]]
    s = dict(n=n, win=mean(f["won"] for f in fs), rwin=mean(r["won"] for r in rounds), sec=mean(r["seconds"] for r in rounds), timeout=mean(r["timeout"] for r in rounds),
        dealt=sum(f["dealt"] for f in fs) / rn, taken=sum(f["taken"] for f in fs) / rn, spent=sum(f["aiSpent"] for f in fs) / rn, afterAi=sum(f["afterAi"] for f in fs) / rn,
        h=sum(f["harpoons"] for f in fs) / rn, hh=sum(f["harpoonHits"] for f in fs) / max(1, sum(f["harpoons"] for f in fs)),
        v=sum(f["vines"] for f in fs) / rn, vh=sum(f["vineHits"] for f in fs) / max(1, sum(f["vines"] for f in fs)),
        t=sum(f["trucks"] for f in fs) / rn, th=sum(f["truckHits"] for f in fs) / max(1, sum(f["trucks"] for f in fs)),
        beh=len(beh) / rn, back=mean(r["won"] for r in beh), combo=max([r["comboMe"] for r in rounds] or [0]), cdmg=max([r["comboDamageMe"] for r in rounds] or [0]), cfr=max([r["comboFramesMe"] for r in rounds] or [0]),
        fcombo=max([r["comboFoe"] for r in rounds] or [0]), fdmg=max([r["comboDamageFoe"] for r in rounds] or [0]), ffr=max([r["comboFramesFoe"] for r in rounds] or [0]), stuck=sum(f["stuck"] for f in fs))
    return s
def show(names, cells=None):
    for name in names:
        g = collections.OrderedDict()
        for f in load(name): g.setdefault((f["level"], f["skill"], f["ai"]), []).append(f)
        print(f"== {name}   (per round: seconds, damage dealt / taken, health spent on AI, damage in combos it opened; H V T = uses per round and share that hit)")
        print(f"{'cell':22s} {'n':>4s} {'fight%':>6s} {'+-':>3s} {'round%':>6s} {'sec':>5s} {'dealt':>6s} {'taken':>6s} {'spent':>6s} {'opened':>6s}  {'H':>4s} {'hit':>4s} {'V':>4s} {'hit':>4s} {'T':>4s} {'hit':>4s}  {'behind':>6s} {'back':>5s}  combo me / foe (hits dmg frames)")
        order = SKILLS + ["phone"]; ais = ["never", "smart", "mash", "harpoon", "vines", "truck"]
        for k in sorted(g, key=lambda k: (k[0], order.index(k[1]) if k[1] in order else 9, ais.index(k[2]))):
            s = stats(g[k]); e = 100 * math.sqrt(max(.0001, s["win"] * (1 - s["win"])) / s["n"])
            print(f"{k[0]} {k[1]:8s} {k[2]:9s}  {s['n']:4d} {100*s['win']:6.0f} {e:3.0f} {100*s['rwin']:6.0f} {s['sec']:5.0f} {s['dealt']:6.0f} {s['taken']:6.0f} {s['spent']:6.0f} {s['afterAi']:6.0f}  {s['h']:4.1f} {100*s['hh']:3.0f}% {s['v']:4.1f} {100*s['vh']:3.0f}% {s['t']:4.1f} {100*s['th']:3.0f}%  {100*s['beh']:5.0f}% {100*s['back']:4.0f}%  {s['combo']} {s['cdmg']} {s['cfr']} / {s['fcombo']} {s['fdmg']} {s['ffr']}" + (f"  STUCK {s['stuck']}" if s["stuck"] else "") + (f" timeouts {100*s['timeout']:.0f}%" if s["timeout"] > .02 else ""))
def why(name, cell):
    fs = [f for f in load(name) if (f["level"], f["skill"], f["ai"]) == cell]; rn = max(1, sum(len(f["rounds"]) for f in fs))
    for key, what in (("from", "his damage came from"), ("by", "he lost health to")):
        c = collections.Counter()
        for f in fs:
            for part in f[key].split(";"):
                if "=" in part: k, v = part.rsplit("=", 1); c[k] += int(v)
        print(f"  {cell}: {what}: " + ", ".join(f"{k} {v / rn:.0f}" for k, v in c.most_common(14)))
    print("   per round: " + ", ".join(f"{k} {sum(f[k] for f in fs) / rn:.1f}" for k in ("normals", "uppercuts", "fireballs", "throws", "hitsTaken", "blocks", "foeBlocks", "refused")))
if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("what"); ap.add_argument("config", nargs="+"); ap.add_argument("-n", type=int, default=20); ap.add_argument("-p", type=int, default=5)
    ap.add_argument("-s", "--seed", type=int, default=1); ap.add_argument("-c", "--cells", default="main"); ap.add_argument("--trace", action="store_true"); ap.add_argument("--dump", action="store_true"); ap.add_argument("--piece", type=int, default=4); ap.add_argument("--limit", type=int, default=3000)
    a = ap.parse_args()
    if a.what == "show": show(a.config)
    elif a.what == "why": [why(a.config[0], c) for c in cells_of(a.cells)]
    else:
        a.config = a.config[0]; run(a)
