using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Single owner of touch-driven PlayerStates input on mobile.
///
/// On-screen buttons (MobileActionButton → PlayerControllerModular) report Run/Climb here,
/// and this component resolves them into PlayerStates every frame:
///
///   Run  → states.moveInput.x, according to PlayerConfig.mobileRunningMode:
///            Automatic : always 1 (original behavior).
///            Manual    : 1 while Run is held, then keeps 1 for runReleaseGracePeriod
///                        seconds after release (optional fade-out), then 0.
///            Toggle    : each Run press flips running on/off.
///   Climb → states.wallRunHeld = climbButtonHeld || rightSideGripHeld.
///
/// Jump / Slide go straight to PlayerStates through PlayerControllerModular (unchanged).
/// The run state is cleared on pause, end panels, disable (countdown, death) and focus loss.
/// No per-frame allocations: one float timer, no coroutines.
/// </summary>
[RequireComponent(typeof(PlayerStates))]
public class MobileInputHandler : MonoBehaviour
{
    [Header("Right-Side Grip Zone (legacy)")]
    [Tooltip("Legacy 3-button scheme: holding any empty spot on the right side of the screen acts as Climb. " +
             "Off by default now that there is a dedicated Climb button (avoids accidental climbs near Run/Jump).")]
    [SerializeField] private bool enableRightSideGripZone = false;

    [Tooltip("Screen width fraction where the grip zone starts.")]
    [Range(0.3f, 0.8f)]
    [SerializeField] private float gripZoneStartX = 0.4f;

    [Header("References")]
    [SerializeField] private PlayerStates states;
    [Tooltip("Fallback only. The PlayerControllerModular's config is used when available so all components read the same asset.")]
    [SerializeField] private PlayerConfig config;

    // ─── Runtime: Run ─────────────────────────────────────────────────────────
    private bool  runButtonHeld;
    private bool  runToggledOn;
    private float runGraceTimer;   // > 0 while Manual grace period is active

    // ─── Runtime: Climb ───────────────────────────────────────────────────────
    private bool   climbButtonHeld;
    private Finger gripFinger;

    // ─── Cached ───────────────────────────────────────────────────────────────
    private PlayerControllerModular playerController;
    private PointerEventData        cachedPointerData;
    private EventSystem             cachedEventSystem;
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>(8);

    // ─── Public read-only state (debug HUD / tests) ───────────────────────────
    public RunningMode CurrentRunningMode => config != null ? config.mobileRunningMode : RunningMode.Automatic;
    public bool  IsRunButtonHeld   => runButtonHeld;
    public float RunGraceRemaining => runGraceTimer;

    // ─── Lifecycle ────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (states == null) states = GetComponent<PlayerStates>();
        playerController = GetComponent<PlayerControllerModular>();
        ResolveConfig();
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        Touch.onFingerDown += OnFingerDown;
        Touch.onFingerMove += OnFingerMove;
        Touch.onFingerUp   += OnFingerUp;
    }

    private void OnDisable()
    {
        Touch.onFingerDown -= OnFingerDown;
        Touch.onFingerMove -= OnFingerMove;
        Touch.onFingerUp   -= OnFingerUp;
        EnhancedTouchSupport.Disable();

        // Disabled during countdown, by SetInputEnabled(false) and on scene teardown.
        // Run button "held" is kept on purpose: holding Run through the countdown launches the run.
        CancelRunGrace();
        runToggledOn = false;
        gripFinger = null;
        ReleaseAllInputs();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ResetTransientInput();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetTransientInput();
    }

    private void Update()
    {
        // Guard: only drive input when the player is actually in mobile mode.
        // Prevents ghost movement in the Editor when this component is enabled on desktop.
        if (playerController != null && !playerController.IsMobileMode) return;
        if (states == null) return;

        // Pause / Victory / Defeat: cancel run persistence so nothing carries over on resume.
        if (UIManager.Instance != null && UIManager.Instance.IsPaused)
        {
            ResetTransientInput();
            states.moveInput = Vector2.zero;
            return;
        }

        float runAxis = EvaluateRunAxis(Time.deltaTime);

        // Keep knockback physics clean while staggered (original behavior).
        states.moveInput = states.isStaggered ? Vector2.zero : new Vector2(runAxis, 0f);

        // Safety: the grip finger was lost without an up event.
        if (gripFinger != null && !gripFinger.isActive)
        {
            gripFinger = null;
            ApplyWallRunHeld();
        }
    }

    private void ResolveConfig()
    {
        if (playerController != null && playerController.GetConfig() != null)
            config = playerController.GetConfig();
    }

    /// <summary>Called by PlayerControllerModular when its config changes.</summary>
    public void SetConfig(PlayerConfig newConfig)
    {
        if (newConfig != null) config = newConfig;
    }

    // ─── Run ──────────────────────────────────────────────────────────────────

    private float EvaluateRunAxis(float deltaTime)
    {
        if (config == null) return 1f; // Safe fallback: original auto-run

        float axis;
        switch (config.mobileRunningMode)
        {
            case RunningMode.Manual:
                if (runButtonHeld)
                {
                    axis = 1f;
                }
                else if (runGraceTimer > 0f)
                {
                    runGraceTimer = Mathf.Max(0f, runGraceTimer - deltaTime);
                    float fade = config.runGraceFadeOut;
                    axis = (fade > 0f && runGraceTimer < fade) ? runGraceTimer / fade : 1f;
                }
                else
                {
                    axis = 0f;
                }
                break;

            case RunningMode.Toggle:
                axis = runToggledOn ? 1f : 0f;
                break;

            default: // Automatic
                return 1f;
        }

        // Climb keeps forward pressure in the air / on a wall so wall catches and
        // PlayerStateManager's |moveInput.x| > 0.1 wall-run gate keep working.
        if (axis < 1f && config.climbSustainsRun && states.wallRunHeld &&
            (states.isWallRunning || !states.isGrounded))
        {
            axis = 1f;
        }

        return axis;
    }

    public void SetRunHeld(bool held)
    {
        if (held == runButtonHeld) return;
        runButtonHeld = held;

        if (config == null) return;

        if (held)
        {
            // Re-press always cancels/restarts the grace period.
            CancelRunGrace();
            if (config.mobileRunningMode == RunningMode.Toggle)
                runToggledOn = !runToggledOn;
        }
        else if (config.mobileRunningMode == RunningMode.Manual)
        {
            runGraceTimer = config.runReleaseGracePeriod;
        }
    }

    public void CancelRunGrace() => runGraceTimer = 0f;

    // ─── Climb ────────────────────────────────────────────────────────────────

    public void SetClimbHeld(bool held)
    {
        climbButtonHeld = held;
        ApplyWallRunHeld();
    }

    private void ApplyWallRunHeld()
    {
        if (states != null)
            states.wallRunHeld = climbButtonHeld || gripFinger != null;
    }

    // ─── Legacy right-side grip zone ──────────────────────────────────────────

    private void OnFingerDown(Finger finger)
    {
        if (!enableRightSideGripZone || gripFinger != null) return;
        if (finger.screenPosition.x < Screen.width * gripZoneStartX) return;
        if (IsPointerOverUI(finger.screenPosition)) return; // Buttons handle themselves

        gripFinger = finger;
        ApplyWallRunHeld();
    }

    private void OnFingerMove(Finger finger)
    {
        if (finger != gripFinger) return;

        // Sliding left or onto a button releases the grip.
        if (finger.screenPosition.x < Screen.width * (gripZoneStartX - 0.05f) || IsPointerOverUI(finger.screenPosition))
        {
            gripFinger = null;
            ApplyWallRunHeld();
        }
    }

    private void OnFingerUp(Finger finger)
    {
        if (finger != gripFinger) return;
        gripFinger = null;
        ApplyWallRunHeld();
    }

    /// <summary>Allocation-free check (cached event data and result list).</summary>
    private bool IsPointerOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return false;

        if (cachedPointerData == null || cachedEventSystem != eventSystem)
        {
            cachedPointerData = new PointerEventData(eventSystem);
            cachedEventSystem = eventSystem;
        }

        cachedPointerData.Reset();
        cachedPointerData.position = screenPosition;
        raycastResults.Clear();
        eventSystem.RaycastAll(cachedPointerData, raycastResults);
        return raycastResults.Count > 0;
    }

    // ─── Cleanup ──────────────────────────────────────────────────────────────

    /// <summary>Clears everything a lost touch could leave stuck (pause, focus loss, end panels).</summary>
    private void ResetTransientInput()
    {
        runButtonHeld = false;
        runToggledOn = false;
        CancelRunGrace();
        climbButtonHeld = false;
        gripFinger = null;
        ApplyWallRunHeld();
    }

    private void ReleaseAllInputs()
    {
        if (states == null) return;

        climbButtonHeld = false;
        states.wallRunHeld = false;
        states.crouchHeld  = false;
        states.moveInput   = Vector2.zero;
        states.SetJumpReleased();
    }
}
