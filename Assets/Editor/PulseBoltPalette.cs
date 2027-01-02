using UnityEditor;
using UnityEngine;

// Apply the boss gun palette on import, keeping the source pixel mask and sprite GUID.
internal sealed class PulseBoltPalette : AssetPostprocessor
{
    private const string Bolt = "Assets/Sprites/Resources/HeartCombat/PulseBolt.png";

    private void OnPostprocessTexture(Texture2D texture)
    {
        if (assetPath != Bolt) return;

        Color32[] pixels = texture.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 pixel = pixels[i];
            if (pixel.a == 0) continue;
            if (pixel.r == 116 && pixel.g == 255 && pixel.b == 249)
                pixels[i] = new Color32(255, 86, 173, pixel.a);
            else if (pixel.r == 51 && pixel.g == 128 && pixel.b == 203)
                pixels[i] = new Color32(198, 25, 112, pixel.a);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
    }
}
