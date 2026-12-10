using UnityEngine;

internal sealed class DashCooldownIcon
{
    const int Size = 64;
    const int Steps = 180;
    readonly Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
    readonly Color32[] ready = new Color32[Size * Size];
    readonly Color32[] cooling = new Color32[Size * Size];
    readonly Color32[] pixels = new Color32[Size * Size];
    readonly int[] sectors = new int[Size * Size];
    int lastStep = -1;

    public enum Symbol { Dash, Wave, Thrust, Rise, Fall, Flurry, Renewal, Counter }
    public DashCooldownIcon(Symbol symbol = Symbol.Dash)
    {
        texture.wrapMode = TextureWrapMode.Clamp;
        Color background = new Color(.09f, .14f, .15f, .94f);
        Color accent = new Color(.64f, 1f, .87f);
        if (symbol == Symbol.Wave) accent = new Color(.35f,.94f,1f);
        if (symbol == Symbol.Thrust) accent = new Color(1f,.78f,.40f);
        if (symbol == Symbol.Rise) accent = new Color(.8f,.68f,1f);
        if (symbol == Symbol.Fall) accent = new Color(1f,.54f,.33f);
        if (symbol == Symbol.Flurry) accent = new Color(.12f,.88f,1f);
        if (symbol == Symbol.Renewal) accent = new Color(.52f,1f,.50f);
        if (symbol == Symbol.Counter) accent = new Color(1f,.76f,.19f);
        Color dim = new Color(.51f, .53f, .54f);
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int i = y * Size + x;
            Vector2 p = new Vector2(x + .5f, y + .5f);
            float edge = Mathf.Min(p.x, Size - p.x, p.y, Size - p.y);
            float glyph;
            if (symbol == Symbol.Wave)
            {
                float outer = 20f - Vector2.Distance(p, new Vector2(32,34));
                float inner = Vector2.Distance(p, new Vector2(26,41)) - 18f;
                glyph = Mathf.Clamp01(Mathf.Min(outer, inner));
            }
            else if (symbol == Symbol.Thrust)
            {
                Vector2 local = p - new Vector2(32,34);
                float along = (local.x + local.y) * .7071f;
                float across = Mathf.Abs(local.x - local.y) * .7071f;
                float blade = Mathf.Min(Mathf.Min(4.3f, (23-along)*.48f) - across, along+10);
                float guard = Mathf.Min(9-across, 2-Mathf.Abs(along+10));
                float grip = Mathf.Min(2-across, Mathf.Min(along+21,-10-along));
                glyph = Mathf.Clamp01(Mathf.Max(blade, guard, grip));
            }
            else if (symbol == Symbol.Rise || symbol == Symbol.Fall)
            {
                float along = symbol == Symbol.Rise ? p.y : Size-p.y;
                float across = Mathf.Abs(p.x-32);
                float point = Mathf.Min(12-across, Mathf.Min(along-34,50-along-across));
                float shaft = Mathf.Min(3-across,Mathf.Min(along-17,35-along));
                float guard = Mathf.Min(10-across,2-Mathf.Abs(along-20));
                glyph = Mathf.Clamp01(Mathf.Max(point,shaft,guard));
            }
            else if (symbol == Symbol.Counter)
            {
                Vector2 d = p - new Vector2(32,34);
                float shield = Mathf.Max(Mathf.Abs(d.x)-13, Mathf.Max(d.y-14,-d.y+.65f*Mathf.Abs(d.x)-18));
                float cut = Mathf.Min(2.5f-Mathf.Abs(d.y-.75f*d.x), 21-Mathf.Abs(d.x));
                glyph = Mathf.Clamp01(Mathf.Max(1.8f-Mathf.Abs(shield),cut));
            }
            else if (symbol == Symbol.Flurry)
            {
                float band = p.y - .38f * (p.x - 32f) + .009f * (p.x - 32f) * (p.x - 32f);
                glyph = band < 18 || band > 47 ? 0 : Mathf.Clamp01(Mathf.Min(20 - Mathf.Abs(p.x - 32),
                    2f - Mathf.Abs(Mathf.Repeat(band - 16, 8) - 4)));
            }
            else if (symbol == Symbol.Renewal)
            {
                Vector2 d = p - new Vector2(32,32);
                glyph = Mathf.Clamp01(Mathf.Min(18 - Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)),
                    5 - Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.y))));
            }
            else glyph = Mathf.Max(Chevron(p, 16), Chevron(p, 32));
            float ink = Mathf.Max(Mathf.Clamp01(3f - edge), glyph);
            ready[i] = Color.Lerp(background, accent, ink);
            cooling[i] = Color.Lerp(new Color(.18f,.18f,.18f,.94f), dim, ink);
            float degrees = Mathf.Atan2(p.x - Size/2, p.y - Size/2) * Mathf.Rad2Deg;
            sectors[i] = Mathf.FloorToInt(Mathf.Repeat(degrees, 360f) * Steps / 360f);
        }
    }

    static float Chevron(Vector2 p, float left)
    {
        Vector2 arm = new Vector2(14, 17);
        Vector2 offset = new Vector2(p.x - left, 17 - Mathf.Abs(p.y - 32));
        float t = Mathf.Clamp01(Vector2.Dot(offset, arm) / arm.sqrMagnitude);
        return Mathf.Clamp01(3f - (offset - arm * t).magnitude);
    }

    public void Draw(Rect bounds, float progress)
    {
        int step = Mathf.FloorToInt(Mathf.Clamp01(progress) * Steps);
        if (step != lastStep)
        {
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = sectors[i] < step ? ready[i] : cooling[i];
            texture.SetPixels32(pixels);
            texture.Apply(false);
            lastStep = step;
        }
        GUI.DrawTexture(bounds, texture);
    }

    public void Release() => Object.Destroy(texture);
}
