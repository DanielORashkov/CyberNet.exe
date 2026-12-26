using UnityEngine;

/// <summary>
/// What the CPU does about a fireball flying at it (BotAbilities asks it before every fight frame). Once for each fireball it
/// decides whether to do anything at all (Chance), and it needs a moment to see it (Reaction): one thrown from close up can
/// still hit it. Then it either jumps over it, towards the player if there is room, or it holds back and blocks just before
/// the fireball arrives. A jump that would not clear the fireball is never tried: it blocks instead.
/// </summary>
public class FireballDefense
{
    /// <summary>Share of the player's fireballs it blocks or jumps over. 0 = none on purpose.</summary>
    public float Chance { get; set; }
    /// <summary>Share of those it would rather jump over than block.</summary>
    public float JumpShare { get; set; }
    /// <summary>Fight frames it takes to see a fireball (at random from x to y).</summary>
    public Vector2Int Reaction { get; set; } = new Vector2Int(10, 20);

    /// <summary>It holds back from this many fight frames before the fireball arrives: not earlier, or it would walk away backwards.</summary>
    private const int GuardFrames = 10;
    /// <summary>Fight frames from the press of a jump until the CPU's feet leave the ground.</summary>
    private const int TakeOffFrames = 7;
    /// <summary>JumpForwardState's speed, battle units per fight frame.</summary>
    private const float JumpForwardSpeed = 1.6f;
    /// <summary>Battle units between the fighters: closer than this it jumps straight up, or it would land on the player.</summary>
    private const float RoomToJumpForward = 75f;
    /// <summary>It answers a fireball that would end this little short of it too: it may walk into it.</summary>
    private const float ShortBy = 10f;

    private enum Doing { Nothing, Guarding, Jumping }

    private Doing _doing;
    /// <summary>The fireball it has made up its mind about, and the fight frames until it answers it; -1 = it does not.</summary>
    private Fireball _ball;
    private int _answerIn = -1;
    private bool _wantsJump;
    /// <summary>Fight frames since it pressed the jump.</summary>
    private int _jumpFrames;

    /// <summary>One fight frame, before it runs. True = it is busy with a fireball, so it neither walks nor attacks.</summary>
    public bool Think(PlayerNetwork me)
    {
        bool one = me.player.IsPlayerOne;
        if (Chance <= 0f)
        {
            Stop(one);
            return false;
        }
        Fireball ball = Fireball.NextAt(me);
        if (_doing == Doing.Jumping)
        {
            if (StillJumping(me, ball)) return true;
            Stop(one);
        }

        bool guard = me.state is "Block" or "BlockLow";
        if (ball != null && ball != _ball)
        {
            _ball = ball;
            // While it blocks it just goes on blocking.
            _answerIn = guard || _doing == Doing.Guarding ? 0
                : Chance >= 1f || Random.value < Chance ? Random.Range(Reaction.x, Reaction.y + 1) : -1;
            _wantsJump = !guard && (JumpShare >= 1f || Random.value < JumpShare);
        }
        else if (_answerIn > 0) _answerIn--;

        bool free = me.state is "Idle" or "Walk" or "Crouch";
        bool coming = ball != null && _answerIn == 0 && ball.GapTo(me) <= ball.Range - ball.Travelled + ShortBy;
        if (coming && free && _wantsJump && _doing == Doing.Nothing)
        {
            bool room = Mathf.Abs((float)(me.otherPlayer.position.x - me.position.x)) >= RoomToJumpForward;
            if (Clears(me, ball, room ? JumpForwardSpeed : 0f))
            {
                _doing = Doing.Jumping;
                _jumpFrames = 0;
                Press(one, new Vector2Int(room ? me.flip : 0, 1));
                return true;
            }
        }

        bool arrives = coming && ball.GapTo(me) <= GuardFrames * PerFrame(ball);
        // The fireball is gone one frame before its hit counts, and then it is held in its block for a while.
        bool finishing = _doing == Doing.Guarding && (guard || ExternalHits.HasPending(me));
        if ((free || guard) && (arrives || finishing))
        {
            PlayerNetwork foe = me.otherPlayer;
            bool low = foe.state == "Attack" && foe.attackNetwork.attackType == AttackTypeEnum.Low; // he follows his fireball in
            Vector2Int back = new Vector2Int(-me.flip, low ? -1 : 0);
            if (_doing == Doing.Guarding) NetworkInput.HoldDirection(one, back);
            else Press(one, back);
            _doing = Doing.Guarding;
            return true;
        }
        Stop(one);
        return false;
    }

    /// <summary>Lets go of the direction it holds, if any.</summary>
    public void Stop(bool playerOne)
    {
        if (_doing != Doing.Nothing) NetworkInput.HoldDirection(playerOne, Vector2Int.zero);
        _doing = Doing.Nothing;
    }

    /// <summary>It holds the jump until it takes off, and does nothing else until the fireball is behind it.</summary>
    private bool StillJumping(PlayerNetwork me, Fireball ball)
    {
        _jumpFrames++;
        if (me.state is "Idle" or "Walk" or "Crouch") return _jumpFrames < TakeOffFrames && ball == _ball;
        if (me.state is not ("PreJump" or "Jump" or "JumpForward" or "Fall")) return false; // hit after all
        NetworkInput.HoldDirection(me.player.IsPlayerOne, Vector2Int.zero); // holding on would only jump again
        return ball != null && ball == _ball;
    }

    /// <summary>A direction counts for the CPU only as a new press.</summary>
    public static void Press(bool playerOne, Vector2Int direction)
    {
        NetworkInput.HoldDirection(playerOne, Vector2Int.zero);
        NetworkInput.HoldDirection(playerOne, direction);
    }

    /// <summary>Battle units it flies in one fight frame.</summary>
    private static float PerFrame(Fireball ball) => ball.Speed / FightTiming.FramesPerSecond;

    /// <summary>
    /// Would a jump pressed now, with this speed towards the fireball, take it over the fireball? The jump is worked out frame
    /// by frame. In the somersault its box is up to twice as wide as standing, so it counts as that wide all the way.
    /// </summary>
    private static bool Clears(PlayerNetwork me, Fireball ball, float forward)
    {
        ColliderNetwork box = ball.Hitbox;
        float width = (float)me.hurtbox.size.x, touch = width + ball.Radius;
        float ahead = ball.GapTo(me) + ball.Radius + width / 2f; // from centre to centre
        float top = (float)(box.position.y + box.size.y / 2) - (float)DemonicsPhysics.GROUND_POINT;
        float height = 0f, up = (float)me.playerStats.JumpForce;
        for (int frame = 1; ahead > -touch; frame++)
        {
            if (frame > TakeOffFrames)
            {
                height += up;
                up -= (float)DemonicsPhysics.GRAVITY;
                ahead -= forward;
                if (height <= 0f) return false; // landed in front of it, or on it
            }
            ahead -= PerFrame(ball);
            if (ahead < touch && ahead > -touch && height <= top) return false;
        }
        return true;
    }
}
