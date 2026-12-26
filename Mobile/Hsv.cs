using UnityEngine;

namespace AmongUsVeryBetter;

// Conversão de cor feita aqui, sem depender de funções que o jogo pode não ter
internal static class Hsv
{
    internal static Color ParaRgb(float h, float s, float v)
    {
        float Canal(float n)
        {
            float k = (n + h * 6f) % 6f;
            return v - v * s * Mathf.Clamp01(Mathf.Min(k, 4f - k));
        }
        return new Color(Canal(5f), Canal(3f), Canal(1f), 1f);
    }

    internal static void De(Color c, out float h, out float s, out float v)
    {
        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), d = max - min;
        v = max;
        s = max <= 0f ? 0f : d / max;
        h = 0f;
        if (d <= 0f) return;
        if (max == c.r) h = (c.g - c.b) / d;
        else if (max == c.g) h = 2f + (c.b - c.r) / d;
        else h = 4f + (c.r - c.g) / d;
        h = Mathf.Repeat(h / 6f, 1f);
    }
}
