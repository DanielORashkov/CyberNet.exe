using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>The score at the top of the screen: the rounds both have won, from the moment one is decided.</summary>
public class ScoreTests : FightTestBase
{
    private static string Score => GameplayManager.Instance.WinsText.text;

    [UnityTest, Timeout(300000)]
    public IEnumerator EveryRound_CountsForWhoeverWonIt([Values(true, false)] bool iWinTheFirst)
    {
        Assert.AreEqual("0 - 0", Score, "The fight begins");
        yield return KnockOut(iWinTheFirst ? _foe : _me);
        string first = iWinTheFirst ? "1 - 0" : "0 - 1";
        Assert.AreEqual(first, Score, "The first knockout");
        int shot = 0;
        yield return Frames(20);
        Shot(iWinTheFirst ? "score_1_0" : "score_0_1", ref shot);
        yield return Until(() => GameSimulation.Run && GameplayManager.Instance.HasGameStarted && _me.state == "Idle" && _foe.state == "Idle", "The next round", 1600);
        Assert.AreEqual(first, Score, "It stays for the next round");
        yield return KnockOut(iWinTheFirst ? _me : _foe);
        Assert.AreEqual("1 - 1", Score, "Now the other one has won a round");
    }

    [UnityTest]
    public IEnumerator WhenTheTimeIsUp_TheOneWithMoreHealthGetsTheRound()
    {
        yield return Ready(FarAway);
        _me.health = _me.healthRecoverable = 3000;
        GameSimulation.Timer = 1;
        yield return Until(() => !GameSimulation.Run, "The time is up", 70);
        Assert.AreEqual("0 - 1", Score);
    }

    private IEnumerator KnockOut(PlayerNetwork who)
    {
        yield return Ready(FarAway);
        string before = Score;
        who.health = who.healthRecoverable = 1;
        ExternalHits.Queue(who, SuperFireball.HitFor(who.otherPlayer.playerStats, AttackButton.Medium), who.position);
        yield return Until(() => who.health <= 0, "Knocked out", 12);
        Assert.AreEqual(before, Score, "Not before he is down");
        yield return Until(() => who.state == "Death", "Down", 400);
        yield return null;
    }
}
