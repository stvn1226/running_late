using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Attach to any UI Button to drive a player action on mobile.
/// Auto-connects to the spawned player via SpawnManager.OnPlayerSpawned.
/// No EventTrigger, no manual inspector wiring to the player needed.
///
/// Usage:
///   1. Add this component to your Button GameObject.
///   2. Pick the Action in the Inspector dropdown.
///   3. Done.
/// </summary>
public class MobileActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum ButtonAction
    {
        Jump,
        Slide,
        Kick,
        Dive,
        DropDown,
        Climb,
        Run
    }

    [Tooltip("Which action this button triggers.")]
    [SerializeField] private ButtonAction action = ButtonAction.Jump;

    public static int ActiveButtonTouches = 0;
    private bool isPressed = false;
    private int pointersDown = 0; // Multitouch: two fingers on the same button release only when both lift

    public ButtonAction Action => action;

    private PlayerControllerModular _controller;

    private void OnEnable()
    {
        SpawnManager.OnPlayerSpawned += OnPlayerSpawned;

        // In case the player was already spawned before this button enabled
        if (SpawnManager.Instance != null)
        {
            GameObject existing = SpawnManager.Instance.GetCurrentPlayer();
            if (existing != null)
                RegisterController(existing);
        }

        if (_controller == null)
        {
            _controller = Object.FindFirstObjectByType<PlayerControllerModular>();
        }
    }

    private void OnDisable()
    {
        SpawnManager.OnPlayerSpawned -= OnPlayerSpawned;
        ReleaseButton();
        _controller = null;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            ReleaseButton();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            ReleaseButton();
        }
    }

    private void OnPlayerSpawned(GameObject player) => RegisterController(player);

    private void RegisterController(GameObject player)
    {
        _controller = player.GetComponent<PlayerControllerModular>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pointersDown++;
        if (isPressed) return; // Already held by another finger; don't re-trigger the action

        isPressed = true;
        ActiveButtonTouches++;

        if (_controller == null)
        {
            _controller = Object.FindFirstObjectByType<PlayerControllerModular>();
        }

        if (_controller == null) return;

        switch (action)
        {
            case ButtonAction.Jump:     _controller.OnJumpButtonDown();     break;
            case ButtonAction.Slide:    _controller.OnSlideButtonDown();    break;
            case ButtonAction.Kick:     _controller.OnKickButton();         break;
            case ButtonAction.Dive:     _controller.OnDiveButton();         break;
            case ButtonAction.DropDown: _controller.OnDropDownButtonDown(); break;
            case ButtonAction.Climb:    _controller.OnClimbButtonDown();    break;
            case ButtonAction.Run:      _controller.OnRunButtonDown();      break;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pointersDown = Mathf.Max(0, pointersDown - 1);
        if (pointersDown == 0) ReleaseButton();
    }

    private void ReleaseButton()
    {
        pointersDown = 0;
        if (!isPressed) return;

        isPressed = false;
        ActiveButtonTouches = Mathf.Max(0, ActiveButtonTouches - 1);

        if (_controller == null) return;

        switch (action)
        {
            case ButtonAction.Jump:     _controller.OnJumpButtonUp();     break;
            case ButtonAction.Slide:    _controller.OnSlideButtonUp();    break;
            case ButtonAction.DropDown: _controller.OnDropDownButtonUp(); break;
            case ButtonAction.Climb:    _controller.OnClimbButtonUp();    break;
            case ButtonAction.Run:      _controller.OnRunButtonUp();      break;
            // Kick and Dive are fire-and-forget, no release needed
        }
    }
}
