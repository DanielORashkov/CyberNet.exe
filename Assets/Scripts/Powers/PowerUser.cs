using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Added to the villain's fighter at runtime. Reads his stick + J/K/L, detects motions and fires the
/// matching power from his inventory. When a power goes off, the Darklings normal attack for that
/// button press is cancelled, like a special move replacing a normal in a fighting game.
/// </summary>
[DefaultExecutionOrder(-600)] // before GameManager (-500) reads the Darklings input flags this frame
public class PowerUser : MonoBehaviour
{
    private static readonly string[] ActingAnimations = { "Idle", "WalkForward", "WalkBackward", "Crouch" };

    private Player _player;
    private PowerInventory _inventory;
    private FighterSkin _skin;
    private PlayerInput _playerInput;
    private InputAction _move, _light, _medium, _heavy;
    private int _index;
    /// <summary>Anti-spam: when each power can be used again (Time.time).</summary>
    private readonly System.Collections.Generic.Dictionary<PowerItem, float> _readyAt = new System.Collections.Generic.Dictionary<PowerItem, float>();

    /// <summary>Powers whose motion was just done, latest motion first (reused list).</summary>
    private readonly System.Collections.Generic.List<(PowerItem item, float completedAt)> _performed = new System.Collections.Generic.List<(PowerItem, float)>();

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
    /// <summary>Raised after a power fires (item, button).</summary>
    public event Action<PowerItem, AttackButton> OnPowerUsed;

    public void Init(Player player, PowerInventory inventory, FighterSkin skin)
    {
        _player = player;
        _inventory = inventory;
        _skin = skin;
        _index = player.IsPlayerOne ? 0 : 1;
        _playerInput = player.GetComponent<PlayerInput>();
        if (_playerInput != null && _playerInput.actions != null)
        {
            _move = _playerInput.actions.FindAction("Movement");
            _light = _playerInput.actions.FindAction("Light");
            _medium = _playerInput.actions.FindAction("Medium");
            _heavy = _playerInput.actions.FindAction("Heavy");
        }
    }

    private void Update()
    {
        if (_player == null || _move == null) return;

        Vector2 stick = _move.ReadValue<Vector2>();
        Motion.Feed(MotionInputReader.ToNumpad(Mathf.RoundToInt(stick.x), Mathf.RoundToInt(stick.y), FacingRight), Time.time);

        bool mediumPressed = _medium != null && _medium.WasPressedThisFrame();
        bool heavyPressed = _heavy != null && _heavy.WasPressedThisFrame();
        // K + L in the same frame (the O key presses both): one combined button.
        if (mediumPressed && heavyPressed) HandleButton(AttackButton.MediumHeavy, Time.time);
        else if (heavyPressed) HandleButton(AttackButton.Heavy, Time.time);
        else if (mediumPressed) HandleButton(AttackButton.Medium, Time.time);
        else if (_light != null && _light.WasPressedThisFrame()) HandleButton(AttackButton.Light, Time.time);
    }

    /// <summary>
    /// A button was pressed: fire the power whose motion was just done. If the inputs fit more than one
    /// motion, the one finished last wins; for the same motion, the first in the inventory. With Medium + Heavy
    /// only the motion finished last counts: a super he can't pay for must not turn into a different one.
    /// Medium + Heavy with no power going off is just the heavy attack (the medium press is dropped).
    /// </summary>
    public bool HandleButton(AttackButton button, float time)
    {
        bool fired = TryPowers(button, time);
        if (!fired && button == AttackButton.MediumHeavy)
            ClearDarklingsFlag(AttackButton.Medium);
        return fired;
    }

    private bool TryPowers(AttackButton button, float time)
    {
        if (_inventory == null || !CanAct()) return false;
        _performed.Clear();
        foreach (PowerItem item in _inventory.Items)
        {
            if (item == null) continue;
            float completedAt = Motion.CompletedAt(item.Motion, time);
            if (completedAt == MotionInputReader.NotPerformed) continue;
            int i = _performed.Count;
            while (i > 0 && _performed[i - 1].completedAt < completedAt) i--;
            _performed.Insert(i, (item, completedAt));
        }
        foreach ((PowerItem item, _) in _performed)
        {
            if (button == AttackButton.MediumHeavy && item.Motion != _performed[0].item.Motion) break;
            if (CooldownLeft(item, time) > 0f) continue;
            if (!item.TryActivate(this, button)) continue;
            _readyAt[item] = time + item.Cooldown;
            CancelDarklingsButton(button);
            Motion.Clear();
            if (_skin != null) _skin.ShowAction($"{item.DisplayName} ({button})", 0.5f);
            OnPowerUsed?.Invoke(item, button);
            return true;
        }
        return false;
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
        if (button == AttackButton.MediumHeavy)
        {
            ClearDarklingsFlag(AttackButton.Medium);
            ClearDarklingsFlag(AttackButton.Heavy);
        }
        else
            ClearDarklingsFlag(button);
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
    }

    /// <summary>Where the villain's hands are, roughly (world units).</summary>
    public Vector3 HandPosition(float forward, float height)
    {
        Vector3 p = _player.transform.position;
        return new Vector3(p.x + (FacingRight ? forward : -forward), p.y + height, p.z);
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
