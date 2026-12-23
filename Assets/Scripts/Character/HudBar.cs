using UnityEngine;

// Draws the stacked status bars in the top-right corner.
public static class HudBar
{
    const float Width = 240f, Margin = 20f, Gap = 6f, Border = 2f;

    static Texture2D _white;
    static GUIStyle _label;

    // Row 0 is the top bar; each row sits under the previous one.
    public static Rect Row(int row, float height)
    {
        const float rowHeight = 22f;
        return new Rect(Screen.width - Width - Margin, Margin + row * (rowHeight + Gap), Width, height);
    }

    // trailing: a lighter strip showing a recently lost amount draining down to fraction.
    public static void Draw(Rect outer, float fraction, float trailing, Color fill, string label)
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }
        _label ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = Mathf.RoundToInt(outer.height * 0.6f),
            normal = { textColor = Color.white },
        };

        var inner = new Rect(outer.x + Border, outer.y + Border, outer.width - Border * 2f, outer.height - Border * 2f);
        Fill(outer, new Color(0f, 0f, 0f, 0.7f));
        Fill(new Rect(inner.x, inner.y, inner.width * Mathf.Max(trailing, fraction), inner.height),
            new Color(1f, 0.85f, 0.6f, 0.8f));
        Fill(new Rect(inner.x, inner.y, inner.width * fraction, inner.height), fill);
        if (!string.IsNullOrEmpty(label))
        {
            _label.fontSize = Mathf.RoundToInt(outer.height * 0.6f);
            GUI.Label(outer, label, _label);
        }
    }

    static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }
}
