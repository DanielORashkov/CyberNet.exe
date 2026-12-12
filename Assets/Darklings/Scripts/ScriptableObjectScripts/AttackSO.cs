using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
[CreateAssetMenu(fileName = "Attack", menuName = "Scriptable Objects/Attack", order = 2)]
public class AttackSO : ScriptableObject
{
    [Header("Main")]
    public int damage;
    public AttackTypeEnum attackTypeEnum;
    public int hitStun;
    public int blockStun;
    public Vector2 travelDistance;
    public Vector2 knockbackForce;
    public int knockbackDuration;
    public int knockbackArc;

    [Header("Properties")]
    public int superArmor;
    public bool isAirAttack;
    public bool isProjectile;
    public bool isArcana;
    public bool jumpCancelable;
    public bool causesKnockdown;
    public bool causesSoftKnockdown;
    [Tooltip("CyberNet special moves: on hit or block it can't be cancelled into a normal attack, so its recovery always plays out.")]
    public bool noCancel;
    [Tooltip("Does its damage only once, even if the opponent bounces off the wall (the wall bounce normally deals it again).")]
    public bool singleHit;
    [Tooltip("CyberNet: fight frames from the start of the attack during which nothing can hit him: strikes, throws and fireballs go straight through (a reversal, like the boosted uppercut). 0 = none.")]
    [Min(0)] public int invulnerableFrames;
    [Header("Short knockdown (with Causes Knockdown)")]
    [Tooltip("0 = the normal knockdown (floor bounce, 60 frames down, bounces off walls). More = a short one: the opponent drops straight onto their back and lies there this many frames, with no floor or wall bounce. Knockback Arc, Force and Duration are then how high, how far and how long the pop is.")]
    [Min(0)] public int knockdownFrames;
    [Tooltip("Short knockdown only: frames to get up again. 0 = as long as the fighter's WakeUp animation.")]
    [Min(0)] public int getUpFrames;
    [Tooltip("Short knockdown only: the spectacular version. Knockback Arc is then the height above the floor, also for an opponent who is hit in the air, so the launch always ends at the same place on the screen. He tumbles and lands harder, and the camera keeps both fighters in the picture.")]
    public bool bigLaunch;
    [Header("Leap")]
    [Tooltip("The attacker jumps this high with the punch, in battle units (a fighter is 28 tall). 0 = stays on the ground. He takes off with the first frame that has a hitbox.")]
    [Min(0)] public int leapHeight;
    [Tooltip("Frames from taking off to landing. Keep it shorter than what is left of the animation.")]
    [Min(0)] public int leapFrames;
    [Header("Sounds")]
    public string attackSound;
    public string impactSound;
    [Header("Visuals")]
    [Range(0, 150)]
    public int hitstop;
    public GameObject hitEffect;
    public Vector2 hitEffectPosition;
    public float hitEffectRotation;
    public string hurtEffect;
    public string moveMaterial;

    [HideInInspector] public Vector2 hurtEffectPosition;
    public float hurtEffectRotation;
    public CameraShakerSO cameraShaker;
    [Header("Information")]
    public string moveName;
    [TextArea(5, 7)]
    public string moveDescription;
    public VideoClip moveVideo;

    public void Serialize(BinaryWriter bw)
    {
        bw.Write(travelDistance.x);
        bw.Write(travelDistance.y);
        bw.Write(damage);
    }

    public void Deserialize(BinaryReader br)
    {
        travelDistance.x = br.ReadSingle();
        travelDistance.y = br.ReadSingle();
        damage = br.ReadInt32();
    }
}

public class ResultAttack
{
    public int startUpFrames;
    public int activeFrames;
    public int recoveryFrames;
    public AttackTypeEnum attackTypeEnum;
    public int damage;
    public int comboDamage;
}