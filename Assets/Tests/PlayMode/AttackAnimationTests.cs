using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// Every attack shows its own clip (FighterSheet.moves) in the real fight: the clip of the move he is doing, its strike
/// frame on screen exactly while the move can hit (its hitbox is out), its frames only ever going forward, played to the
/// end, and back to standing when the move is over. Also when something cuts it short: a hit, a knockout, the next attack,
/// a jump out of a fireball cast.
/// </summary>
public class AttackAnimationTests : FightTestBase
{
    private static readonly string[] Moves =
        { "5L", "2L", "JL", "5M", "2M", "JM", "6M", "5H", "2H", "JH", "6H", "8H", "9H", "Grab", "Throw",
          FighterSheet.PsychicBurst, FighterSheet.Fireball, FighterSheet.SuperFireball, FighterSheet.BoostedFireball };
    /// <summary>Moves without a hitbox: the throw and the burst are spread over their length, the casts play at their speed.</summary>
    private static readonly string[] WithoutHitbox =
        { "Throw", FighterSheet.PsychicBurst, FighterSheet.Fireball, FighterSheet.SuperFireball, FighterSheet.BoostedFireball };

    private AttackClipWatcher _watch;

    [UnityTest]
    public IEnumerator BothFighters_HaveAClipForEveryAttack()
    {
        yield return null;
        foreach (PlayerNetwork fighter in new[] { _me, _foe })
        {
            FighterSheet sheet = DrawingOf(fighter).Sheet;
            foreach (string move in Moves)
            {
                FighterSheet.Clip clip = sheet.ClipOf(move);
                Assert.IsNotNull(clip, $"{sheet.name}: no clip for {move}");
                foreach (Sprite frame in clip.frames) Assert.IsNotNull(frame, $"{sheet.name} {move}: a missing frame");
                Assert.AreEqual(clip.frames.Length, clip.holds.Length, $"{sheet.name} {move}: a hold for every frame");
                Assert.IsFalse(clip.loop, $"{sheet.name} {move}: an attack plays once");
                if (System.Array.IndexOf(WithoutHitbox, move) >= 0)
                    Assert.AreEqual(-1, clip.hitFrame, $"{sheet.name} {move}: no strike frame");
                else
                    Assert.That(clip.hitFrame, Is.InRange(0, clip.frames.Length - 1), $"{sheet.name} {move}: strike frame");
            }
        }
    }

    [UnityTest]
    public IEnumerator GroundAttack_ShowsItsOwnClip_StrikeWhileItCanHit_ThenStands(
        [Values("5L", "2L", "5M", "2M", "5H", "2H", "6M", "Grab")] string move)
    {
        yield return Ready(FarAway);
        Watch(_me);
        Keys(KeysFor(move));
        yield return Until(() => _me.animation == move && _me.state is "Attack" or "Grab", $"No {move}", 12);
        Keys();
        yield return UntilStanding(_me);
        CheckMove(move, wholeClip: true);
    }

    [UnityTest]
    public IEnumerator AirAttack_ShowsItsOwnClip_StrikeWhileItCanHit_ThenLands([Values("JL", "JM", "JH")] string move)
    {
        yield return Ready(FarAway);
        Watch(_me);
        Keys(Key.W);
        yield return Until(() => _me.state == "Jump", "No jump", 20);
        Keys();
        yield return Frames(2);
        Keys(move == "JL" ? Key.J : move == "JM" ? Key.K : Key.L);
        yield return Until(() => _me.animation == move && _me.state == "Attack", $"No {move}", 12);
        Keys();
        yield return UntilStanding(_me);
        CheckMove(move, wholeClip: false); // landing can cut it short
        Assert.IsTrue(_watch.Seen.Exists(s => s.clip == "jump"), "Never drawn jumping");
    }

    [UnityTest]
    public IEnumerator Uppercut_ShowsItsOwnClip_StrikeWhileItCanHit_ThenStands([Values("6H", "8H", "9H")] string move)
    {
        yield return Ready(FarAway);
        Watch(_me);
        bool cast = move == "6H" ? Cast() : move == "8H" ? CastSuperUppercut() : CastBoostedUppercut();
        Assert.IsTrue(cast, $"No {move}");
        yield return Until(() => _me.animation == move && _me.state == "Attack", $"No {move}", 12);
        yield return UntilStanding(_me);
        CheckMove(move, wholeClip: true);
    }

    [UnityTest]
    public IEnumerator Throw_ShowsTheGrabThenOneFrameForEachPartOfTheThrow()
    {
        yield return Ready(Close);
        Watch(_me);
        yield return Tap(Key.I);
        yield return Until(() => _me.state == "Throw", "The grab never turned into a throw", 30);
        yield return UntilStanding(_me);
        CheckMove("Grab", wholeClip: false, mustStrike: false); // it turns into the throw as soon as it has him
        List<AttackClipWatcher.Shown> throwing = _watch.Seen.FindAll(s => s.state == "Throw");
        Assert.IsNotEmpty(throwing);
        foreach (AttackClipWatcher.Shown s in throwing)
        {
            Assert.AreEqual("Throw", s.clip, $"Throw frame {s.animationFrames}");
            Assert.AreEqual(s.cel, s.frame, $"Throw frame {s.animationFrames}: the drawing should follow the throw's parts");
        }
        Assert.AreEqual(throwing[0].frames - 1, throwing[throwing.Count - 1].frame, "The throw was not drawn to the end");
    }

    [UnityTest]
    public IEnumerator PsychicBurst_PlaysOnceOverItsWholeLength()
    {
        yield return Ready(FarAway);
        Watch(_me);
        Keys(Key.M);
        yield return Until(() => _me.state == PsychicBurstState.MoveName, "No burst", 12);
        Keys();
        yield return UntilStanding(_me);
        List<AttackClipWatcher.Shown> burst = _watch.Seen.FindAll(s => s.state == PsychicBurstState.MoveName);
        Assert.That(burst.Count, Is.InRange(PsychicBurstState.DurationFrames - 2, PsychicBurstState.DurationFrames + 2), "Burst length");
        AssertForward(burst, FighterSheet.PsychicBurst);
        Assert.AreEqual(0, burst[0].frame, "It should start at the first frame");
        Assert.AreEqual(burst[0].frames - 1, burst[burst.Count - 1].frame, "It should end on the last frame");
    }

    [UnityTest]
    public IEnumerator FireballCast_ShowsItsOwnClip_ThenStands(
        [Values(AttackButton.Heavy, AttackButton.MediumHeavy, AttackButton.LightMedium)] AttackButton button)
    {
        yield return Ready(FarAway);
        Watch(_me);
        string move = PowerItem.IsSuperButton(button) ? FighterSheet.SuperFireball
            : PowerItem.IsBoostButton(button) ? FighterSheet.BoostedFireball : FighterSheet.Fireball;
        bool cast;
        if (PowerItem.IsSuperButton(button)) cast = CastSuperFireball();
        else
        {
            if (PowerItem.IsBoostButton(button)) _me.arcanaGauge = SuperFireball.BoostCost;
            cast = CastFireball(button);
        }
        Assert.IsTrue(cast, $"No {move}");
        int from = _watch.Seen.Count;
        yield return Frames(80);
        List<AttackClipWatcher.Shown> after = _watch.Seen.GetRange(from, _watch.Seen.Count - from);
        Assert.AreEqual(move, after[0].clip, "The cast should show at once: the fireball is out at once");
        Assert.AreEqual(0, after[0].frame, "It should start with the throw");
        int shown = after.FindAll(s => s.clip == move).Count;
        Assert.That(shown, Is.InRange(10, 60), $"{move} on screen for {shown} frames");
        AssertForward(after.FindAll(s => s.clip == move), move);
        Assert.AreEqual("idle", after[after.Count - 1].clip, "He should be back to standing");
        Assert.IsFalse(after.FindLastIndex(s => s.clip == move) > after.FindIndex(s => s.clip == "idle"),
            "The cast came back after he was standing again");
    }

    [UnityTest]
    public IEnumerator Cast_StopsWhenHeJumps()
    {
        yield return Ready(FarAway);
        Watch(_me);
        Assert.IsTrue(CastFireball(AttackButton.Heavy), "No fireball");
        yield return Frames(2);
        Keys(Key.W);
        yield return Until(() => _me.state == "Jump", "No jump", 20);
        Keys();
        yield return Frames(2);
        foreach (AttackClipWatcher.Shown s in _watch.Seen)
            if (s.state is "PreJump" or "Jump" or "Fall")
                Assert.AreNotEqual(FighterSheet.Fireball, s.clip, $"Still casting in {s.state}");
        yield return UntilStanding(_me);
    }

    [UnityTest]
    public IEnumerator HitInTheMiddleOfAnAttack_ShowsTheHitAtOnce_ThenStands()
    {
        yield return Ready(FarAway);
        Watch(_me);
        Keys(Key.L);
        yield return Until(() => _me.animation == "5H" && _me.state == "Attack" && _me.animationFrames >= 10, "No 5H", 30);
        Keys();
        ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Light), _me.position);
        yield return Until(() => _me.state != "Attack", "Never hit", 20);
        yield return Frames(1);
        AttackClipWatcher.Shown hit = _watch.Seen.Find(s => s.state != "Attack" && s.state != "Idle");
        string expected = hit.state is "Hurt" or "HurtAir" ? "hurt" : hit.state.StartsWith("Block") ? "block" : "down";
        Assert.AreEqual(expected, hit.clip, $"The first frame of the hit ({hit.state}) should already show it");
        AssertNoAttackClipOutsideAttacks();
        yield return UntilStanding(_me);
    }

    [UnityTest]
    public IEnumerator KnockedOutInTheMiddleOfAnAttack_FallsDown()
    {
        yield return Ready(FarAway);
        Watch(_me);
        Keys(Key.L);
        yield return Until(() => _me.animation == "5H" && _me.state == "Attack" && _me.animationFrames >= 10, "No 5H", 30);
        Keys();
        _me.health = _me.healthRecoverable = 1;
        ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Heavy), _me.position);
        yield return Until(() => _me.state == "Death", "Never knocked out", 240);
        yield return Frames(2);
        Assert.AreEqual("down", _watch.Seen[_watch.Seen.Count - 1].clip, "Knocked out, he should be drawn down");
        AssertNoAttackClipOutsideAttacks();
    }

    [UnityTest]
    public IEnumerator NextAttack_StartsItsOwnClipFromTheBeginning()
    {
        // A chain: the light one hits, the medium one comes out of it.
        yield return Ready(Close);
        Watch(_me);
        Keys(Key.J);
        yield return Until(() => _foe.state == "Hurt", "The light attack never hit", 30);
        Keys(Key.K);
        yield return Until(() => _me.animation == "5M" && _me.state == "Attack", "No 5M out of the 5L", 30);
        Keys();
        yield return UntilStanding(_me);
        CheckMove("5L", wholeClip: false);
        CheckMove("5M", wholeClip: true);
        Assert.AreEqual(0, _watch.Seen.Find(s => s.clip == "5M").frame, "The 5M should start at its first frame");

        // The same one again: it starts over.
        yield return Ready(FarAway);
        Watch(_me);
        yield return Tap(Key.J);
        yield return UntilStanding(_me);
        Keys(Key.J);
        yield return Until(() => _me.state == "Attack", "No second 5L", 12);
        Keys();
        yield return UntilStanding(_me);
        int starts = 0;
        for (int i = 0; i < _watch.Seen.Count; i++)
            if (_watch.Seen[i].clip == "5L" && (i == 0 || _watch.Seen[i - 1].clip != "5L"))
            {
                starts++;
                Assert.AreEqual(0, _watch.Seen[i].frame, "Each 5L should start at its first frame");
            }
        Assert.AreEqual(2, starts, "Two 5Ls");
        CheckMove("5L", wholeClip: true);
    }

    [UnityTest]
    public IEnumerator Cyborg_ShowsHisOwnClips([Values("5L", "2L", "5M", "2M", "5H", "2H")] string move)
    {
        yield return Ready(FarAway);
        Watch(_foe);
        ReleaseFoe();
        NetworkInput.TWO_DOWN_INPUT = move[0] == '2';
        NetworkInput.TWO_LIGHT_INPUT = move[1] == 'L';
        NetworkInput.TWO_MEDIUM_INPUT = move[1] == 'M';
        NetworkInput.TWO_HEAVY_INPUT = move[1] == 'H';
        yield return Until(() => _foe.animation == move && _foe.state == "Attack", $"No {move} from the Cyborg", 12);
        yield return FoeHolds(Vector2Int.zero);
        yield return UntilStanding(_foe);
        CheckMove(move, wholeClip: true);
    }

    // ---------------------------------------------------------------- helpers

    private static Key[] KeysFor(string move) => move switch
    {
        "5L" => new[] { Key.J }, "2L" => new[] { Key.S, Key.J },
        "5M" => new[] { Key.K }, "2M" => new[] { Key.S, Key.K },
        "5H" => new[] { Key.L }, "2H" => new[] { Key.S, Key.L },
        "6M" => new[] { Key.D, Key.K }, // facing right
        _ => new[] { Key.I },
    };

    private static FighterAnimation DrawingOf(PlayerNetwork fighter)
    {
        foreach (FighterAnimation drawing in Object.FindObjectsByType<FighterAnimation>(FindObjectsSortMode.None))
            if (drawing.GetComponent<FighterSkin>().SimPlayer == fighter) return drawing;
        Assert.Fail("No drawing with frames for " + fighter.playerStats.name);
        return null;
    }

    private void Watch(PlayerNetwork fighter)
    {
        if (_watch != null) Object.Destroy(_watch.gameObject);
        _watch = new GameObject("AttackClipWatcher").AddComponent<AttackClipWatcher>();
        _watch.Follow(DrawingOf(fighter), fighter);
    }

    private IEnumerator UntilStanding(PlayerNetwork fighter)
    {
        yield return Until(() => fighter.state == "Idle" && _watch.Seen.Count > 0 && _watch.Seen[_watch.Seen.Count - 1].clip == "idle",
            "Never drawn standing again", 400);
    }

    /// <summary>
    /// While he does the move: its own clip, the strike frame exactly while it can hit, the wind-up before, the rest after,
    /// never going back. Played to the end if nothing cut it short.
    /// </summary>
    private void CheckMove(string move, bool wholeClip, bool mustStrike = true)
    {
        List<AttackClipWatcher.Shown> doing = _watch.Seen.FindAll(s => s.animation == move && s.state is "Attack" or "Grab");
        Assert.IsNotEmpty(doing, $"{move} never came out");
        AssertForward(doing, move);
        foreach (List<AttackClipWatcher.Shown> once in EachTime(doing))
        {
            bool struck = false;
            foreach (AttackClipWatcher.Shown s in once)
            {
                string at = $"{move} at its frame {s.animationFrames}: showed {s.frame}";
                Assert.That(s.hitFrame, Is.InRange(0, s.frames - 1), $"{move}: no strike frame");
                if (s.canHit)
                {
                    Assert.AreEqual(s.hitFrame, s.frame, $"{at}, it can hit: the strike ({s.hitFrame}) should be on screen");
                    struck = true;
                }
                else if (!struck) Assert.Less(s.frame, s.hitFrame, $"{at}: the strike before it can hit");
                else if (!s.hitsLater && s.hitFrame < s.frames - 1) Assert.Greater(s.frame, s.hitFrame, $"{at}: the strike after it stopped hitting");
                else Assert.GreaterOrEqual(s.frame, s.hitFrame, at);
            }
            if (mustStrike) Assert.IsTrue(struck, $"{move}: the strike frame never showed");
        }
        if (wholeClip) Assert.AreEqual(doing[0].frames - 1, doing[doing.Count - 1].frame, $"{move} was not drawn to the end");
        AssertNoAttackClipOutsideAttacks();
    }

    /// <summary>The frames of a move, split where he started it again.</summary>
    private static List<List<AttackClipWatcher.Shown>> EachTime(List<AttackClipWatcher.Shown> shown)
    {
        var times = new List<List<AttackClipWatcher.Shown>>();
        int lastFrame = int.MaxValue, lastFight = int.MinValue;
        foreach (AttackClipWatcher.Shown s in shown)
        {
            if (s.animationFrames < lastFrame || s.fightFrame > lastFight + 1) times.Add(new List<AttackClipWatcher.Shown>());
            times[times.Count - 1].Add(s);
            lastFrame = s.animationFrames;
            lastFight = s.fightFrame;
        }
        return times;
    }

    /// <summary>The move's own clip all along, its frames only going forward (each time it starts again from the start).</summary>
    private static void AssertForward(List<AttackClipWatcher.Shown> shown, string move)
    {
        Assert.IsNotEmpty(shown, $"{move} was never drawn");
        foreach (List<AttackClipWatcher.Shown> once in EachTime(shown))
        {
            int last = -1;
            foreach (AttackClipWatcher.Shown s in once)
            {
                Assert.AreEqual(move, s.clip, $"In {move} ({s.state}, its frame {s.animationFrames})");
                Assert.GreaterOrEqual(s.frame, last, $"{move} went back from frame {last} to {s.frame}");
                last = s.frame;
            }
        }
    }

    /// <summary>An attack's clip only while he is in that attack: nothing gets stuck on screen after it.</summary>
    private void AssertNoAttackClipOutsideAttacks()
    {
        foreach (AttackClipWatcher.Shown s in _watch.Seen)
        {
            bool attackClip = System.Array.IndexOf(Moves, s.clip) >= 0 && System.Array.IndexOf(WithoutHitbox, s.clip) < 0;
            if (attackClip)
                Assert.IsTrue(s.state is "Attack" or "Grab" && s.animation == s.clip, $"{s.clip} on screen in {s.state} ({s.animation})");
        }
    }
}

/// <summary>What one fighter's drawing showed every drawn frame (one fight frame while the tests run).</summary>
[DefaultExecutionOrder(1000)] // after FighterAnimation and FighterPose
public class AttackClipWatcher : MonoBehaviour
{
    public struct Shown
    {
        public int fightFrame, animationFrames, frame, frames, hitFrame, cel;
        public string state, animation, clip;
        /// <summary>His move can hit now (its cel has a hitbox) / will again later.</summary>
        public bool canHit, hitsLater;
    }

    public readonly List<Shown> Seen = new List<Shown>();
    private FighterAnimation _drawing;
    private PlayerNetwork _fighter;

    public void Follow(FighterAnimation drawing, PlayerNetwork fighter)
    {
        _drawing = drawing;
        _fighter = fighter;
    }

    private void LateUpdate()
    {
        if (_drawing == null || _fighter == null || _drawing.ShownClip == null) return;
        Shown s = new Shown
        {
            fightFrame = DemonicsWorld.Frame,
            state = _fighter.state,
            animation = _fighter.animation,
            animationFrames = _fighter.animationFrames,
            clip = _drawing.ClipName,
            frame = _drawing.FrameIndex,
            frames = _drawing.ShownClip.frames.Length,
            hitFrame = _drawing.ShownClip.hitFrame,
        };
        Cels(_fighter, out s.cel, out s.canHit, out s.hitsLater);
        Seen.Add(s);
    }

    /// <summary>The cel of his animation he is in, as Darklings finds it for his hitbox.</summary>
    private static void Cels(PlayerNetwork fighter, out int cel, out bool canHit, out bool hitsLater)
    {
        cel = 0;
        canHit = hitsLater = false;
        AnimationSO moveset = fighter.playerStats._animation;
        int group = moveset.GetGroupId(fighter.animation);
        if (moveset.GetGroup(group).celName != fighter.animation) return;
        List<AnimationCel> cels = moveset.GetGroup(group).animationCel;
        int frame = fighter.animationFrames;
        cel = cels.Count - 1;
        for (int i = 0; i < cels.Count; i++)
        {
            if (frame < cels[i].frames)
            {
                cel = i;
                break;
            }
            frame -= cels[i].frames;
        }
        canHit = cels[cel].hitboxes != null && cels[cel].hitboxes.Count > 0;
        for (int i = cel + 1; i < cels.Count; i++)
            hitsLater |= cels[i].hitboxes != null && cels[i].hitboxes.Count > 0;
    }
}
