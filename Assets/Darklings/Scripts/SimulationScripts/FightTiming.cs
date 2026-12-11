/// <summary>
/// CyberNet: every number that decides how responsive and how smooth the fight feels, in one place.
/// All times are fight frames: 60 a second, however fast the game is drawn.
/// </summary>
public static class FightTiming
{
    // ---------------------------------------------------------------- Speed of the fight

    /// <summary>Fight frames per second. The frame data of every move is made for 60.</summary>
    public const int FramesPerSecond = 60;
    /// <summary>After a hitch the fight catches up by at most this many frames at once and drops the rest, so it never races.</summary>
    public const int MaxCatchUp = 5;

    // ---------------------------------------------------------------- Buttons (the player; the CPU gets no help from them)

    /// <summary>An attack, throw, dash or burst pressed at most this long before the fighter is free still comes out. 0 = only on the exact frame.</summary>
    public const int EarlyPress = 10;
    /// <summary>The same for the powers (fireball and uppercut with their motions).</summary>
    public const int EarlyPower = 10;
    /// <summary>The same for a jump that was tapped and let go again. Holding up always jumps.</summary>
    public const int EarlyJump = 8;
    /// <summary>How long a button pressed during an attack can still chain from it once it hits (also for the CPU).</summary>
    public const int ChainPress = 25;

    // ---------------------------------------------------------------- Drawing (looks only, never where or when something hits)

    /// <summary>How long the drawing takes from one pose to the next: standing, walking, crouching, jumping, landing.</summary>
    public const float PoseBlend = 6f;
    /// <summary>The same into an attack. Keep it shorter than the fastest wind-up (6).</summary>
    public const float AttackBlend = 3f;
    /// <summary>The same into being hit or blocking: short, so that the hit looks hard.</summary>
    public const float HurtBlend = 2f;
    /// <summary>The further he has to turn for the next pose, the longer it takes: this many degrees a frame. (Hit in the middle of a somersault, for example.)</summary>
    public const float PoseTurn = 20f;
    /// <summary>How long turning around takes when the fighters change sides.</summary>
    public const float TurnAround = 5f;
    /// <summary>When the fighters are pushed apart, this share of the gap between drawing and fighter is left after each frame.</summary>
    public const float PushGlide = 0.65f;
    /// <summary>How long the camera takes to catch up with the fighters. Close to 0 it copies every hit, dash and landing at once, and the whole picture jerks.</summary>
    public const float CameraGlide = 6f;
}
