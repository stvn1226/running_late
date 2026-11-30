using UnityEngine;
using UnityEngine.UI;

namespace UI.Platform
{
    /// <summary>
    /// Thumb-zone layout for the mobile HUD (landscape), tweakable from the Inspector.
    ///
    /// Each control group is pinned to its bottom corner of the safe area. Inside a group the two
    /// buttons sit on a diagonal that follows the thumb's arc: the "outer" button low and close to
    /// the screen edge (resting thumb position), the "inner" button higher and further in.
    /// Positions are button CENTERS measured from the bottom corner, inward, in CanvasScaler
    /// reference units (1920x1080, match 0.5) and mirrored for the right side.
    ///
    /// Also keeps the progress bar between the two groups, places the Pause button, and hides the
    /// Run button when PlayerConfig.mobileRunningMode is Automatic (3-button A/B layout).
    /// </summary>
    public class MobileHUDLayoutController : MonoBehaviour
    {
        [Header("Control Groups (bottom-left / bottom-right)")]
        [SerializeField] private RectTransform leftControlsGroup;
        [SerializeField] private RectTransform rightControlsGroup;

        [Header("Button Assignment")]
        [SerializeField] private MobileActionButton.ButtonAction leftOuterAction  = MobileActionButton.ButtonAction.Climb;
        [SerializeField] private MobileActionButton.ButtonAction leftInnerAction  = MobileActionButton.ButtonAction.Slide;
        [SerializeField] private MobileActionButton.ButtonAction rightOuterAction = MobileActionButton.ButtonAction.Jump;
        [SerializeField] private MobileActionButton.ButtonAction rightInnerAction = MobileActionButton.ButtonAction.Run;

        [Header("Thumb Zone (reference units, from the bottom corner, inward)")]
        [Tooltip("Button diameter. 170 ≈ 1.2 cm on a 6.7\" phone. Keep ≥ 150.")]
        [Range(120f, 240f)]
        [SerializeField] private float buttonSize = 170f;

        [Tooltip("Center of the button under the resting thumb: low and near the edge.")]
        [SerializeField] private Vector2 outerButtonCenter = new Vector2(150f, 140f);

        [Tooltip("Center of the second button: higher and further in, along the thumb arc.")]
        [SerializeField] private Vector2 innerButtonCenter = new Vector2(350f, 245f);

        [Tooltip("Scales both groups from their corner (sizes and distances).")]
        [Range(0.6f, 1.5f)]
        [SerializeField] private float controlsScale = 1f;

        [Tooltip("Button opacity so obstacles entering from the right edge stay visible. Touch is unaffected.")]
        [Range(0.3f, 1f)]
        [SerializeField] private float controlsAlpha = 0.8f;

        [Header("Progress Bar")]
        [Tooltip("Progress + ProgressOverlay are inset so they never sit under the thumbs. Auto-found by name when empty.")]
        [SerializeField] private RectTransform[] progressBars;
        [Tooltip("Extra gap between the inner buttons and the bar ends.")]
        [Range(0f, 200f)]
        [SerializeField] private float progressBarGap = 40f;

        [Header("Pause Button")]
        [Tooltip("Defaults to a child named 'PauseButton' when empty.")]
        [SerializeField] private RectTransform pauseButton;
        [Tooltip("Top-left: away from both thumb zones and from the top-center Timer.")]
        [SerializeField] private Vector2 pauseAnchor = new Vector2(0f, 1f);
        [SerializeField] private Vector2 pauseOffset = new Vector2(75f, -75f);
        [Range(60f, 140f)]
        [SerializeField] private float pauseSize = 90f;

        [Header("Running Mode")]
        [Tooltip("Hide the Run button when the player's config uses RunningMode.Automatic.")]
        [SerializeField] private bool hideRunButtonInAutomatic = true;

        private void OnEnable()  => SpawnManager.OnPlayerSpawned += OnPlayerSpawned;
        private void OnDisable() => SpawnManager.OnPlayerSpawned -= OnPlayerSpawned;

        private void Start()
        {
            ApplyLayout();
            ApplyAlpha(leftControlsGroup);
            ApplyAlpha(rightControlsGroup);

            GameObject existing = SpawnManager.Instance != null ? SpawnManager.Instance.GetCurrentPlayer() : null;
            if (existing != null) OnPlayerSpawned(existing);
        }

        private void OnValidate() => ApplyLayout();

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

        [ContextMenu("Apply Layout")]
        public void ApplyLayout()
        {
            LayoutGroup(leftControlsGroup,  isRight: false, leftOuterAction,  leftInnerAction);
            LayoutGroup(rightControlsGroup, isRight: true,  rightOuterAction, rightInnerAction);
            LayoutProgressBars();
            LayoutPauseButton();
        }

        // ─── Groups ───────────────────────────────────────────────────────────

        private void LayoutGroup(RectTransform group, bool isRight,
                                 MobileActionButton.ButtonAction outerAction,
                                 MobileActionButton.ButtonAction innerAction)
        {
            if (group == null) return;

            // Explicit positions replace the old horizontal row.
            var row = group.GetComponent<HorizontalLayoutGroup>();
            if (row != null) row.enabled = false;

            Vector2 corner = new Vector2(isRight ? 1f : 0f, 0f);
            group.anchorMin = corner;
            group.anchorMax = corner;
            group.pivot = corner;
            group.anchoredPosition = Vector2.zero;
            group.sizeDelta = GroupExtent();
            group.localScale = new Vector3(controlsScale, controlsScale, 1f);

            PlaceButton(FindActionRoot(group, outerAction), outerButtonCenter, isRight, corner);
            PlaceButton(FindActionRoot(group, innerAction), innerButtonCenter, isRight, corner);
        }

        private void PlaceButton(RectTransform button, Vector2 center, bool isRight, Vector2 corner)
        {
            if (button == null) return;

            button.anchorMin = corner;
            button.anchorMax = corner;
            button.pivot = new Vector2(0.5f, 0.5f);
            button.sizeDelta = new Vector2(buttonSize, buttonSize);
            button.anchoredPosition = new Vector2(isRight ? -center.x : center.x, center.y);
        }

        private Vector2 GroupExtent()
        {
            float half = buttonSize * 0.5f;
            return new Vector2(Mathf.Max(outerButtonCenter.x, innerButtonCenter.x) + half,
                               Mathf.Max(outerButtonCenter.y, innerButtonCenter.y) + half);
        }

        // ─── Progress bar / Pause ─────────────────────────────────────────────

        private void LayoutProgressBars()
        {
            if (progressBars == null || progressBars.Length == 0)
            {
                var bar = transform.Find("Progress") as RectTransform;
                var overlay = transform.Find("ProgressOverlay") as RectTransform;
                if (bar == null && overlay == null) return;
                progressBars = new[] { bar, overlay };
            }

            // Bars end where the inner buttons' footprint ends (scaled), plus a gap.
            float inset = (Mathf.Max(outerButtonCenter.x, innerButtonCenter.x) + buttonSize * 0.5f) * controlsScale
                          + progressBarGap;

            for (int i = 0; i < progressBars.Length; i++)
            {
                RectTransform bar = progressBars[i];
                if (bar == null) continue;
                bar.offsetMin = new Vector2(inset, bar.offsetMin.y);
                bar.offsetMax = new Vector2(-inset, bar.offsetMax.y);
            }
        }

        private void LayoutPauseButton()
        {
            if (pauseButton == null) pauseButton = transform.Find("PauseButton") as RectTransform;
            if (pauseButton == null) return;

            pauseButton.anchorMin = pauseAnchor;
            pauseButton.anchorMax = pauseAnchor;
            pauseButton.pivot = new Vector2(0.5f, 0.5f);
            pauseButton.anchoredPosition = pauseOffset;
            pauseButton.sizeDelta = new Vector2(pauseSize, pauseSize);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────

        // Runtime only: AddComponent is not allowed from OnValidate.
        private void ApplyAlpha(RectTransform group)
        {
            if (group == null) return;
            var canvasGroup = group.GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = group.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = controlsAlpha;
        }

        private static void SetActionVisible(RectTransform group, MobileActionButton.ButtonAction action, bool visible)
        {
            RectTransform root = FindActionRoot(group, action);
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        /// <summary>Direct child of the group that owns the MobileActionButton for this action (inactive included).</summary>
        private static RectTransform FindActionRoot(RectTransform group, MobileActionButton.ButtonAction action)
        {
            if (group == null) return null;

            // Called on Start/OnValidate/spawn only, never per frame.
            var buttons = group.GetComponentsInChildren<MobileActionButton>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].Action != action) continue;

                Transform t = buttons[i].transform;
                while (t.parent != null && t.parent != group) t = t.parent;
                return t.parent == group ? t as RectTransform : null;
            }
            return null;
        }
    }
}
