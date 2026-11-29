using UnityEngine;
using UnityEngine.UI;

public class ExpressionsController : MonoBehaviour
{
    private RawImage rawImage;
    public Texture[] expressions;

    private void Awake()
    {
        rawImage = GetComponent<RawImage>();
    }

    // Lazy lookup: the portrait can start inactive (mobile default) and be enabled later,
    // so a switch request may arrive before Awake ran.
    private bool TryGetImage()
    {
        if (rawImage == null) rawImage = GetComponent<RawImage>();
        return rawImage != null;
    }

    public void SwitchImage(Texture newTexture)
    {
        if (TryGetImage()) rawImage.texture = newTexture;
    }

    public void SwitchImageByNumber(int textureNumber)
    {
        if (expressions == null || textureNumber < 0 || textureNumber >= expressions.Length) return;
        if (TryGetImage()) rawImage.texture = expressions[textureNumber];
    }
}
