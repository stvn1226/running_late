using UnityEngine;

namespace UI.Platform
{
    /// <summary>
    /// Optional Inspector-driven helper for rapid playtesting of mobile control ergonomics
    /// (vertical elevation, horizontal margin, and scale) without modifying code.
    /// </summary>
    public class MobileHUDLayoutController : MonoBehaviour
    {
        [Header("Control Containers")]
        [SerializeField] private RectTransform leftControlsGroup;
        [SerializeField] private RectTransform rightControlsGroup;

        [Header("Ergonomics (Reference Resolution Units)")]
        [SerializeField] private Vector2 leftGroupOffset = new Vector2(90f, 320f);
        [SerializeField] private Vector2 rightGroupOffset = new Vector2(-90f, 320f);

        [Range(0.5f, 1.5f)]
        [SerializeField] private float controlsScale = 1f;

        private void Start()
        {
            ApplyLayout();
        }

        private void OnValidate()
        {
            ApplyLayout();
        }

        [ContextMenu("Apply Layout")]
        public void ApplyLayout()
        {
            Vector3 scale = new Vector3(controlsScale, controlsScale, 1f);

            if (leftControlsGroup != null)
            {
                leftControlsGroup.anchoredPosition = leftGroupOffset;
                leftControlsGroup.localScale = scale;
            }

            if (rightControlsGroup != null)
            {
                rightControlsGroup.anchoredPosition = rightGroupOffset;
                rightControlsGroup.localScale = scale;
            }
        }
    }
}
