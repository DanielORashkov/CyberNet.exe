using UnityEngine;

/// <summary>
/// What the CPU does about the player's harpoon (BotAbilities asks it before every fight frame). Blocking is no use against
/// it, so it jumps. Once for each harpoon it decides whether to (Chance), it needs a moment to see the wind-up (Reaction),
/// and it only jumps when that takes it over the harpoon. Thrown from close up there is often no time for that.
/// </summary>
public class HarpoonDodge
{
    /// <summary>Share of the player's harpoons it tries to jump over. 0 = none on purpose.</summary>
    public float Chance { get; set; }
    /// <summary>Added to that, because the player has used the attacks on M a lot just now (BotAbilities.Expects).</summary>
    public float Expects { get; set; }
    /// <summary>Fight frames it takes to see that he winds up (at random from x to y).</summary>
    public Vector2Int Reaction { get; set; } = new Vector2Int(8, 14);

    /// <summary>A jump pressed now is high enough for a harpoon that arrives in this many fight frames.</summary>
    private const int Soonest = 15, Latest = 32;
    /// <summary>Fight frames from the press of a jump until its feet leave the ground, at most.</summary>
    private const int TakeOffFrames = 7;

    private HarpoonThrow _seen;
    private int _answerIn = -1, _jumpFrames;
    private bool _jumping;

    /// <summary>One fight frame, before it runs. True = it is jumping over a harpoon, so it neither walks nor attacks.</summary>
    public bool Think(PlayerNetwork me)
    {
        PlayerNetwork foe = me.otherPlayer;
        HarpoonThrow harpoon = foe.harpoon;
        bool coming = foe.state == HarpoonState.Name && harpoon != null && harpoon.phase is HarpoonPhase.WindUp or HarpoonPhase.Flying;
        bool one = me.player.IsPlayerOne, free = me.state is "Idle" or "Walk" or "Crouch";
        if (_jumping)
        {
            _jumpFrames++;
            bool takingOff = free && _jumpFrames < TakeOffFrames, inTheAir = me.state is "PreJump" or "Jump" or "JumpForward" or "Fall";
            if (coming && inTheAir) NetworkInput.HoldDirection(one, Vector2Int.zero); // holding on would only jump again
            if (coming && (takingOff || inTheAir)) return true;
            Stop(one);
        }
        float chance = Chance + Expects;
        if (!coming || chance <= 0f) return false;
        if (harpoon != _seen)
        {
            _seen = harpoon;
            _answerIn = chance >= 1f || Random.value < chance ? Random.Range(Reaction.x, Reaction.y + 1) : -1;
        }
        else if (_answerIn > 0) _answerIn--;
        if (_answerIn != 0 || !free) return false;
        float arrives = FramesUntil(me, foe, harpoon);
        if (arrives < Soonest || arrives > Latest) return false;
        _jumping = true;
        _jumpFrames = 0;
        FireballDefense.Press(one, Vector2Int.up);
        return true;
    }

    /// <summary>Lets go of the jump, if it holds one.</summary>
    public void Stop(bool playerOne)
    {
        if (_jumping) NetworkInput.HoldDirection(playerOne, Vector2Int.zero);
        _jumping = false;
    }

    private static float FramesUntil(PlayerNetwork me, PlayerNetwork foe, HarpoonThrow harpoon)
    {
        HarpoonMove move = harpoon.move;
        bool windUp = harpoon.phase == HarpoonPhase.WindUp;
        float gap = Mathf.Abs((float)(me.position.x - foe.position.x)) - (float)me.hurtbox.size.x / 2f - (windUp ? move.hand.x : (float)harpoon.reach);
        return Mathf.Max(0f, gap) / (move.speed / FightTiming.FramesPerSecond) + (windUp ? move.windUp - harpoon.frame : 0);
    }
}
