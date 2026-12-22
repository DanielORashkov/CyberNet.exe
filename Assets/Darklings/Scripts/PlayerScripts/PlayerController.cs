using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using static UnityEngine.InputSystem.InputAction;

[RequireComponent(typeof(InputBuffer))]
public class PlayerController : BaseController
{
    public PromptsInput CurrentPrompts { get; set; }
    private readonly string _controlRebindKey = "rebinds";
    private bool _dashForwardPressed;
    private bool _dashBackPressed;
    private int _dashForwardLastInputTime;
    private int _dashBackLastInputTime;
    /// <summary>CyberNet: two taps to the same side dash when they are at most this many fight frames apart.</summary>
    public const int DashTime = 12;
    /// <summary>CyberNet: where the stick or the keys point right now, also while the controller is switched off.</summary>
    private Vector2Int _direction;
    public static UnityEvent<Vector2Int, bool> OnInputDirection = new UnityEvent<Vector2Int, bool>();

    void Start()
    {
        string rebinds = PlayerPrefs.GetString(_controlRebindKey);
        _playerInput.actions.LoadBindingOverridesFromJson(rebinds);
        _playerInput.actions.actionMaps[(int)ActionSchemeTypes.Training].Enable();
    }

    //GAMEPLAY
    //Sequences
    public void Movement(CallbackContext callbackContext)
    {
        Vector2 value = callbackContext.ReadValue<Vector2>();
        _direction = new Vector2Int(Mathf.RoundToInt(value.x), Mathf.RoundToInt(value.y));
        OnInputDirection?.Invoke(_direction, _player.IsPlayerOne);
        HoldDirection();
    }

    private void HoldDirection() => NetworkInput.HoldDirection(_player.IsPlayerOne, IsControllerEnabled ? _direction : Vector2Int.zero);

    // CyberNet: a direction held while the round begins counts at once, and none is left over when it ends.
    public override void ActivateInput()
    {
        base.ActivateInput();
        HoldDirection();
    }

    public override void DeactivateInput()
    {
        base.DeactivateInput();
        HoldDirection();
    }

    //Triggers
    public void Light(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_LIGHT_INPUT, ref NetworkInput.TWO_LIGHT_INPUT, NetworkInput.LIGHT_BYTE);

    public void Medium(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_MEDIUM_INPUT, ref NetworkInput.TWO_MEDIUM_INPUT, NetworkInput.MEDIUM_BYTE);

    public void Heavy(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_HEAVY_INPUT, ref NetworkInput.TWO_HEAVY_INPUT, NetworkInput.HEAVY_BYTE);

    public void Arcane(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_ARCANA_INPUT, ref NetworkInput.TWO_ARCANA_INPUT, NetworkInput.ARCANA_BYTE);

    public void Assist(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_SHADOW_INPUT, ref NetworkInput.TWO_SHADOW_INPUT, NetworkInput.SHADOW_BYTE);

    public void Throw(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_GRAB_INPUT, ref NetworkInput.TWO_GRAB_INPUT, NetworkInput.GRAB_BYTE);

    public void Parry(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_BLUE_FRENZY_INPUT, ref NetworkInput.TWO_BLUE_FRENZY_INPUT, NetworkInput.BLUE_FRENZY_BYTE);

    public void RedFrenzy(CallbackContext callbackContext) => SetInput(callbackContext, ref NetworkInput.ONE_RED_FRENZY_INPUT, ref NetworkInput.TWO_RED_FRENZY_INPUT, NetworkInput.RED_FRENZY_BYTE);

    private void SetInput(CallbackContext callbackContext, ref bool inputOne, ref bool InputTwo, int inputByte)
    {
        bool pressed = callbackContext.performed && IsControllerEnabled;
        if (_player.IsPlayerOne)
            inputOne = pressed;
        else
            InputTwo = pressed;
        if (pressed)
            NetworkInput.Press(_player.IsPlayerOne, inputByte);
    }

    public void DashForward(CallbackContext callbackContext)
    {
        if (callbackContext.performed && IsControllerEnabled)
            if (!_dashForwardPressed)
            {
                _dashForwardPressed = true;
                _dashForwardLastInputTime = DemonicsWorld.Frame;
            }
            else
            {
                int timeSinceLastPress = DemonicsWorld.Frame - _dashForwardLastInputTime;
                if (timeSinceLastPress <= DashTime)
                {
                    if (_player.IsPlayerOne)
                        NetworkInput.ONE_DASH_FORWARD_INPUT = true;
                    else
                        NetworkInput.TWO_DASH_FORWARD_INPUT = true;
                    NetworkInput.Press(_player.IsPlayerOne, NetworkInput.DASH_FORWARD_BYTE);
                    _dashForwardPressed = false;
                }
                _dashForwardLastInputTime = DemonicsWorld.Frame;
            }
        else
        {
            if (_player.IsPlayerOne)
                NetworkInput.ONE_DASH_FORWARD_INPUT = false;
            else
                NetworkInput.TWO_DASH_FORWARD_INPUT = false;
        }
    }

    public void DashBack(CallbackContext callbackContext)
    {
        if (callbackContext.performed && IsControllerEnabled)
            if (!_dashBackPressed)
            {
                _dashBackPressed = true;
                _dashBackLastInputTime = DemonicsWorld.Frame;
            }
            else
            {
                int timeSinceLastPress = DemonicsWorld.Frame - _dashBackLastInputTime;
                if (timeSinceLastPress <= DashTime)
                {
                    if (_player.IsPlayerOne)
                        NetworkInput.ONE_DASH_BACKWARD_INPUT = true;
                    else
                        NetworkInput.TWO_DASH_BACKWARD_INPUT = true;
                    NetworkInput.Press(_player.IsPlayerOne, NetworkInput.DASH_BACKWARD_BYTE);
                    _dashBackPressed = false;
                }
                _dashBackLastInputTime = DemonicsWorld.Frame;
            }
        else
        {
            if (_player.IsPlayerOne)
                NetworkInput.ONE_DASH_BACKWARD_INPUT = false;
            else
                NetworkInput.TWO_DASH_BACKWARD_INPUT = false;
        }
    }

    public void Pause(CallbackContext callbackContext)
    {
        if (NetworkInput.IS_LOCAL)
        {
            if (callbackContext.performed)
                _player.Pause(_brainController.IsPlayerOne);
            if (callbackContext.canceled)
                _player.UnPause();
        }
    }
    //TRAINING
    public void Reset(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
        {
            if (_player.IsPlayerOne)
                GameplayManager.Instance.ResetRound(GameSimulation._players[0].direction);
            else
                GameplayManager.Instance.ResetRound(GameSimulation._players[1].direction);
        }
    }

    public void Switch(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            GameplayManager.Instance.SwitchCharacters();
    }
    //UI
    public void Confirm(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnConfirm?.Invoke();
    }

    public void Back(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnBack?.Invoke();
    }

    public void Stage(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnStage?.Invoke();
    }

    public void Coop(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnCoop?.Invoke();
    }

    public void Controls(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnControls?.Invoke();
    }

    public void ToggleFramedata(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnToggleFramedata?.Invoke();
    }

    public void PageLeft(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnLeftPage?.Invoke();
    }

    public void PageRight(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnRightPage?.Invoke();
    }

    public void NavigationRight(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnRightNavigation?.Invoke();
    }

    public void NavigationLeft(CallbackContext callbackContext)
    {
        if (callbackContext.performed)
            CurrentPrompts?.OnLeftNavigation?.Invoke();
    }
}
