using UnityEngine;
using UnityEngine.UI;

namespace UI.Platform
{
    /// <summary>
    /// Inspector-driven helper for playtesting mobile control ergonomics without touching code:
    /// thumb-group elevation/margin/scale/spacing, Pause button placement, and Run button
    /// visibility per PlayerConfig.mobileRunningMode (Automatic = 3-button layout).
    ///
    /// Lives on SafeAreaRoot, so every offset is already inside Screen.safeArea and expressed in
    /// CanvasScaler reference-resolution units (1920x1080, match 0.5).
    /// </summary>
    public class MobileHUDLayoutController : MonoBehaviour
    {
        [Header("Control Containers")]
        [SerializeField] private RectTransform leftControlsGroup;
        [SerializeField] private RectTransform rightControlsGroup;

        [Header("Ergonomics (Reference Resolution Units)")]
        [Tooltip("Bottom-left anchored. Y keeps the buttons above the progress bar, in the lower-middle thumb arc.")]
        [SerializeField] private Vector2 leftGroupOffset = new Vector2(90f, 320f);
        [Tooltip("Bottom-right anchored (use negative X).")]
        [SerializeField] private Vector2 rightGroupOffset = new Vector2(-90f, 320f);

        [Range(0.5f, 1.5f)]
        [SerializeField] private float controlsScale = 1f;

        [Tooltip("Gap between the two buttons of each group (HorizontalLayoutGroup.spacing). Larger = fewer accidental presses.")]
        [Range(0f, 120f)]
        [SerializeField] private float buttonSpacing = 36f;

        [Header("Pause Button")]
        [Tooltip("Defaults to a child named 'PauseButton' when empty.")]
        [SerializeField] private RectTransform pauseButton;
        [Tooltip("Top-left by default: away from both thumb zones and from the top-center Timer.")]
        [SerializeField] private Vector2 pauseAnchor = new Vector2(0f, 1f);
        [SerializeField] private Vector2 pauseOffset = new Vector2(70f, -70f);
        [Range(48f, 140f)]
        [SerializeField] private float pauseSize = 72f;

        [Header("Running Mode")]
        [Tooltip("Hide the Run button when the player's config uses RunningMode.Automatic (A/B layout comparison).")]
        [SerializeField] private bool hideRunButtonInAutomatic = true;

        private GameObject runButtonRoot;
        private bool runButtonSearched;

        private void OnEnable()
        {
            SpawnManager.OnPlayerSpawned += OnPlayerSpawned;
        }

        private void OnDisable()
        {
            SpawnManager.OnPlayerSpawned -= OnPlayerSpawned;
        }

        private void Start()
        {
            ApplyLayout();

            GameObject existing = SpawnManager.Instance != null ? SpawnManager.Instance.GetCurrentPlayer() : null;
            if (existing != null) OnPlayerSpawned(existing);
        }

        private void OnValidate()
        {
            ApplyLayout();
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
            GameObject runRoot = FindRunButtonRoot();
            if (runRoot == null) return;

            bool show = !(hideRunButtonInAutomatic && mode == RunningMode.Automatic);
            if (runRoot.activeSelf != show) runRoot.SetActive(show);
        }

        [ContextMenu("Apply Layout")]
        public void ApplyLayout()
        {
            Vector3 scale = new Vector3(controlsScale, controlsScale, 1f);

            ApplyGroup(leftControlsGroup, leftGroupOffset, scale);
            ApplyGroup(rightControlsGroup, rightGroupOffset, scale);

            if (pauseButton == null)
            {
                Transform found = transform.Find("PauseButton");
                if (found != null) pauseButton = found as RectTransform;
            }

            if (pauseButton != null)
            {
                pauseButton.anchorMin = pauseAnchor;
                pauseButton.anchorMax = pauseAnchor;
                pauseButton.pivot = new Vector2(0.5f, 0.5f);
                pauseButton.anchoredPosition = pauseOffset;
                pauseButton.sizeDelta = new Vector2(pauseSize, pauseSize);
            }
        }

        private void ApplyGroup(RectTransform group, Vector2 offset, Vector3 scale)
        {
            if (group == null) return;

            group.anchoredPosition = offset;
            group.localScale = scale;

            var layout = group.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) layout.spacing = buttonSpacing;
        }

        /// <summary>Top-level child of a control group that owns the Run MobileActionButton.</summary>
        private GameObject FindRunButtonRoot()
        {
            if (runButtonSearched) return runButtonRoot;
            runButtonSearched = true;

            runButtonRoot = FindActionRoot(rightControlsGroup, MobileActionButton.ButtonAction.Run)
                            ?? FindActionRoot(leftControlsGroup, MobileActionButton.ButtonAction.Run);
            return runButtonRoot;
        }

        private static GameObject FindActionRoot(RectTransform group, MobileActionButton.ButtonAction action)
        {
            if (group == null) return null;

            // One-time search (not per frame).
            var buttons = group.GetComponentsInChildren<MobileActionButton>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].Action != action) continue;

                Transform t = buttons[i].transform;
                while (t.parent != null && t.parent != group) t = t.parent;
                return t.parent == group ? t.gameObject : null;
            }
            return null;
        }
    }
}
