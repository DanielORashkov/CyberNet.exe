using UnityEngine;

/// <summary>
/// Attack buttons a power can be triggered with (keyboard: J / K / L).
/// MediumHeavy = medium and heavy pressed together (the O key is a macro for it).
/// </summary>
public enum AttackButton { Light = 0, Medium = 1, Heavy = 2, MediumHeavy = 3 }

/// <summary>Stick motions a power can need before the button (numpad notation, relative to facing).</summary>
public enum MotionInput
{
    /// <summary>Quarter circle back: down, down-back, back (2-1-4) + button.</summary>
    QuarterCircleBack,
    /// <summary>Down, forward - towards the opponent (2-6, or 2-3 with down still held) + button.</summary>
    DownForward,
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

    /// <summary>The Darklings button behind an attack button. Medium and heavy together count as heavy.</summary>
    public static InputEnum InputOf(AttackButton button) =>
        button == AttackButton.Light ? InputEnum.Light : button == AttackButton.Medium ? InputEnum.Medium : InputEnum.Heavy;

    /// <summary>
    /// Is everything but the moment right for this button: enough meter, not too many on screen? Then a press that comes
    /// a moment too early, while he is still busy, is kept for when he is free (PowerUser).
    /// </summary>
    public virtual bool IsReady(PowerUser user, AttackButton button) => true;

    /// <summary>Use the power. Return false if it can't be used right now (nothing happens then).</summary>
    public abstract bool TryActivate(PowerUser user, AttackButton button);
}
