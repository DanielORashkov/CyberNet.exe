using UnityEngine;

/// <summary>
/// Attack buttons a power can be triggered with (keyboard: J / K / L).
/// MediumHeavy = medium and heavy pressed together (the O key is a macro for it): the super version of a power.
/// LightMedium = the boosted version of a special. Only the CPU uses it: no key, button or combination of them gives it.
/// Harpoon = the button for the attacks that cost health (M, HealthPower). It is no attack button: no normal attack and no other power uses it.
/// </summary>
public enum AttackButton { Light = 0, Medium = 1, Heavy = 2, MediumHeavy = 3, LightMedium = 4, Harpoon = 5 }

/// <summary>Stick motions a power can need before the button (numpad notation, relative to facing).</summary>
public enum MotionInput
{
    /// <summary>Quarter circle back: down, down-back, back (2-1-4) + button.</summary>
    QuarterCircleBack,
    /// <summary>Down, forward - towards the opponent (2-6, or 2-3 with down still held) + button.</summary>
    DownForward,
    /// <summary>No motion: forward - towards the opponent - is held (6) while the button is pressed. Not down or up as well.</summary>
    HoldForward,
    /// <summary>The same with back: away from the opponent (4).</summary>
    HoldBack,
    /// <summary>No motion and no direction either (5).</summary>
    NoDirection,
}

/// <summary>
/// An item / augment in the villain's inventory. Each item is one power: it says which motion triggers it
/// and what happens when it is used. New powers are new subclasses (and .asset files) of this.
/// </summary>
public abstract class PowerItem : ScriptableObject
{
    [SerializeField] private string _displayName = "Power";
    [TextArea][SerializeField] private string _description = "";
    [SerializeField] private Sprite _icon = default;
    [SerializeField] private MotionInput _motion = MotionInput.QuarterCircleBack;
    [Tooltip("Anti-spam: seconds after using this power before it can be used again (like a special move's recovery).")]
    [Min(0f)][SerializeField] private float _cooldown = 0.75f;

    public string DisplayName => _displayName;
    public string Description => _description;
    public Sprite Icon => _icon;
    public MotionInput Motion => _motion;
    public float Cooldown => _cooldown;

    /// <summary>The Darklings button behind an attack button. Two together count as the stronger one: O as heavy, the boosted one as medium.</summary>
    public static InputEnum InputOf(AttackButton button) =>
        button == AttackButton.Light ? InputEnum.Light : button == AttackButton.Medium || button == AttackButton.LightMedium ? InputEnum.Medium : InputEnum.Heavy;

    /// <summary>Medium + Heavy (O): the super version.</summary>
    public static bool IsSuperButton(AttackButton button) => button == AttackButton.MediumHeavy;
    /// <summary>The boosted version (CPU only), for a little super meter.</summary>
    public static bool IsBoostButton(AttackButton button) => button == AttackButton.LightMedium;

    /// <summary>Does this power listen to this button at all?</summary>
    public virtual bool Uses(AttackButton button) => button != AttackButton.Harpoon;

    /// <summary>May he start it out of what he is doing now?</summary>
    public virtual bool CanStart(PowerUser user) => user.CanAct();

    /// <summary>If this button can't use the power now, what to tell the player about it. Null: nothing.</summary>
    public virtual string WhyNot(PowerUser user, AttackButton button) => null;

    /// <summary>The super meter it costs with this button.</summary>
    public virtual int MeterCostFor(AttackButton button) => 0;

    /// <summary>
    /// Is everything but the moment right for this button: enough meter, not too many on screen? Then a press that comes
    /// a moment too early, while he is still busy, is kept for when he is free (PowerUser).
    /// </summary>
    public virtual bool IsReady(PowerUser user, AttackButton button) => true;

    /// <summary>Use the power. Return false if it can't be used right now (nothing happens then).</summary>
    public abstract bool TryActivate(PowerUser user, AttackButton button);

    /// <summary>
    /// Super cancel: may a super (O) still cut this special short? frames = fight frames since it was used, inIt = he is
    /// still in the move it started, connected = that move has touched the opponent (hit or block). Supers are never
    /// asked: they can't be cancelled.
    /// </summary>
    public virtual bool CanSuperCancel(int frames, bool inIt, bool connected) => false;
}
