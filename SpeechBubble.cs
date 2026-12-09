using Godot;
using System;
using System.Collections.Generic;
using System.Text;

namespace CrossyRoadBase;

/// <summary>
/// A white speech bubble with a little tail that floats over someone's head (an NPC, a jeepney, or the player).
/// Use SpeechBubble.SayOn(someNode, "Tabi-tabi po!", 2f) from anywhere; long lines are wrapped and shrunk to fit.
/// </summary>
public partial class SpeechBubble : Node3D
{
    const float BasePixel = 0.006f;
    static ImageTexture bubbleTexture;
    static readonly int[] FontSizes = { 40, 32, 27, 22 };

    Sprite3D sprite;
    Label3D label;
    float baseY, lift, timer, time;

    /// <summary>Gets the bubble that belongs to this node, creating it the first time.</summary>
    public static SpeechBubble Attach(Node3D host, float height = 1.95f)
    {
        var existing = host.GetNodeOrNull<SpeechBubble>("SpeechBubble");
        if (existing != null) return existing;

        var bubble = new SpeechBubble { Name = "SpeechBubble", baseY = height, Position = new Vector3(0, height, 0), Visible = false };
        host.AddChild(bubble);
        return bubble;
    }

    public static void SayOn(Node3D host, string text, float seconds, float height = 1.95f)
    {
        if (host == null || !GodotObject.IsInstanceValid(host)) return;
        Attach(host, height).Say(text, seconds);
    }

    public override void _Ready() => EnsureBuilt();

    void EnsureBuilt()
    {
        if (sprite != null) return;

        sprite = new Sprite3D
        {
            Texture = GetTexture(),
            PixelSize = BasePixel,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            RenderPriority = 0
        };
        AddChild(sprite);

        label = new Label3D
        {
            FontSize = 40,
            PixelSize = BasePixel,
            OutlineSize = 0,
            Modulate = Colors.Black,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 1,
            Position = new Vector3(0, 0.18f, 0)
        };
        AddChild(label);
    }

    public void Say(string text, float seconds)
    {
        EnsureBuilt();
        Layout(text);
        Visible = true;
        timer = seconds;
    }

    public void HideNow()
    {
        timer = 0f;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;

        float dt = (float)delta;
        time += dt;
        timer -= dt;
        Position = new Vector3(0, baseY + lift + Mathf.Sin(time * 10f) * 0.04f, 0);   // little bob
        if (timer <= 0f) Visible = false;
    }

    // ---------- text layout: wrap lines and pick the biggest font that fits the bubble ----------

    void Layout(string text)
    {
        var lines = Wrap(text, 14);
        int fontSize = FontSizes[FontSizes.Length - 1];

        foreach (int size in FontSizes)
        {
            int maxChars = (int)(300f / (0.58f * size));
            var candidate = Wrap(text, maxChars);
            if (candidate.Count * size * 1.2f <= 96f || size == FontSizes[FontSizes.Length - 1])
            {
                lines = candidate;
                fontSize = size;
                break;
            }
        }

        label.Text = string.Join("\n", lines);
        label.FontSize = fontSize;

        // long sentences need a smaller font, so the whole bubble grows to keep the words readable
        float k = Mathf.Clamp(36f / fontSize, 1f, 1.6f);
        sprite.PixelSize = BasePixel * k;
        label.PixelSize = BasePixel * k;
        label.Position = new Vector3(0, 0.18f * k, 0);
        lift = 0.45f * (k - 1f);                      // raise it so the tail still points at the head
    }

    static List<string> Wrap(string text, int maxChars)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            var line = new StringBuilder();
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > maxChars)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
            }
            lines.Add(line.ToString());
        }
        return lines;
    }

    // ---------- the bubble picture, drawn once in code ----------

    static bool InRoundRect(float px, float py, float x0, float y0, float w, float h, float r)
    {
        float cx = Mathf.Clamp(px, x0 + r, x0 + w - r);
        float cy = Mathf.Clamp(py, y0 + r, y0 + h - r);
        float dx = px - cx, dy = py - cy;
        return dx * dx + dy * dy <= r * r;
    }

    static ImageTexture GetTexture()
    {
        if (bubbleTexture != null) return bubbleTexture;

        const int W = 320, H = 150, BodyH = 110, R = 30, B = 6;
        var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                bool outer = InRoundRect(px, py, 0, 0, W, BodyH, R);
                bool inner = InRoundRect(px, py, B, B, W - 2 * B, BodyH - 2 * B, R - B);
                float hw = 24f * (H - py) / (H - (BodyH - 8));                       // tail narrows to a point
                bool tailOuter = py >= BodyH - 8 && Math.Abs(px - W / 2f) <= hw;
                bool tailInner = py >= BodyH - B - 2 && Math.Abs(px - W / 2f) <= hw - 8f;

                Color c = (inner || tailInner) ? Colors.White
                        : (outer || tailOuter) ? Colors.Black
                        : new Color(0, 0, 0, 0);
                img.SetPixel(x, y, c);
            }
        bubbleTexture = ImageTexture.CreateFromImage(img);
        return bubbleTexture;
    }
}
