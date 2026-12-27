# Common steps for playing the game from a script
import time
from phone import *
def load(b, url="http://localhost:8124/", settle=4):
    b.open(url); t0=time.time()
    while time.time()-t0<90:
        time.sleep(0.5)
        try:
            if b.js("(()=>{const l=document.querySelector('#unity-loading-bar');return !!document.querySelector('canvas')&&document.readyState==='complete'&&(!l||getComputedStyle(l).display==='none')})()"): break
        except Exception: pass
    print("loaded after", round(time.time()-t0,1)); time.sleep(settle)

class Keys:
    """Left, right and jump by key; the touch version has the same three calls."""
    def __init__(self, b): self.b = b
    def run(self, on): self.b.key('d', on)
    def jump(self, on): self.b.key('w', on)

def part1(c):
    c.run(True); time.sleep(1.05); c.jump(True); time.sleep(0.45); c.jump(False)   # over the first pit
    time.sleep(0.55); c.jump(True); time.sleep(0.45); c.jump(False)                # off the block, out of the picture on the right
    time.sleep(0.75); c.run(False); time.sleep(0.5)

def part2(c):
    c.run(True); c.jump(True); time.sleep(0.74); c.run(False); c.jump(False); time.sleep(0.35)      # onto the first block
    c.run(True); c.jump(True); time.sleep(0.1); c.jump(False); time.sleep(0.36); c.run(False); time.sleep(0.35)  # a short hop onto the second
    c.run(True); c.jump(True); time.sleep(0.5); c.jump(False); time.sleep(1.0); c.run(False)                    # over to the enemy
