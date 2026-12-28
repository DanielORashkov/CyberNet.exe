using UnityEngine;

/// <summary>
/// What the CPU does about the player's vines and trucks (BotAbilities asks it before every fight frame). Once for each of them
/// it decides whether to do anything, and it needs a moment to see it coming. The vines it blocks: it holds back until they are
/// out. Out from under the truck it dashes, once it falls and no longer follows it, to the nearer side, unless a wall is there.
/// </summary>
public class CastDefense
{
    /// <summary>Share of the player's vines it tries to block, and of his trucks it tries to dash away from. 0 = none on purpose.</summary>
    public float BlockVines { get; set; }
    public float DodgeTruck { get; set; }
    /// <summary>Added to both, because the player has used the attacks on M a lot just now (BotAbilities.Expects).</summary>
    public float Expects { get; set; }
    /// <summary>Fight frames it takes to see his cast, and to see that the truck falls (at random from x to y).</summary>
    public Vector2Int VineReaction { get; set; } = new Vector2Int(2, 5);
    public Vector2Int TruckReaction { get; set; } = new Vector2Int(6, 12);

    /// <summary>How far one dash takes it.</summary>
    private const float DashWay = 48f;

    private VineTrap _vines;
    private TruckDrop _truck;
    private int _blockIn = -1, _dashIn = -1;
    private bool _guarding;

    /// <summary>One fight frame, before it runs. True = it is busy with one of them, so it neither walks nor attacks.</summary>
    public bool Think(PlayerNetwork me)
    {
        PlayerNetwork foe = me.otherPlayer;
        bool one = me.player.IsPlayerOne, free = me.state is "Idle" or "Walk" or "Crouch";
        bool casts = foe.state == VinesState.Name && foe.cast != null && !foe.cast.released;
        if (_guarding)
        {
            if (casts && free || me.state is "Block" or "BlockLow")
            {
                NetworkInput.HoldDirection(one, new Vector2Int(-me.flip, 0));
                return true;
            }
            Stop(one);
        }
        if (casts && BlockVines + Expects > 0f && Seen(ref _vines, foe.vines, ref _blockIn, BlockVines + Expects, VineReaction) && free)
        {
            _guarding = true;
            FireballDefense.Press(one, new Vector2Int(-me.flip, 0));
            return true;
        }

        TruckDrop truck = foe.truck;
        if (truck == null || truck.phase != TruckPhase.Falling || DodgeTruck + Expects <= 0f) return false;
        if (!Seen(ref _truck, truck, ref _dashIn, DodgeTruck + Expects, TruckReaction) || !free) return false;
        float off = (float)(me.position.x - truck.x), wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH - 2f;
        if (Mathf.Abs(off) > truck.move.width / 2f + 11f) return false; // it won't hit here
        if (me.state == "Crouch")
        {
            NetworkInput.HoldDirection(one, Vector2Int.zero); // nobody dashes out of a crouch
            return true;
        }
        bool right = off >= 0f;
        if (Mathf.Abs((float)me.position.x + (right ? DashWay : -DashWay)) > wall) right = !right;
        NetworkInput.Press(one, right ? NetworkInput.DASH_FORWARD_BYTE : NetworkInput.DASH_BACKWARD_BYTE);
        _dashIn = -1;
        return true;
    }

    /// <summary>Decides once for each of them; from then on it counts down. True = now.</summary>
    private static bool Seen<T>(ref T seen, T now, ref int wait, float chance, Vector2Int reaction) where T : class
    {
        if (now != seen)
        {
            seen = now;
            wait = chance >= 1f || Random.value < chance ? Random.Range(reaction.x, reaction.y + 1) : -1;
        }
        else if (wait > 0) wait--;
        return wait == 0;
    }

    /// <summary>Lets go of the direction it holds, if any.</summary>
    public void Stop(bool playerOne)
    {
        if (_guarding) NetworkInput.HoldDirection(playerOne, Vector2Int.zero);
        _guarding = false;
    }
}
