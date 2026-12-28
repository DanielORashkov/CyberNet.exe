using System;
using UnityEngine;

/// <summary>
/// How good the CPU opponent of one fight is. CyberNetBattleLoader has one for every fight of the level, in the order they
/// are played (PlatformerLevel.FightNumber). Only how it plays changes: its health, its damage and the rules for its powers
/// stay the same as the player's.
/// </summary>
[Serializable]
public class BotLevel
{
    [Tooltip("Seconds between two of its normal attacks (at random from x to y). Longer = easier.")]
    public Vector2 attackEvery = new Vector2(0.15f, 0.3f);
    [Tooltip("Battle units between the fighters: it tries its normal attacks only this close. They reach less than 60, so with more it often hits the air.")]
    [Min(0f)] public float attackDistance = 80f;
    [Tooltip("Share of the player's attacks it blocks. 0 = it never blocks on purpose.")]
    [Range(0f, 1f)] public float blockChance = 0f;
    [Tooltip("Fight frames (60 a second) it takes to see an attack coming (at random from x to y). Longer = quick attacks get through more often.")]
    public Vector2Int blockReaction = new Vector2Int(3, 8);
    [Tooltip("Chance that it guards first when it can act again after a hit, instead of hitting back at once. 0 = never.")]
    [Range(0f, 1f)] public float guardAfterHit = 0f;
    [Tooltip("It learns: this much is added to that chance, and to the chance to block, for every time in a row it has seen the same attack. 0 = it never learns.")]
    [Range(0f, 1f)] public float guardPerRepeat = 0f;
    [Tooltip("Share of the player's fireballs it blocks or jumps over. 0 = none on purpose.")]
    [Range(0f, 1f)] public float fireballChance = 0f;
    [Tooltip("Share of those it would rather jump over than block. It only jumps when the jump clears the fireball.")]
    [Range(0f, 1f)] public float fireballJumpShare = 0.4f;
    [Tooltip("Fight frames (60 a second) it takes to see a fireball (at random from x to y). Longer = fireballs from close up get through more often.")]
    public Vector2Int fireballReaction = new Vector2Int(10, 20);
    [Tooltip("Share of the player's harpoons it tries to jump over. It can't block them. 0 = none on purpose.")]
    [Range(0f, 1f)] public float harpoonJumpChance = 0f;
    [Tooltip("Fight frames (60 a second) it takes to see him wind up for the harpoon (at random from x to y). From close up it is then often too late.")]
    public Vector2Int harpoonReaction = new Vector2Int(8, 14);
    [Tooltip("Share of the player's vines it tries to block. 0 = none on purpose.")]
    [Range(0f, 1f)] public float vineBlockChance = 0f;
    [Tooltip("Share of the player's trucks it tries to dash away from. 0 = none on purpose.")]
    [Range(0f, 1f)] public float truckDodgeChance = 0f;
    [Tooltip("Added to those three for every other attack on M the player has used in the last seconds: one at the right moment lands, one after the other is seen coming.")]
    [Range(0f, 1f)] public float expectPerUse = 0f;
    [Tooltip("Chance to burst out of a combo when the burst gauge is full.")]
    [Range(0f, 1f)] public float burstChance = 0.5f;
    [Tooltip("Share of the player's throws it breaks.")]
    [Range(0f, 1f)] public float throwBreakChance = 1f / 3f;
    [Tooltip("Seconds between two looks at its powers, fireball and uppercut (at random from x to y).")]
    public Vector2 thinkEvery = new Vector2(0.3f, 0.6f);
    [Tooltip("Chance that a look ends in a power when one fits.")]
    [Range(0f, 1f)] public float powerChance = 0.6f;

    // The values of both were tuned with whole simulated fights (Obsidian/Tools/Balance): without the attacks on M the first one
    // can be beaten, the second one hardly; with them at the right moment both can; with M again and again neither.

    /// <summary>
    /// The first fight: slower attacks, fewer powers, and it gets out of combos and throws less often. It doesn't block on purpose,
    /// unless the same normal attack comes again and again.
    /// </summary>
    public static BotLevel First => new BotLevel
    {
        attackEvery = new Vector2(0.27f, 0.48f), burstChance = 0.3f, throwBreakChance = 0.2f, thinkEvery = new Vector2(0.45f, 0.8f), powerChance = 0.45f,
        guardAfterHit = 0.15f, guardPerRepeat = 0.3f, truckDodgeChance = 0.45f, expectPerUse = 0.5f,
    };

    /// <summary>
    /// The second fight: it guards well, so normal attacks alone get him only so far, and it needs the harpoon, a throw or the vines
    /// to open it. It blocks fireballs or jumps over them, gets away from some of the attacks on M and from most when they come one
    /// after the other, attacks only when it can reach, and uses its powers when they fit.
    /// </summary>
    public static BotLevel Second => new BotLevel
    {
        attackEvery = new Vector2(0.14f, 0.31f), attackDistance = 46f, blockChance = 0.88f, burstChance = 0.8f, throwBreakChance = 0.5f,
        thinkEvery = new Vector2(0.16f, 0.36f), powerChance = 0.85f, fireballChance = 0.8f, harpoonJumpChance = 0.05f,
        vineBlockChance = 0.05f, truckDodgeChance = 0.6f, guardAfterHit = 0.7f, guardPerRepeat = 0.35f, expectPerUse = 0.4f,
    };

    /// <param name="abilities">Its powers; null if it has none.</param>
    public void Apply(CpuController cpu, BotAbilities abilities)
    {
        cpu.AttackEvery = attackEvery;
        cpu.AttackDistance = attackDistance;
        cpu.BlockChance = blockChance;
        cpu.BlockReaction = blockReaction;
        cpu.GuardAfterHit = guardAfterHit;
        cpu.GuardPerRepeat = guardPerRepeat;
        cpu.BurstChance = burstChance;
        if (abilities == null) return;
        abilities.ThrowBreakChance = throwBreakChance;
        abilities.ThinkEvery = thinkEvery;
        abilities.UseChance = powerChance;
        abilities.Fireballs.Chance = fireballChance;
        abilities.Fireballs.JumpShare = fireballJumpShare;
        abilities.Fireballs.Reaction = fireballReaction;
        abilities.Harpoons.Chance = harpoonJumpChance;
        abilities.Harpoons.Reaction = harpoonReaction;
        abilities.Casts.BlockVines = vineBlockChance;
        abilities.Casts.DodgeTruck = truckDodgeChance;
        abilities.ExpectPerUse = expectPerUse;
    }
}
