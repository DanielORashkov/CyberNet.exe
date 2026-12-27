using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Added to the villain's fighter at runtime. Reads his stick + J/K/L, detects motions and fires the
/// matching power from his inventory. The CPU opponent gets one too, which reads no keys: BotAbilities feeds its Motion and
/// calls HandleButton, so the CPU's powers obey the same rules. When a power goes off, the Darklings normal attack for that
/// button press is cancelled, like a special move replacing a normal in a fighting game.
/// A motion + button that comes a moment too early, while he is still busy with the move before, is kept and goes off
/// as soon as he is free (FightTiming.EarlyPower).
/// Super cancel: a super (motion + O) may cut a special short (PowerItem.CanSuperCancel): the uppercut once it has hit
/// or been blocked, the fireball right after it is thrown. The special's own cooldown and fireball on screen don't stop
/// that super. A super can't be cancelled.
/// </summary>
[DefaultExecutionOrder(-600)] // before GameManager (-500) reads the Darklings input flags this frame
public class PowerUser : MonoBehaviour
{
    private static readonly string[] ActingAnimations = { "Idle", "WalkForward", "WalkBackward", "Crouch", "Run" };

    private Player _player;
    private PowerInventory _inventory;
    private FighterSkin _skin;
    private PlayerInput _playerInput;
    private InputAction _move, _light, _medium, _heavy, _harpoon;
    private int _index;
    /// <summary>Anti-spam: when each power can be used again (Time.time).</summary>
    private readonly System.Collections.Generic.Dictionary<PowerItem, float> _readyAt = new System.Collections.Generic.Dictionary<PowerItem, float>();

    /// <summary>Powers whose motion was just done, latest motion first (reused list).</summary>
    private readonly System.Collections.Generic.List<(PowerItem item, float completedAt)> _performed = new System.Collections.Generic.List<(PowerItem, float)>();

    /// <summary>Powers pressed too early, waiting until he is free (empty = none), the button and the fight frame it was pressed in.</summary>
    private readonly System.Collections.Generic.List<(PowerItem item, float completedAt)> _early = new System.Collections.Generic.List<(PowerItem, float)>();
    private AttackButton _earlyButton;
    private int _earlySince, _earlyFrame;

    /// <summary>The special he used last (null after a super), the fight frame and his state then, and whether its move has touched the opponent since.</summary>
    private PowerItem _special;
    private int _specialFrame, _specialState;
    private bool _specialConnected;

    public readonly MotionInputReader Motion = new MotionInputReader();
    public Player Player => _player;
    public PowerInventory Inventory => _inventory;
    public FighterSkin Skin => _skin;
    public bool FacingRight => _player.transform.localScale.x >= 0f;
    /// <summary>This fighter in the Darklings simulation (null before the battle runs).</summary>
    public PlayerNetwork SimPlayer
    {
        get
        {
            var sim = GameSimulation._players;
            return sim != null && _index < sim.Length ? sim[_index] : null;
        }
    }
    /// <summary>Super meter: the Darklings arcana gauge. It fills when this fighter hits, gets hit or blocks.</summary>
    public int SuperMeter => SimPlayer != null ? SimPlayer.arcanaGauge : 0;
    /// <summary>
    /// The direction he holds now, as on a number pad, towards the opponent = 6. It goes by where the opponent really is, not by
    /// which way he looks: they may have changed sides in the middle of his last move.
    /// </summary>
    public int HeldDirection
    {
        get
        {
            PlayerNetwork me = SimPlayer;
            if (_move == null || me == null || me.otherPlayer == null) return Motion.CurrentDirection;
            Vector2 stick = _move.ReadValue<Vector2>();
            bool right = me.otherPlayer.position.x == me.position.x ? FacingRight : me.otherPlayer.position.x > me.position.x;
            return MotionInputReader.ToNumpad(Mathf.RoundToInt(stick.x), Mathf.RoundToInt(stick.y), right);
        }
    }
    /// <summary>The attack M would be right now, with the direction he holds. Null: none.</summary>
    public HealthPower OnM
    {
        get
        {
            if (_inventory == null) return null;
            int held = HeldDirection;
            foreach (PowerItem item in _inventory.Items)
                if (item is HealthPower power && MotionInputReader.HeldFor(power.Motion) == held) return power;
            return null;
        }
    }
    /// <summary>He has the super meter for at least one of his powers that cost some with this button.</summary>
    public bool CanPayFor(AttackButton button)
    {
        if (_inventory == null) return false;
        foreach (PowerItem item in _inventory.Items)
        {
            int cost = item != null ? item.MeterCostFor(button) : 0;
            if (cost > 0 && SuperMeter >= cost) return true;
        }
        return false;
    }
    /// <summary>The motion of one of his powers was just done: a button pressed now uses it.</summary>
    public bool MotionJustDone
    {
        get
        {
            if (_inventory == null) return false;
            foreach (PowerItem item in _inventory.Items)
                if (item != null && Motion.Performed(item.Motion, Time.time)) return true;
            return false;
        }
    }
    /// <summary>Raised after a power fires (item, button).</summary>
    public event Action<PowerItem, AttackButton> OnPowerUsed;
    /// <summary>Raised when a power is pressed that he can't use now and that says why (PowerItem.WhyNot).</summary>
    public event Action<PowerItem, string> OnPowerRefused;
    /// <summary>While a super cancels a special: that special. Null the rest of the time.</summary>
    public PowerItem CancellingFrom { get; private set; }

    /// <param name="readsKeys">False for the CPU: then nothing but HandleButton (and Motion) fires a power.</param>
    public void Init(Player player, PowerInventory inventory, FighterSkin skin, bool readsKeys = true)
    {
        _player = player;
        _inventory = inventory;
        _skin = skin;
        _index = player.IsPlayerOne ? 0 : 1;
        if (!readsKeys) return;
        _playerInput = player.GetComponent<PlayerInput>();
        if (_playerInput != null && _playerInput.actions != null)
        {
            _move = _playerInput.actions.FindAction("Movement");
            _light = _playerInput.actions.FindAction("Light");
            _medium = _playerInput.actions.FindAction("Medium");
            _heavy = _playerInput.actions.FindAction("Heavy");
            _harpoon = _playerInput.actions.FindAction("Harpoon");
        }
        if (_move != null)
        {
            _move.performed += FeedMotion;
            _move.canceled += FeedMotion;
        }
    }

    private void OnEnable()
    {
        SharedGame.GameManager.BeforeFrame += DecideMAlone;
        SharedGame.GameManager.BeforeFrame += TryEarlyPower;
        SharedGame.GameManager.AfterFrame += WatchSpecial;
    }

    private void OnDisable()
    {
        SharedGame.GameManager.BeforeFrame -= DecideMAlone;
        SharedGame.GameManager.BeforeFrame -= TryEarlyPower;
        SharedGame.GameManager.AfterFrame -= WatchSpecial;
    }

    private void OnDestroy()
    {
        if (_move == null) return;
        _move.performed -= FeedMotion;
        _move.canceled -= FeedMotion;
    }

    /// <summary>Every change of direction, also when two come between two drawn frames: a quick motion must not lose a step.</summary>
    private void FeedMotion(InputAction.CallbackContext context) => FeedMotion(context.ReadValue<Vector2>());

    private void FeedMotion(Vector2 stick)
    {
        if (_player != null)
            Motion.Feed(MotionInputReader.ToNumpad(Mathf.RoundToInt(stick.x), Mathf.RoundToInt(stick.y), FacingRight), Time.time);
    }

    private void Update()
    {
        if (_player == null || _move == null) return;

        FeedMotion(_move.ReadValue<Vector2>());

        bool lightPressed = _light != null && _light.WasPressedThisFrame();
        bool mediumPressed = _medium != null && _medium.WasPressedThisFrame();
        bool heavyPressed = _heavy != null && _heavy.WasPressedThisFrame();
        // Two buttons in the same frame (the O key presses K + L): one combined button. Light and medium are just the medium one:
        // the boosted specials (LightMedium) have no input, only the CPU uses them.
        if (mediumPressed && heavyPressed) HandleButton(AttackButton.MediumHeavy, Time.time);
        else if (lightPressed && mediumPressed)
        {
            ClearDarklingsFlag(AttackButton.Light);
            HandleButton(AttackButton.Medium, Time.time);
        }
        else if (heavyPressed) HandleButton(AttackButton.Heavy, Time.time);
        else if (mediumPressed) HandleButton(AttackButton.Medium, Time.time);
        else if (lightPressed) HandleButton(AttackButton.Light, Time.time);
        else if (_harpoon != null && _harpoon.WasPressedThisFrame())
        {
            if (HeldDirection == 5) _mAlone = 0;
            else HandleButton(AttackButton.Harpoon, Time.time);
        }
    }

    /// <summary>
    /// M and a direction pressed together never arrive in exactly the same moment. So M alone waits this many fight frames: a
    /// forward or back that comes in that time still counts, and he doesn't pay for the wrong attack.
    /// </summary>
    private const int LateDirection = 3;
    private int _mAlone = -1;
    private bool _decidedAlone;
    /// <summary>Fight frames he has waited like that for the attack that starts now. It counts into its cast (VinePower).</summary>
    public int WaitedForDirection { get; private set; }

    /// <summary>Before every fight frame, while an M without a direction waits.</summary>
    private void DecideMAlone()
    {
        if (_mAlone < 0) return;
        bool came = HeldDirection is 4 or 6;
        if (!came && _mAlone < LateDirection)
        {
            _mAlone++;
            return;
        }
        _decidedAlone = !came;
        WaitedForDirection = _mAlone;
        try { HandleButton(AttackButton.Harpoon, Time.time); }
        finally
        {
            _decidedAlone = false;
            WaitedForDirection = 0;
        }
    }

    /// <summary>
    /// A button was pressed: fire the power whose motion was just done. If the inputs fit more than one
    /// motion, the one finished last wins; for the same motion, the first in the inventory. With Medium + Heavy
    /// only the motion finished last counts: a super he can't pay for must not turn into a different one.
    /// Two buttons with no power going off are just the stronger attack: O the heavy one. With the button of the attacks
    /// that cost health the direction he holds says which one it is.
    /// </summary>
    public bool HandleButton(AttackButton button, float time)
    {
        _early.Clear(); // the newest press counts
        _mAlone = -1;
        FindPerformed(button, time);
        bool canAct = CanAct();
        bool fired = Fire(button, _performed, time, canAct);
        if (!fired && !canAct) KeepForLater(button, time);
        if (!fired && button == AttackButton.MediumHeavy)
            ClearDarklingsFlag(AttackButton.Medium);
        if (!fired && button == AttackButton.LightMedium)
            ClearDarklingsFlag(AttackButton.Light);
        if (!fired) SayWhyNot(button);
        return fired;
    }

    private void SayWhyNot(AttackButton button)
    {
        if (Time.timeScale <= 0f || GameplayManager.Instance == null || !GameplayManager.Instance.HasGameStarted) return;
        foreach ((PowerItem item, _) in _performed)
        {
            string why = item.WhyNot(this, button);
            if (why == null) continue;
            OnPowerRefused?.Invoke(item, why);
            return;
        }
    }

    /// <summary>The first of these powers that can go off now: out of neutral, or as a super that cancels a special.</summary>
    private bool Fire(AttackButton button, System.Collections.Generic.List<(PowerItem item, float completedAt)> powers, float time, bool canAct)
    {
        if ((canAct || CanStart(powers)) && TryPowers(button, powers, time)) return true;
        PowerItem special = PowerItem.IsSuperButton(button) ? SuperCancelSource() : null;
        return special != null && TryPowers(button, powers, time, special);
    }

    /// <summary>Is there one he may start although he is busy (vines while he pulls with the harpoon)?</summary>
    private bool CanStart(System.Collections.Generic.List<(PowerItem item, float completedAt)> powers)
    {
        foreach ((PowerItem item, _) in powers)
            if (item.CanStart(this)) return true;
        return false;
    }

    /// <summary>The special a super may cancel right now, or null.</summary>
    private PowerItem SuperCancelSource()
    {
        PlayerNetwork me = SimPlayer;
        if (_special == null || me == null || !GameSimulation.Run || Time.timeScale <= 0f) return null;
        if (GameplayManager.Instance == null || !GameplayManager.Instance.HasGameStarted) return null;
        bool inIt = me.statesEntered == _specialState;
        // Only the special's own move may be cut short (the uppercut). Otherwise he must be free (right after a fireball):
        // not in a normal attack he started since, not while he is being hit.
        if (!(inIt && me.state == "Attack") && !CanAct()) return null;
        return _special.CanSuperCancel(GameSimulation.FramesStatic - _specialFrame, inIt, inIt && _specialConnected) ? _special : null;
    }

    /// <summary>After every fight frame: has the move his last special started touched the opponent (hit or block)?</summary>
    private void WatchSpecial()
    {
        PlayerNetwork me = SimPlayer;
        if (_special != null && me != null && me.statesEntered == _specialState && me.hitbox.enter)
            _specialConnected = true;
    }

    /// <summary>
    /// For a super that cancels a special and has no move of its own (the super fireball): he leaves the special's move
    /// at once, as if its recovery were over.
    /// </summary>
    public void LeaveCancelledMove()
    {
        PlayerNetwork me = SimPlayer;
        if (CancellingFrom == null || me == null || me.state != "Attack" || me.isAir) return;
        me.canChainAttack = false;
        me.CurrentState.EnterState(me, "Idle");
    }

    private void FindPerformed(AttackButton button, float time)
    {
        _performed.Clear();
        if (_inventory == null) return;
        int direction = _decidedAlone ? 5 : HeldDirection;
        foreach (PowerItem item in _inventory.Items)
        {
            if (item == null || !item.Uses(button)) continue;
            int held = MotionInputReader.HeldFor(item.Motion);
            float completedAt = held == 0 ? Motion.CompletedAt(item.Motion, time) : held == direction ? time : MotionInputReader.NotPerformed;
            if (completedAt == MotionInputReader.NotPerformed) continue;
            int i = _performed.Count;
            while (i > 0 && _performed[i - 1].completedAt < completedAt) i--;
            _performed.Insert(i, (item, completedAt));
        }
    }

    /// <summary>He is still busy: remember the powers that would go off if he were free (or once his special connects, for a super).</summary>
    private void KeepForLater(AttackButton button, float time)
    {
        PowerItem special = PowerItem.IsSuperButton(button) ? _special : null; // its cooldown won't stop a super that cancels it
        foreach ((PowerItem item, float completedAt) in _performed)
        {
            if (button == AttackButton.MediumHeavy && item.Motion != _performed[0].item.Motion) break;
            if ((item == special || CooldownLeft(item, time) <= 0f) && item.IsReady(this, button)) _early.Add((item, completedAt));
        }
        _earlyButton = button;
        _earlySince = _earlyFrame = GameSimulation.FramesStatic;
    }

    /// <summary>Before every fight frame, so it comes before the normal attack that waits for the same moment.</summary>
    private void TryEarlyPower()
    {
        if (_early.Count == 0) return;
        PlayerNetwork me = SimPlayer;
        // Too long ago, or the press has become a normal attack after all (a chain, or an attack in the air).
        if (me == null || !GameSimulation.Run || GameSimulation.FramesStatic - _earlyFrame > FightTiming.EarlyPower
            || _earlyButton != AttackButton.Harpoon && me.inputBuffer.WasUsed(PowerItem.InputOf(_earlyButton), _earlySince))
        {
            _early.Clear();
            return;
        }
        if (me.state == "Dash") _earlyFrame = GameSimulation.FramesStatic; // like the normal attacks: right after the dash
        bool canAct = CanAct();
        // Still busy. A super pressed a moment before his special connected goes off as soon as it does.
        if (!canAct && !CanStart(_early) && (!PowerItem.IsSuperButton(_earlyButton) || SuperCancelSource() == null)) return;
        Fire(_earlyButton, _early, Time.time, canAct);
        _early.Clear();
    }

    /// <param name="cancelling">The special a super cancels (null out of neutral): its cooldown doesn't count.</param>
    private bool TryPowers(AttackButton button, System.Collections.Generic.List<(PowerItem item, float completedAt)> powers, float time, PowerItem cancelling = null)
    {
        foreach ((PowerItem item, _) in powers)
        {
            if (button == AttackButton.MediumHeavy && item.Motion != powers[0].item.Motion) break;
            if (item != cancelling && CooldownLeft(item, time) > 0f) continue;
            CancellingFrom = cancelling;
            bool used;
            try { used = item.TryActivate(this, button); }
            finally { CancellingFrom = null; }
            if (!used) continue;
            _readyAt[item] = time + item.Cooldown;
            RememberSpecial(item, button);
            CancelDarklingsButton(button);
            Motion.Clear();
            if (_skin != null) _skin.ShowAction(button == AttackButton.Harpoon ? item.DisplayName : $"{item.DisplayName} ({button})", 0.5f);
            OnPowerUsed?.Invoke(item, button);
            return true;
        }
        return false;
    }

    /// <summary>A special may be super cancelled for a while (PowerItem.CanSuperCancel); a super never.</summary>
    private void RememberSpecial(PowerItem item, AttackButton button)
    {
        PlayerNetwork me = SimPlayer;
        _special = PowerItem.IsSuperButton(button) || me == null ? null : item;
        _specialFrame = GameSimulation.FramesStatic;
        _specialState = me != null ? me.statesEntered : -1;
        _specialConnected = false;
    }

    /// <summary>Seconds until this power can be used again (0 = ready).</summary>
    public float CooldownLeft(PowerItem item, float time) =>
        item != null && _readyAt.TryGetValue(item, out float readyAt) ? Mathf.Max(0f, readyAt - time) : 0f;

    /// <summary>Only from neutral: standing, walking or crouching on the ground, during the fight.</summary>
    public bool CanAct()
    {
        if (Time.timeScale <= 0f) return false;
        if (GameplayManager.Instance == null || !GameplayManager.Instance.HasGameStarted) return false;
        var sim = GameSimulation._players;
        if (sim == null || _index >= sim.Length || sim[_index] == null) return false;
        PlayerNetwork me = sim[_index];
        if (me.isAir) return false;
        return Array.IndexOf(ActingAnimations, me.animation) >= 0;
    }

    private void CancelDarklingsButton(AttackButton button)
    {
        if (button == AttackButton.Harpoon) return; // it is no Darklings attack
        // A press from before this frame already waits in the simulation: it must not become a normal attack as well.
        // Two of them for the buttons that press two (O, and the CPU's boosted specials).
        PlayerNetwork me = SimPlayer;
        int presses = button == AttackButton.MediumHeavy || button == AttackButton.LightMedium ? 2 : 1;
        for (int i = 0; i < presses && me != null; i++)
        {
            int press = me.inputBuffer.Find(InputBufferNetwork.Attacks, FightTiming.ChainPress);
            if (press >= 0) me.inputBuffer.Use(press);
        }
        switch (button)
        {
            case AttackButton.MediumHeavy:
                ClearDarklingsFlag(AttackButton.Medium);
                ClearDarklingsFlag(AttackButton.Heavy);
                break;
            case AttackButton.LightMedium:
                ClearDarklingsFlag(AttackButton.Light);
                ClearDarklingsFlag(AttackButton.Medium);
                break;
            default:
                ClearDarklingsFlag(button);
                break;
        }
    }

    private void ClearDarklingsFlag(AttackButton button)
    {
        bool one = _index == 0;
        switch (button)
        {
            case AttackButton.Light: if (one) NetworkInput.ONE_LIGHT_INPUT = false; else NetworkInput.TWO_LIGHT_INPUT = false; break;
            case AttackButton.Medium: if (one) NetworkInput.ONE_MEDIUM_INPUT = false; else NetworkInput.TWO_MEDIUM_INPUT = false; break;
            case AttackButton.Heavy: if (one) NetworkInput.ONE_HEAVY_INPUT = false; else NetworkInput.TWO_HEAVY_INPUT = false; break;
        }
        NetworkInput.Unpress(one, button == AttackButton.Light ? NetworkInput.LIGHT_BYTE : button == AttackButton.Medium ? NetworkInput.MEDIUM_BYTE : NetworkInput.HEAVY_BYTE);
    }

    /// <summary>Where the villain's hands are, roughly (world units).</summary>
    public Vector3 HandPosition(float forward, float height)
    {
        Vector3 p = _player.transform.position;
        return new Vector3(p.x + (FacingRight ? forward : -forward), p.y + height, p.z);
    }

    /// <summary>The PowerUser of player 1 (the villain) or player 2 (the CPU); null if he has none.</summary>
    public static PowerUser Of(bool playerOne)
    {
        foreach (PowerUser user in FindObjectsByType<PowerUser>(FindObjectsSortMode.None))
            if (user._player != null && user._player.IsPlayerOne == playerOne) return user;
        return null;
    }

    public Player Opponent
    {
        get
        {
            var gm = GameplayManager.Instance;
            if (gm == null) return null;
            return gm.PlayerOne == _player ? gm.PlayerTwo : gm.PlayerOne;
        }
    }
}
