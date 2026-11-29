using UnityEngine;

public class ExpressionManager : MonoBehaviour
{
    public static ExpressionManager Instance { get; private set; }

    [SerializeField] private ExpressionsController expressionsController;

    [Header("Visibility")]
    [Tooltip("Toggle character portrait visibility for playtesting without removing expression systems.")]
    [SerializeField] private bool showPortrait = false;
    [Tooltip("Root GameObject of the portrait UI (e.g. PlayerExpression). Falls back to expressionsController if unset.")]
    [SerializeField] private GameObject portraitRoot;

    public bool IsPortraitVisible => showPortrait;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ApplyPortraitVisibility();
    }

    private void OnValidate()
    {
        // SetActive inside OnValidate in edit mode logs "SendMessage cannot be called during OnValidate";
        // live toggling is only needed while playtesting.
        if (Application.isPlaying) ApplyPortraitVisibility();
    }

    public void SetPortraitVisible(bool visible)
    {
        showPortrait = visible;
        ApplyPortraitVisibility();
    }

    private void ApplyPortraitVisibility()
    {
        GameObject target = portraitRoot != null
            ? portraitRoot
            : (expressionsController != null ? expressionsController.gameObject : null);

        if (target != null && target.activeSelf != showPortrait)
        {
            target.SetActive(showPortrait);
        }
    }

    public void SwitchExpression(int expressionNumber)
    {
        if (!showPortrait || expressionsController == null) return;
        expressionsController.SwitchImageByNumber(expressionNumber - 1); // Subtract 1 to convert from 1-based to 0-based index
    }
}
