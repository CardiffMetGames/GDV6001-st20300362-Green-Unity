using UnityEngine;

public class Noise
{
    public static Texture2D GetNoiseMap(int width, int height, float scale)
    {
        if (width <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(width), "Noise map width must be greater than zero.");
        }

        if (height <= 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(height), "Noise map height must be greater than zero.");
        }

        if (scale <= 0f)
        {
            throw new System.ArgumentOutOfRangeException(nameof(scale), "Noise scale must be greater than zero.");
        }

        Texture2D noiseMapTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Generated Noise Map",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float noiseValue = Mathf.PerlinNoise((float)x / width * scale, (float)y / height * scale);
                pixels[y * width + x] = new Color(noiseValue, noiseValue, noiseValue, 1f);
            }
        }

        noiseMapTexture.SetPixels(pixels);
        noiseMapTexture.Apply();
        return noiseMapTexture;
    }
}
