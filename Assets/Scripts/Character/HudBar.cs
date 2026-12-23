using UnityEngine;

// Thin GTA V style status bars stacked in the top-right corner: no border or numbers, just the
// fill over a dark, translucent version of its own colour. Sized for 1080p and scaled to the screen.
public static class HudBar
{
    const float RefHeight = 1080f, Width = 260f, Height = 8f, Margin = 24f, Gap = 4f;

    static Texture2D _white;

    // Space under the given number of bars, in screen pixels, for extra HUD lines like ammo.
    public static Rect Below(int rows, float height)
    {
        float scale = Screen.height / RefHeight;
        return new Rect(Screen.width - (Width + Margin) * scale, (Margin + rows * (Height + Gap) + 2f) * scale,
            Width * scale, height * scale);
    }

    // trailing: a lighter strip showing a recently lost amount draining down to fraction.
    public static void Draw(int row, float fraction, float trailing, Color fill)
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }

        float scale = Screen.height / RefHeight;
        var bar = new Rect(Screen.width - (Width + Margin) * scale, (Margin + row * (Height + Gap)) * scale,
            Width * scale, Height * scale);

        Fill(bar, new Color(fill.r * 0.3f, fill.g * 0.3f, fill.b * 0.3f, 0.65f));
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(Mathf.Max(trailing, fraction)), bar.height),
            new Color(1f, 1f, 1f, 0.45f));
        Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fraction), bar.height), fill);
    }

    static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }
}
