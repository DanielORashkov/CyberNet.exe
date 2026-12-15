using System;
using UnityEngine;

/// <summary>
/// One CyberNet character's frames, sliced from his sprite strips, grouped into the moves the fight shows
/// (FighterAnimation picks the frame). All frames share one pivot, between his feet, so he stays in place from one
/// frame to the next; the first idle frame is how big he is (his standing hurtbox is fitted to it).
/// </summary>
[CreateAssetMenu(fileName = "FighterSheet", menuName = "CyberNet/Fighter Sheet")]
public class FighterSheet : ScriptableObject
{
    [Serializable]
    public class Clip
    {
        public Sprite[] frames = Array.Empty<Sprite>();
        [Tooltip("Attacks: the frame that shows the strike. It is on screen while the attack's hitbox is out; the frames before it " +
                 "share the startup, the ones after it the recovery. -1 = not an attack: played at Frames Per Second.")]
        public int hitFrame = -1;
        [Min(0.1f)] public float framesPerSecond = 10f;
        [Tooltip("Starts again after the last frame; otherwise the last frame stays.")]
        public bool loop = true;

        public bool IsEmpty => frames == null || frames.Length == 0;
    }

    [Tooltip("The frames are drawn looking right.")]
    public bool facesRight = true;

    [Header("Moving")]
    public Clip idle = new Clip();
    [Tooltip("Walking. Backwards it plays in reverse.")]
    public Clip walk = new Clip();
    public Clip run = new Clip();
    [Tooltip("In the air: the first half going up, the second half coming down.")]
    public Clip jump = new Clip();

    [Header("Attacks")]
    [Tooltip("J")]
    public Clip light = new Clip();
    [Tooltip("K")]
    public Clip medium = new Clip();
    [Tooltip("L, and the uppercuts.")]
    public Clip heavy = new Clip();
    [Tooltip("Forward + K.")]
    public Clip overhead = new Clip();
    [Tooltip("Any attack in the air.")]
    public Clip air = new Clip();
    [Tooltip("Grab and throw.")]
    public Clip grab = new Clip();
    [Tooltip("Shooting a fireball.")]
    public Clip cast = new Clip();
    [Tooltip("The Psychic Burst.")]
    public Clip burst = new Clip();

    [Header("Getting hit")]
    [Tooltip("Hit or blocking. Not looped: the first frame can be a flash.")]
    public Clip hurt = new Clip();
    [Tooltip("Knocked down, thrown, lying on the floor, getting up, KO. FighterPose turns this drawing over.")]
    public Clip down = new Clip();

    /// <summary>The drawing he is measured by.</summary>
    public Sprite Standing => idle.IsEmpty ? null : idle.frames[0];
}
