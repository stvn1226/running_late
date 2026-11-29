using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerControllerModular : MonoBehaviour
{
    [Header("Configuration")]
    public PlayerConfig config;
    
    [Header("Component References")]
    private PlayerInputActions inputActions;
    [SerializeField] private PlayerStates states;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerJump jump;
    [SerializeField] private PlayerPhysics physics;
    [SerializeField] private PlayerStateManager stateManager;
    [SerializeField] private PlayerAirDodge airDodge;
    [SerializeField] private PlayerDive dive;

    [Header("Mobile")]
    [Tooltip("Assign the MobileInputHandler component when building for mobile. " +
             "When set, the legacy InputActions are disabled and gesture-based input takes over.")]
    [SerializeField] private MobileInputHandler mobileInputHandler;
    [SerializeField] private bool forceMobileModeEditor = false;
    
    public bool ForceMobileModeEditor => forceMobileModeEditor;
    
    public Transform camTarget;
    
    private bool inputEnabled = true;

    /// <summary>Returns true when mobile gesture input is driving the player.</summary>
    public bool IsMobileMode 
    {
        get 
        {
#if UNITY_EDITOR
            // In Editor: ONLY the explicit toggle controls mobile mode.
            // The MobileInputHandler.enabled state is NOT checked here to avoid circularity.
            return forceMobileModeEditor;
#elif UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return false; // Mac, PC, WebGL always use keyboard/gamepad
#endif
        }
    }


    private void Awake()
    {
        inputActions = new PlayerInputActions();

        // Auto-detect MobileInputHandler on the same GameObject if not assigned
        if (mobileInputHandler == null)
        {
            mobileInputHandler = GetComponent<MobileInputHandler>();
        }

        if (config != null)
        {
            AssignConfigToComponents();
        }

        // Platform-aware enable/disable of MobileInputHandler
#if UNITY_EDITOR
        // Editor: respect forceMobileModeEditor. If false, disable it so keyboard works.
        if (mobileInputHandler != null)
            mobileInputHandler.enabled = forceMobileModeEditor;

        if (!forceMobileModeEditor && states != null)
            states.moveInput = Vector2.zero; // Clean up prefab auto-run state
#elif UNITY_ANDROID || UNITY_IOS
        if (mobileInputHandler != null)
            mobileInputHandler.enabled = true;
#else
        // Mac, PC, WebGL: always disable MobileInputHandler
        if (mobileInputHandler != null)
            mobileInputHandler.enabled = false;

        if (states != null)
            states.moveInput = Vector2.zero; // Clean up prefab auto-run state
#endif
    }

    private void Start()
    {
        if (config != null)
        {
            states.jumpBufferTimer = config.jumpBufferTime;
        }

        // Final safety check to stop ghost movement on non-mobile platforms
        if (!IsMobileMode && states != null)
        {
            states.moveInput = Vector2.zero;
        }

        if (IsMobileMode)
        {
            // Disable legacy input and notify the detector
            inputActions.Gameplay.Disable();
            ControllerTypeDetector.Instance?.SetMobileMode();
            GameLogger.LogInput("PlayerControllerModular: Mobile mode active — legacy InputActions disabled.");

            if (UI.Platform.MobileControlsManager.Instance != null)
            {
                UI.Platform.MobileControlsManager.Instance.SetControlsVisible(true);
            }
            else
            {
                var buttons = UI.Platform.MobileControlsManager.FindMobileButtons();
                if (buttons != null) buttons.SetActive(true);
            }
        }
    }

    private void OnEnable()
    {
        if (IsMobileMode) return; // Mobile handler drives input directly

        inputActions.Gameplay.Run.performed += OnMove;
        inputActions.Gameplay.Run.canceled += OnMove;
        inputActions.Gameplay.Jump.performed += OnJumpStart;
        inputActions.Gameplay.Jump.canceled += OnJumpEnd;
        inputActions.Gameplay.Crouch.performed += OnCrouchStart;
        inputActions.Gameplay.Crouch.canceled += OnCrouchEnd;
        inputActions.Gameplay.WallRun.performed += OnWallRunStart;
        inputActions.Gameplay.WallRun.canceled += OnWallRunEnd;
        inputActions.Gameplay.Kick.performed += OnKick;
        inputActions.Gameplay.DropDown.performed += OnDropDownStart;
        inputActions.Gameplay.DropDown.canceled += OnDropDownEnd;
        inputActions.Gameplay.AirDodge.performed += OnAirDodge;
        inputActions.Gameplay.Dive.performed += OnDive;
        inputActions.Gameplay.Pause.performed += OnPause; // Centralized Pause handle

        inputActions.Gameplay.Reset.performed += OnReset;
        
        inputActions.Gameplay.Enable();
    }

    private void OnDisable()
    {
        if (IsMobileMode) return;

        inputActions.Gameplay.Run.performed -= OnMove;
        inputActions.Gameplay.Run.canceled -= OnMove;
        inputActions.Gameplay.Jump.performed -= OnJumpStart;
        inputActions.Gameplay.Jump.canceled -= OnJumpEnd;
        inputActions.Gameplay.Crouch.performed -= OnCrouchStart;
        inputActions.Gameplay.Crouch.canceled -= OnCrouchEnd;
        inputActions.Gameplay.WallRun.performed -= OnWallRunStart;
        inputActions.Gameplay.WallRun.canceled -= OnWallRunEnd;
        inputActions.Gameplay.Kick.performed -= OnKick;
        inputActions.Gameplay.DropDown.performed -= OnDropDownStart;
        inputActions.Gameplay.DropDown.canceled -= OnDropDownEnd;
        inputActions.Gameplay.AirDodge.performed -= OnAirDodge;
        inputActions.Gameplay.Dive.performed -= OnDive;
        inputActions.Gameplay.Pause.performed -= OnPause;

        inputActions.Gameplay.Reset.performed -= OnReset;
        
        inputActions.Gameplay.Disable();
    }

    private void Update()
    {
        if (inputActions == null)
        {
            inputActions = new PlayerInputActions();
        }

        if (!inputEnabled)
        {
            if (!IsMobileMode && inputActions.Gameplay.enabled)
            {
                inputActions.Gameplay.Disable();
            }
            return;
        }
        
        if (IsMobileMode) return; // Mobile handler manages its own pause state via OnDisable

        if (UIManager.Instance != null && UIManager.Instance.IsPaused)
        {
            if (inputActions.Gameplay.enabled)
            {
                inputActions.Gameplay.Disable();
            }
        }
        else
        {
            if (!inputActions.Gameplay.enabled)
            {
                inputActions.Gameplay.Enable();
            }
        }
    }

    private void AssignConfigToComponents()
    {
        if (movement != null) movement.config = config;
        if (jump != null) jump.config = config;
        if (physics != null) physics.config = config;
        if (stateManager != null) stateManager.config = config;
        if (airDodge != null) airDodge.config = config;
        if (dive != null) dive.config = config;
        if (mobileInputHandler != null) mobileInputHandler.SetConfig(config);
    }

    /// <summary>Effective touch running mode (Automatic when no config is assigned).</summary>
    public RunningMode MobileRunningMode => config != null ? config.mobileRunningMode : RunningMode.Automatic;

    #region Input Callbacks
    private void OnMove(InputAction.CallbackContext context)
    {
        Vector2 input = context.ReadValue<Vector2>();
    
        const float deadzone = 0.3f;
    
        float x = Mathf.Abs(input.x) > deadzone ? Mathf.Sign(input.x) : 0f;
        float y = Mathf.Abs(input.y) > deadzone ? Mathf.Sign(input.y) : 0f;
    
        states.moveInput = new Vector2(x, y);
    }

    private void OnJumpStart(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.SetJumpPressed();
            if (config != null)
            {
                states.jumpBufferTimer = config.jumpBufferTime;
            }
        }
    }

    private void OnJumpEnd(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.SetJumpReleased();
        }
    }

    private void OnCrouchStart(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.crouchHeld = true;
            
            if (config != null && !states.isGrounded)
            {
                states.BufferCrouchInput(config.longJumpBufferTime);
            }
        }
    }

    private void OnCrouchEnd(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.crouchHeld = false;
        }
    }

    private void OnWallRunStart(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.wallRunHeld = true;
        }
    }

    private void OnWallRunEnd(InputAction.CallbackContext context)
    {
        if (states != null)
        {
            states.wallRunHeld = false;
        }
    }

    private void OnKick(InputAction.CallbackContext context)
    {
        if (states != null && config != null)
        {
            states.SetKickPressed(config.kickDuration);
        }
    }

    private void OnDropDownStart(InputAction.CallbackContext context)
    {
        GameLogger.LogInput("OnDropDownStart called!");
        if (states != null)
        {
            states.SetDropDownPressed();
        }
    }

    private void OnDropDownEnd(InputAction.CallbackContext context)
    {
        GameLogger.LogInput("OnDropDownEnd called!");
        if (states != null)
        {
            states.SetDropDownReleased();
        }
    }

    private void OnAirDodge(InputAction.CallbackContext context)
    {
        GameLogger.LogInput("OnAirDodge called!");
        if (states != null)
        {
            states.SetAirDodgePressed();
        }
    }

    private void OnDive(InputAction.CallbackContext context)
    {
        GameLogger.LogInput("OnDive called!");
        if (states != null)
        {
            states.SetDivePressed();
        }
    }

    private void OnPause(InputAction.CallbackContext context)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.TogglePause();
        }
    }
    
    // --- Mobile UI Button ---
    // Wire these to a UI Button's EventTrigger:
    //   PointerDown → OnJumpButtonDown
    //   PointerUp   → OnJumpButtonUp
    public void OnJumpButtonDown()
    {
        if (states == null) return;
        states.SetJumpPressed();
        if (config != null)
            states.jumpBufferTimer = config.jumpBufferTime;
    }

    public void OnJumpButtonUp()
    {
        if (states != null)
            states.SetJumpReleased();
    }

    public void OnSlideButtonDown()
    {
        if (states == null) return;
        states.crouchHeld = true;
        if (config != null && !states.isGrounded)
            states.BufferCrouchInput(config.longJumpBufferTime);
    }

    public void OnSlideButtonUp()
    {
        if (states != null)
            states.crouchHeld = false;
    }

    public void OnKickButton()
    {
        if (states != null && config != null)
            states.SetKickPressed(config.kickDuration);
    }

    public void OnDiveButton()
    {
        if (states != null)
            states.SetDivePressed();
    }

    public void OnDropDownButtonDown()
    {
        if (states != null)
            states.SetDropDownPressed();
    }

    public void OnDropDownButtonUp()
    {
        if (states != null)
            states.SetDropDownReleased();
    }

    // Climb goes through MobileInputHandler so the button and the optional grip zone
    // can't release each other's hold (multitouch).
    public void OnClimbButtonDown()
    {
        if (mobileInputHandler != null) mobileInputHandler.SetClimbHeld(true);
        else if (states != null) states.wallRunHeld = true;
    }

    public void OnClimbButtonUp()
    {
        if (mobileInputHandler != null) mobileInputHandler.SetClimbHeld(false);
        else if (states != null) states.wallRunHeld = false;
    }

    // Run is resolved by MobileInputHandler according to config.mobileRunningMode.
    public void OnRunButtonDown()
    {
        if (mobileInputHandler != null) mobileInputHandler.SetRunHeld(true);
    }

    public void OnRunButtonUp()
    {
        if (mobileInputHandler != null) mobileInputHandler.SetRunHeld(false);
    }
    #endregion

    #region Component Management
    public void SetConfig(PlayerConfig newConfig)
    {
        config = newConfig;
        AssignConfigToComponents();
    }

    public PlayerStates GetStates() => states;
    public PlayerConfig GetConfig() => config;
    
    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        
        if (!enabled)
        {
            if (!IsMobileMode && inputActions.Gameplay.enabled)
            {
                inputActions.Gameplay.Disable();
            }

            if (IsMobileMode && mobileInputHandler != null)
            {
                mobileInputHandler.enabled = false;
            }
            
            if (states != null)
            {
                states.moveInput = Vector2.zero;
                states.jumpPressed = false;
                states.jumpHeld = false;
            }
            
            GameLogger.Log("INPUT", "Player input disabled");
        }
        else
        {
            if (!IsMobileMode && !inputActions.Gameplay.enabled)
            {
                inputActions.Gameplay.Enable();
            }

            if (mobileInputHandler != null && !mobileInputHandler.enabled)
            {
                mobileInputHandler.enabled = true;
            }

            GameLogger.Log("INPUT", "Player input enabled");
        }
    }
    #endregion

    #region Validation
    private void OnValidate()
    {
        if (config != null)
        {
            AssignConfigToComponents();
        }
    }
    #endregion

    #region Fast Retry
    private void OnReset(InputAction.CallbackContext context)
    {
        FastRetry();
    }

    public void FastRetry()
    {
        if (LevelStarter.Instance == null || LevelManager.Instance == null)
        {
            GameLogger.LogWarning("PLAYER", "Cannot retry: LevelStarter or LevelManager not found");
            return;
        }

        int currentSeed = LevelStarter.Instance.GetCurrentSeed();
    
        PlayerPrefs.SetInt("RetrySeed", currentSeed);
        PlayerPrefs.SetInt("UseRetrySeed", 1);
        PlayerPrefs.SetInt("RetryPathMode", (int)LevelStarter.Instance.GetPathMode());
    
        GameLogger.Log("PLAYER", $"Fast retry triggered for seed: {currentSeed}");
    
        LevelManager.Instance.ReplayLevel();
    }
    #endregion
}
