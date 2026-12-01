using UnityEngine;

namespace UI.Platform
{
    /// <summary>
    /// Runtime-only tweaks for the mobile HUD. It does NOT move anything: button, group, Pause and
    /// progress-bar positions are authored in the scene RectTransforms (move them in the editor).
    ///
    /// - Hides the Run button when PlayerConfig.mobileRunningMode is Automatic (3-button A/B layout).
    /// - Applies an opacity to the control groups so obstacles behind them stay visible.
    /// </summary>
    public class MobileHUDLayoutController : MonoBehaviour
    {
        [Header("Control Groups")]
        [SerializeField] private RectTransform leftControlsGroup;
        [SerializeField] private RectTransform rightControlsGroup;

        [Tooltip("Button opacity so obstacles behind the buttons stay visible. Touch is unaffected.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float controlsAlpha = 0.8f;

        [Header("Running Mode")]
        [Tooltip("Hide the Run button when the player's config uses RunningMode.Automatic.")]
        [SerializeField] private bool hideRunButtonInAutomatic = true;

        private void OnEnable()  => SpawnManager.OnPlayerSpawned += OnPlayerSpawned;
        private void OnDisable() => SpawnManager.OnPlayerSpawned -= OnPlayerSpawned;

        private void Start()
        {
            ApplyAlpha(leftControlsGroup);
            ApplyAlpha(rightControlsGroup);

            GameObject existing = SpawnManager.Instance != null ? SpawnManager.Instance.GetCurrentPlayer() : null;
            if (existing != null) OnPlayerSpawned(existing);
        }

        private void OnPlayerSpawned(GameObject player)
        {
            if (player == null) return;
            var controller = player.GetComponent<PlayerControllerModular>();
            if (controller != null) ApplyRunningMode(controller.MobileRunningMode);
        }

        /// <summary>Shows/hides the Run button. Called on spawn; call again after changing the mode at runtime.</summary>
        public void ApplyRunningMode(RunningMode mode)
        {
            bool show = !(hideRunButtonInAutomatic && mode == RunningMode.Automatic);
            SetActionVisible(rightControlsGroup, MobileActionButton.ButtonAction.Run, show);
            SetActionVisible(leftControlsGroup,  MobileActionButton.ButtonAction.Run, show);
        }

        private void ApplyAlpha(RectTransform group)
        {
            if (group == null) return;
            var canvasGroup = group.GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = group.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = controlsAlpha;
        }

        private static void SetActionVisible(RectTransform group, MobileActionButton.ButtonAction action, bool visible)
        {
            if (group == null) return;

            // One-time search on spawn, never per frame.
            var buttons = group.GetComponentsInChildren<MobileActionButton>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].Action != action) continue;

                // Hide the button root (direct child of the group).
                Transform t = buttons[i].transform;
                while (t.parent != null && t.parent != group) t = t.parent;
                if (t.parent == group && t.gameObject.activeSelf != visible) t.gameObject.SetActive(visible);
                return;
            }
        }
    }
}
