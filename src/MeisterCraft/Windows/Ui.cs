using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using MeisterCraft.Data;

namespace MeisterCraft.Windows;

/// <summary>Frame-rate independent animation values, keyed by string.</summary>
internal static class Anim
{
    private static readonly Dictionary<string, float> Values = new();

    public static bool Enabled { get; set; } = true;

    public static float Time => (float)ImGui.GetTime();

    private static float Dt => Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.1f);

    /// <summary>Moves the value for <paramref name="key"/> smoothly towards <paramref name="target"/> (exponential easing).</summary>
    public static float To(string key, float target, float speed = 10f, float? start = null)
    {
        if (!Values.TryGetValue(key, out var v))
            v = start ?? target;
        if (!Enabled)
            v = target;
        else
        {
            v += (target - v) * (1f - MathF.Exp(-speed * Dt));
            if (MathF.Abs(target - v) < 0.0005f)
                v = target;
        }
        Values[key] = v;
        return v;
    }

    public static void Set(string key, float value) => Values[key] = value;

    public static float Get(string key, float fallback = 0f) => Values.GetValueOrDefault(key, fallback);

    /// <summary>0..1..0 wave with the given period in seconds (constant 1 without animations).</summary>
    public static float Pulse(float period) => Enabled ? 0.5f + 0.5f * MathF.Sin(Time * MathF.Tau / period) : 1f;

    /// <summary>Counts down a "flash" (e.g. after a finished craft): 1 right after <see cref="Trigger"/>, then fades to 0.</summary>
    public static float Flash(string key, float duration = 0.8f)
    {
        var v = Values.GetValueOrDefault(key);
        if (v <= 0)
            return 0;
        v = Math.Max(0, v - Dt / duration);
        Values[key] = v;
        return Enabled ? v : 0;
    }

    public static void Trigger(string key) => Values[key] = 1f;
}

/// <summary>Custom drawn, animated widgets in a common style.</summary>
internal static class Ui
{
    public static readonly (Func<string> Name, Vector4 Color)[] Accents =
    [
        (() => Loc.Gold, new Vector4(0.96f, 0.76f, 0.32f, 1f)),
        (() => Loc.Azure, new Vector4(0.36f, 0.66f, 1.00f, 1f)),
        (() => Loc.Emerald, new Vector4(0.32f, 0.86f, 0.58f, 1f)),
        (() => Loc.Violet, new Vector4(0.71f, 0.52f, 1.00f, 1f)),
        (() => Loc.Rose, new Vector4(1.00f, 0.52f, 0.66f, 1f)),
    ];

    public static Vector4 Accent { get; set; } = Accents[0].Color;
    public static readonly Vector4 Good = new(0.42f, 0.88f, 0.52f, 1f);
    public static readonly Vector4 Warn = new(1f, 0.78f, 0.30f, 1f);
    public static readonly Vector4 Bad = new(1f, 0.42f, 0.42f, 1f);
    public static readonly Vector4 Muted = new(0.62f, 0.62f, 0.66f, 1f);
    public static readonly Vector4 ProgressBlue = new(0.36f, 0.62f, 1f, 1f);
    public static readonly Vector4 QualityGold = new(0.98f, 0.80f, 0.35f, 1f);

    public static float S(float v) => v * ImGuiHelpers.GlobalScale;

    public static uint Col(Vector4 c, float alpha = 1f) => ImGui.ColorConvertFloat4ToU32(c with { W = c.W * alpha });

    public static Vector4 Lerp(Vector4 a, Vector4 b, float t) => Vector4.Lerp(a, b, Math.Clamp(t, 0, 1));

    public static Vector4 Brighten(Vector4 c, float amount) => new(Math.Min(1, c.X + amount), Math.Min(1, c.Y + amount), Math.Min(1, c.Z + amount), c.W);

    private static Vector2 TextSize(string text) => ImGui.CalcTextSize(text, false, -1f);

    // ------------------------------------------------------------------ text and icons

    public static void Icon(FontAwesomeIcon icon, Vector4 color)
    {
        using (Svc.PluginInterface.UiBuilder.IconFontHandle.Push())
            ImGui.TextColored(color, icon.ToIconString());
    }

    public static Vector2 IconSize(FontAwesomeIcon icon)
    {
        using (Svc.PluginInterface.UiBuilder.IconFontHandle.Push())
            return TextSize(icon.ToIconString());
    }

    public static void DrawIcon(ImDrawListPtr dl, Vector2 pos, FontAwesomeIcon icon, uint color)
    {
        using (Svc.PluginInterface.UiBuilder.IconFontHandle.Push())
            dl.AddText(pos, color, icon.ToIconString());
    }

    public static void Heading(FontAwesomeIcon icon, string text)
    {
        Icon(icon, Accent);
        ImGui.SameLine();
        ImGui.TextUnformatted(text);
    }

    public static void Help(string text)
    {
        ImGui.SameLine();
        Icon(FontAwesomeIcon.InfoCircle, Muted);
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(S(380));
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }

    // ------------------------------------------------------------------ cards

    private static readonly Stack<(Vector2 Start, float Width, string Key)> Cards = new();

    /// <summary>Starts a rounded card with a title; content follows until <see cref="EndCard"/>.</summary>
    public static void BeginCard(string key, FontAwesomeIcon icon, string title, string? subtitle = null)
    {
        var dl = ImGui.GetWindowDrawList();
        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        Cards.Push((start, width, key));
        ImGui.SetCursorScreenPos(start + new Vector2(S(12), S(10)));
        ImGui.BeginGroup();
        Heading(icon, title);
        if (subtitle != null)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - S(24));
            ImGui.TextColored(Muted, subtitle);
            ImGui.PopTextWrapPos();
        }
        ImGui.Dummy(new Vector2(width - S(24), S(2)));
    }

    public static void EndCard()
    {
        ImGui.EndGroup();
        var (start, width, key) = Cards.Pop();
        var end = new Vector2(start.X + width, ImGui.GetItemRectMax().Y + S(10));
        var dl = ImGui.GetWindowDrawList();
        dl.ChannelsSetCurrent(0);
        var hover = Anim.To($"card.{key}", ImGui.IsMouseHoveringRect(start, end) ? 1f : 0f, 8f);
        var bg = ImGui.GetStyle().Colors[(int)ImGuiCol.FrameBg];
        dl.AddRectFilled(start, end, Col(Lerp(bg with { W = 0.55f }, Brighten(bg, 0.04f) with { W = 0.75f }, hover)), S(8));
        dl.AddRect(start, end, Col(Lerp(new Vector4(1, 1, 1, 0.06f), Accent with { W = 0.45f }, hover)), S(8), ImDrawFlags.None, S(1));
        // accent strip on the left
        dl.AddRectFilled(start + new Vector2(0, S(8)), new Vector2(start.X + S(3), end.Y - S(8)), Col(Accent, 0.35f + 0.5f * hover), S(2));
        dl.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(start.X, end.Y));
        ImGui.Dummy(new Vector2(width, S(8)));
    }

    // ------------------------------------------------------------------ inputs

    /// <summary>Animated on/off switch with a label; the whole row is clickable.</summary>
    public static bool Switch(string label, ref bool value, string? help = null)
    {
        var h = ImGui.GetFrameHeight() * 0.85f;
        var w = h * 1.9f;
        var pos = ImGui.GetCursorScreenPos();
        var textSize = TextSize(label.Split("##")[0]);
        var rowW = w + S(8) + textSize.X;
        var clicked = ImGui.InvisibleButton($"##sw{label}", new Vector2(rowW, Math.Max(h, textSize.Y)), ImGuiButtonFlags.None);
        if (clicked)
            value = !value;
        var hovered = ImGui.IsItemHovered();
        var t = Anim.To($"sw.{label}", value ? 1f : 0f, 14f);
        var hv = Anim.To($"swh.{label}", hovered ? 1f : 0f, 12f);
        var dl = ImGui.GetWindowDrawList();
        var y = pos.Y + (Math.Max(h, textSize.Y) - h) / 2;
        var off = new Vector4(0.30f, 0.30f, 0.34f, 1f);
        var track = Lerp(off, Accent, t);
        dl.AddRectFilled(new Vector2(pos.X, y), new Vector2(pos.X + w, y + h), Col(Brighten(track, 0.06f * hv)), h / 2);
        var r = h / 2 - S(2.5f);
        var cx = pos.X + h / 2 + t * (w - h);
        dl.AddCircleFilled(new Vector2(cx, y + h / 2 + S(1)), r, Col(new Vector4(0, 0, 0, 0.25f)));
        dl.AddCircleFilled(new Vector2(cx, y + h / 2), r * (1 + 0.08f * hv), Col(new Vector4(1, 1, 1, 1)));
        dl.AddText(new Vector2(pos.X + w + S(8), pos.Y + (Math.Max(h, textSize.Y) - textSize.Y) / 2), ImGui.GetColorU32(ImGuiCol.Text), label.Split("##")[0]);
        if (help != null)
            Help(help);
        return clicked;
    }

    /// <summary>
    /// Segmented control with a sliding highlight. Returns true when the selection changed. Every option keeps room for
    /// its text: equal segments when the longest text fits, otherwise each segment as wide as its text plus an even
    /// share of the rest; if even that does not fit into <paramref name="width"/>, the control grows.
    /// </summary>
    public static bool Segmented(string id, string[] options, ref int index, float width = 0)
    {
        var h = ImGui.GetFrameHeight();
        var n = options.Length;
        var pad = S(14);
        var natural = options.Select(o => TextSize(o).X + pad * 2).ToArray();
        width = Math.Max(width, natural.Sum());
        var widths = natural.Max() * n <= width
            ? Enumerable.Repeat(width / n, n).ToArray()
            : natural.Select(w => w + (width - natural.Sum()) / n).ToArray();
        var xs = new float[n];
        for (var i = 1; i < n; i++)
            xs[i] = xs[i - 1] + widths[i - 1];

        var pos = ImGui.GetCursorScreenPos();
        var dl = ImGui.GetWindowDrawList();
        var changed = false;
        dl.AddRectFilled(pos, pos + new Vector2(width, h), ImGui.GetColorU32(ImGuiCol.FrameBg), h / 2);
        var sel = Math.Clamp(index, 0, n - 1);
        var x = Anim.To($"seg.{id}", xs[sel], 14f);
        var w = Anim.To($"segw.{id}", widths[sel], 14f);
        dl.AddRectFilled(pos + new Vector2(x + S(2), S(2)), pos + new Vector2(x + w - S(2), h - S(2)), Col(Accent, 0.85f), (h - S(4)) / 2);
        for (var i = 0; i < n; i++)
        {
            ImGui.SetCursorScreenPos(pos + new Vector2(xs[i], 0));
            if (ImGui.InvisibleButton($"##seg{id}{i}", new Vector2(widths[i], h), ImGuiButtonFlags.None) && index != i)
            {
                index = i;
                changed = true;
            }
            var hv = Anim.To($"segh.{id}.{i}", ImGui.IsItemHovered() ? 1f : 0f, 12f);
            var ts = TextSize(options[i]);
            var selected = MathF.Abs(x - xs[i]) < widths[i] / 2;
            var col = selected ? new Vector4(0.08f, 0.08f, 0.1f, 1f) : Lerp(Muted, new Vector4(1, 1, 1, 1), hv);
            dl.AddText(pos + new Vector2(xs[i] + (widths[i] - ts.X) / 2, (h - ts.Y) / 2), Col(col), options[i]);
        }
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }

    /// <summary>
    /// Slider in the MeisterCraft look: label and value on a line of their own, a slim track with a round knob below.
    /// Drag the knob or click on the track. Takes the width of the card it is in (at most a comfortable maximum) and
    /// keeps the card's inner margin on the right. <paramref name="format"/>: printf-like, "%d" = value, "%%" = "%".
    /// </summary>
    public static bool Slider(string label, ref int value, int min, int max, string format)
    {
        var text = label.Split("##")[0];
        var pos = ImGui.GetCursorScreenPos();
        var right = Cards.TryPeek(out var card) ? card.Start.X + card.Width - S(12) : pos.X + ImGui.GetContentRegionAvail().X;
        var width = Math.Min(Math.Max(S(140), right - pos.X), S(460));
        var lineH = ImGui.GetTextLineHeight();
        var knobR = S(7);
        var areaH = S(20);
        var trackY = pos.Y + lineH + S(6);
        var trackMinX = pos.X + knobR;
        var trackMaxX = pos.X + width - knobR;
        var range = Math.Max(1, max - min);

        // interaction first, so label and knob show the new value in the same frame
        ImGui.SetCursorScreenPos(new Vector2(pos.X, trackY));
        ImGui.InvisibleButton($"##sl{label}", new Vector2(width, areaH), ImGuiButtonFlags.None);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var changed = false;
        if (active)
        {
            var f = Math.Clamp((ImGui.GetIO().MousePos.X - trackMinX) / Math.Max(1f, trackMaxX - trackMinX), 0f, 1f);
            var v = Math.Clamp(min + (int)MathF.Round(f * range), min, max);
            if (v != value)
            {
                value = v;
                changed = true;
            }
        }
        if (hovered || active)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var dl = ImGui.GetWindowDrawList();
        // line 1: label on the left, value as a chip on the right (on the left when there is no label)
        var valueText = format.Replace("%d", value.ToString()).Replace("%%", "%");
        var valueSize = TextSize(valueText);
        var chipPad = new Vector2(S(8), S(1));
        var chipMin = text.Length > 0 ? new Vector2(pos.X + width - valueSize.X - chipPad.X * 2, pos.Y - chipPad.Y) : new Vector2(pos.X, pos.Y - chipPad.Y);
        var chipMax = chipMin + valueSize + chipPad * 2;
        if (text.Length > 0)
        {
            dl.PushClipRect(pos, new Vector2(chipMin.X - S(8), pos.Y + lineH), true);
            dl.AddText(pos, ImGui.GetColorU32(ImGuiCol.Text), text);
            dl.PopClipRect();
        }
        dl.AddRectFilled(chipMin, chipMax, Col(Accent, 0.14f), (chipMax.Y - chipMin.Y) / 2);
        dl.AddText(chipMin + chipPad, Col(Accent), valueText);

        // line 2: track, filled part and knob
        var t = (float)(value - min) / range;
        if (active)
            Anim.Set($"sl.{label}", t); // follow the mouse exactly while dragging
        var ft = Anim.To($"sl.{label}", t, 16f);
        var hv = Anim.To($"slh.{label}", hovered || active ? 1f : 0f, 12f);
        var cy = trackY + areaH / 2;
        var th = S(3);
        dl.AddRectFilled(new Vector2(trackMinX, cy - th), new Vector2(trackMaxX, cy + th), ImGui.GetColorU32(ImGuiCol.FrameBg), th);
        var kx = trackMinX + (trackMaxX - trackMinX) * ft;
        if (kx > trackMinX + 0.5f)
            dl.AddRectFilled(new Vector2(trackMinX, cy - th), new Vector2(kx, cy + th), Col(Brighten(Accent, 0.05f * hv), 0.9f), th);
        var kc = new Vector2(kx, cy);
        if (hv > 0.01f)
            dl.AddCircleFilled(kc, knobR + S(5) * hv, Col(Accent, 0.18f * hv), 24);
        dl.AddCircleFilled(kc + new Vector2(0, S(1)), knobR, Col(new Vector4(0, 0, 0, 0.3f)), 24);
        dl.AddCircleFilled(kc, knobR * (active ? 1.08f : 1f), Col(new Vector4(1, 1, 1, 1)), 24);
        dl.AddCircleFilled(kc, knobR * 0.42f, Col(Accent), 16);
        return changed;
    }

    /// <summary>Button with an animated glow on hover.</summary>
    public static bool Button(string label, Vector4? color = null, float width = 0, FontAwesomeIcon? icon = null)
    {
        var c = color ?? Accent;
        var text = label.Split("##")[0];
        var iconW = icon is { } ic ? IconSize(ic).X + S(6) : 0;
        var size = new Vector2(width > 0 ? width : TextSize(text).X + iconW + S(24), ImGui.GetFrameHeight() + S(4));
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##btn{label}", size, ImGuiButtonFlags.None);
        var hv = Anim.To($"btn.{label}", ImGui.IsItemHovered() ? 1f : 0f, 12f);
        var active = ImGui.IsItemActive();
        var dl = ImGui.GetWindowDrawList();
        var r = size.Y / 2;
        if (hv > 0.01f)
            dl.AddRectFilled(pos - new Vector2(S(3), S(3)) * hv, pos + size + new Vector2(S(3), S(3)) * hv, Col(c, 0.18f * hv), r + S(3));
        dl.AddRectFilled(pos, pos + size, Col(active ? Brighten(c, 0.1f) : c, 0.75f + 0.25f * hv), r);
        var ink = new Vector4(0.07f, 0.07f, 0.09f, 1f);
        var textPos = pos + new Vector2((size.X - TextSize(text).X - iconW) / 2, (size.Y - TextSize(text).Y) / 2);
        if (icon is { } i2)
        {
            DrawIcon(dl, textPos, i2, Col(ink));
            textPos.X += iconW;
        }
        dl.AddText(textPos, Col(ink), text);
        return clicked;
    }

    // ------------------------------------------------------------------ progress

    /// <summary>Animated progress bar: smooth fill, gradient, moving shine while <paramref name="active"/>.</summary>
    public static void Bar(string id, float fraction, Vector2 size, Vector4 color, string overlay, bool active = false, float flash = 0)
    {
        fraction = Math.Clamp(float.IsFinite(fraction) ? fraction : 0, 0, 1);
        var pos = ImGui.GetCursorScreenPos();
        if (size.X <= 0)
            size.X = ImGui.GetContentRegionAvail().X;
        var f = Anim.To($"bar.{id}", fraction, 6f, 0f);
        var dl = ImGui.GetWindowDrawList();
        var r = size.Y / 2;
        dl.AddRectFilled(pos, pos + size, Col(new Vector4(0.12f, 0.12f, 0.15f, 0.9f)), r);
        var fillW = Math.Max(size.Y, size.X * f);
        if (f > 0.001f)
        {
            var end = pos + new Vector2(fillW, size.Y);
            dl.AddRectFilled(pos, end, Col(color), r);
            // gradient: lighter top half
            dl.AddRectFilled(pos, new Vector2(end.X, pos.Y + size.Y / 2), Col(new Vector4(1, 1, 1, 0.12f)), r, ImDrawFlags.RoundCornersTop);
            if (active && Anim.Enabled)
            {
                var shineW = S(60);
                var t = (Anim.Time * 0.6f) % 1.4f - 0.2f;
                var x = pos.X + t * fillW;
                dl.PushClipRect(pos, end, true);
                dl.AddRectFilledMultiColor(new Vector2(x - shineW, pos.Y), new Vector2(x, end.Y),
                    Col(new Vector4(1, 1, 1, 0f)), Col(new Vector4(1, 1, 1, 0.22f)), Col(new Vector4(1, 1, 1, 0.22f)), Col(new Vector4(1, 1, 1, 0f)));
                dl.AddRectFilledMultiColor(new Vector2(x, pos.Y), new Vector2(x + shineW, end.Y),
                    Col(new Vector4(1, 1, 1, 0.22f)), Col(new Vector4(1, 1, 1, 0f)), Col(new Vector4(1, 1, 1, 0f)), Col(new Vector4(1, 1, 1, 0.22f)));
                dl.PopClipRect();
            }
        }
        if (flash > 0)
            dl.AddRect(pos - new Vector2(S(2), S(2)), pos + size + new Vector2(S(2), S(2)), Col(color, flash), r + S(2), ImDrawFlags.None, S(2));
        if (overlay.Length > 0)
            BarText(dl, pos, size, f > 0.001f ? pos.X + fillW : pos.X, color, overlay);
        ImGui.Dummy(size);
    }

    /// <summary>
    /// Centred text on a bar: over the filled part in a colour that contrasts with the fill (dark on the bright bar
    /// colours), over the empty track white with a dark outline. The two halves meet exactly at the fill edge.
    /// </summary>
    public static void BarText(ImDrawListPtr dl, Vector2 min, Vector2 size, float fillRight, Vector4 fill, string text)
    {
        var ts = TextSize(text);
        var tp = new Vector2(MathF.Round(min.X + (size.X - ts.X) / 2), MathF.Round(min.Y + (size.Y - ts.Y) / 2));
        var max = min + size;
        var split = Math.Clamp(fillRight, min.X, max.X);
        var white = Col(new Vector4(1, 1, 1, 1));
        var outline = Col(new Vector4(0, 0, 0, 0.85f));
        if (split < max.X)
        {
            dl.PushClipRect(new Vector2(split, min.Y), max, true);
            OutlinedText(dl, tp, white, outline, text);
            dl.PopClipRect();
        }
        if (split > min.X)
        {
            dl.PushClipRect(min, new Vector2(split, max.Y), true);
            if (Luminance(fill) > 0.19f)
                dl.AddText(tp, Col(new Vector4(0.05f, 0.05f, 0.08f, 1f)), text);
            else
                OutlinedText(dl, tp, white, outline, text);
            dl.PopClipRect();
        }
    }

    /// <summary>Text with a thin outline all around (readable on any background).</summary>
    public static void OutlinedText(ImDrawListPtr dl, Vector2 pos, uint color, uint outline, string text)
    {
        var o = Math.Max(1f, MathF.Round(S(1)));
        dl.AddText(pos + new Vector2(-o, 0), outline, text);
        dl.AddText(pos + new Vector2(o, 0), outline, text);
        dl.AddText(pos + new Vector2(0, -o), outline, text);
        dl.AddText(pos + new Vector2(0, o), outline, text);
        dl.AddText(pos, color, text);
    }

    /// <summary>Relative luminance (WCAG) of a colour; above about 0.19 dark text contrasts better than white.</summary>
    public static float Luminance(Vector4 c)
    {
        static float Lin(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * Lin(c.X) + 0.7152f * Lin(c.Y) + 0.0722f * Lin(c.Z);
    }

    /// <summary>Circular gauge with a value in the middle.</summary>
    public static void Ring(string id, float fraction, float radius, Vector4 color, string center, string? caption = null)
    {
        fraction = Math.Clamp(float.IsFinite(fraction) ? fraction : 0, 0, 1);
        var f = Anim.To($"ring.{id}", fraction, 6f, 0f);
        var pos = ImGui.GetCursorScreenPos();
        var captionSize = caption != null ? TextSize(caption) : Vector2.Zero;
        var w = Math.Max(radius * 2, captionSize.X);
        var c = pos + new Vector2(w / 2, radius);
        var dl = ImGui.GetWindowDrawList();
        var thick = Math.Max(S(3), radius * 0.18f);
        dl.AddCircle(c, radius - thick / 2, Col(new Vector4(0.2f, 0.2f, 0.24f, 1f)), 48, thick);
        if (f > 0.001f)
        {
            dl.PathClear();
            dl.PathArcTo(c, radius - thick / 2, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * f, 48);
            dl.PathStroke(Col(color), ImDrawFlags.None, thick);
        }
        var ts = TextSize(center);
        dl.AddText(c - ts / 2, ImGui.GetColorU32(ImGuiCol.Text), center);
        if (caption != null)
            dl.AddText(new Vector2(pos.X + (w - captionSize.X) / 2, pos.Y + radius * 2 + S(3)), Col(Muted), caption);
        ImGui.Dummy(new Vector2(w, radius * 2 + (caption != null ? captionSize.Y + S(3) : 0)));
    }

    /// <summary>Small rounded label.</summary>
    public static void Chip(string text, Vector4 color, bool pulse = false)
    {
        var ts = TextSize(text);
        var pad = new Vector2(S(8), S(2));
        var pos = ImGui.GetCursorScreenPos();
        var size = ts + pad * 2;
        var dl = ImGui.GetWindowDrawList();
        var a = pulse ? 0.25f + 0.25f * Anim.Pulse(1.6f) : 0.25f;
        dl.AddRectFilled(pos, pos + size, Col(color, a), size.Y / 2);
        dl.AddRect(pos, pos + size, Col(color, 0.7f), size.Y / 2, ImDrawFlags.None, S(1));
        dl.AddText(pos + pad, Col(Brighten(color, 0.15f)), text);
        ImGui.Dummy(size);
    }

    /// <summary>Pulsing status dot.</summary>
    public static void Dot(Vector4 color, bool pulse)
    {
        var h = ImGui.GetTextLineHeight();
        var pos = ImGui.GetCursorScreenPos();
        var c = pos + new Vector2(h / 2, h / 2);
        var dl = ImGui.GetWindowDrawList();
        if (pulse && Anim.Enabled)
        {
            var p = (Anim.Time % 1.6f) / 1.6f;
            dl.AddCircleFilled(c, h * 0.25f + h * 0.35f * p, Col(color, 0.45f * (1 - p)));
        }
        dl.AddCircleFilled(c, h * 0.25f, Col(color));
        ImGui.Dummy(new Vector2(h, h));
    }

    /// <summary>Rotating arc ("busy" indicator).</summary>
    public static void Spinner(float radius, Vector4 color)
    {
        var pos = ImGui.GetCursorScreenPos();
        var c = pos + new Vector2(radius, radius);
        var dl = ImGui.GetWindowDrawList();
        var t = Anim.Enabled ? Anim.Time * 5f : 0f;
        var thick = Math.Max(S(2), radius * 0.22f);
        dl.AddCircle(c, radius - thick / 2, Col(color, 0.18f), 32, thick);
        dl.PathClear();
        dl.PathArcTo(c, radius - thick / 2, t, t + MathF.PI * (0.6f + 0.5f * Anim.Pulse(1.3f)), 24);
        dl.PathStroke(Col(color), ImDrawFlags.None, thick);
        ImGui.Dummy(new Vector2(radius * 2, radius * 2));
    }

    /// <summary>Game icon of an item.</summary>
    public static void ItemIcon(uint itemId, float size, bool hq = false)
    {
        var icon = GameData.ItemIcon(itemId);
        if (icon == 0)
        {
            ImGui.Dummy(new Vector2(size, size));
            return;
        }
        var wrap = Svc.Textures.GetFromGameIcon(new GameIconLookup(icon, hq, true, null)).GetWrapOrEmpty();
        ImGui.Image(wrap.Handle, new Vector2(size, size));
    }

    public static string Duration(TimeSpan t) =>
        t.TotalHours >= 1 ? string.Format(Loc.HMin, (int)t.TotalHours, t.Minutes) : t.TotalMinutes >= 1 ? string.Format(Loc.MinS, t.Minutes, t.Seconds) : string.Format(Loc.S, t.Seconds);

    /// <summary>Game icon by icon id (actions, items), with a rounded frame.</summary>
    public static void GameIcon(uint icon, float size, Vector4? frame = null)
    {
        var pos = ImGui.GetCursorScreenPos();
        if (icon == 0)
        {
            ImGui.Dummy(new Vector2(size, size));
            return;
        }
        var wrap = Svc.Textures.GetFromGameIcon(new GameIconLookup(icon, false, true, null)).GetWrapOrEmpty();
        ImGui.GetWindowDrawList().AddImageRounded(wrap.Handle, pos, pos + new Vector2(size, size), Vector2.Zero, Vector2.One,
            Col(new Vector4(1, 1, 1, 1)), size * 0.18f);
        if (frame is { } f)
            ImGui.GetWindowDrawList().AddRect(pos, pos + new Vector2(size, size), Col(f), size * 0.18f, ImDrawFlags.None, S(1.5f));
        ImGui.Dummy(new Vector2(size, size));
    }

    /// <summary>Small stat tile: icon, big value, caption.</summary>
    public static void Tile(string id, FontAwesomeIcon icon, string value, string caption, Vector4 color, float width)
    {
        var pos = ImGui.GetCursorScreenPos();
        var h = ImGui.GetTextLineHeight() * 2 + S(16);
        var size = new Vector2(width, h);
        ImGui.InvisibleButton($"##tile{id}", size, ImGuiButtonFlags.None);
        var hv = Anim.To($"tile.{id}", ImGui.IsItemHovered() ? 1f : 0f, 10f);
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, pos + size, Col(Lerp(Theme.SurfaceRaised, Brighten(Theme.SurfaceRaised, 0.04f), hv)), S(10));
        dl.AddRectFilled(pos, new Vector2(pos.X + size.X, pos.Y + S(3)), Col(color, 0.65f + 0.35f * hv), S(10), ImDrawFlags.RoundCornersTop);
        var iconSize = IconSize(icon);
        DrawIcon(dl, pos + new Vector2(S(10), S(9)), icon, Col(color, 0.9f));
        dl.AddText(pos + new Vector2(S(16) + iconSize.X, S(8)), ImGui.GetColorU32(ImGuiCol.Text), value);
        dl.AddText(pos + new Vector2(S(10), S(10) + ImGui.GetTextLineHeight()), Col(Muted), caption);
    }

    /// <summary>Round icon-only button with a hover glow.</summary>
    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip, Vector4? color = null, float size = 0)
    {
        var c = color ?? Accent;
        if (size <= 0)
            size = ImGui.GetFrameHeight();
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##ib{id}", new Vector2(size, size), ImGuiButtonFlags.None);
        var hovered = ImGui.IsItemHovered();
        var hv = Anim.To($"ib.{id}", hovered ? 1f : 0f, 12f);
        var dl = ImGui.GetWindowDrawList();
        var center = pos + new Vector2(size / 2, size / 2);
        dl.AddCircleFilled(center, size / 2, Col(c, 0.12f + 0.22f * hv));
        if (hv > 0.01f)
            dl.AddCircle(center, size / 2 + S(2) * hv, Col(c, 0.5f * hv), 32, S(1.5f));
        var isz = IconSize(icon);
        DrawIcon(dl, center - isz / 2, icon, Col(Lerp(c, new Vector4(1, 1, 1, 1), 0.3f * hv)));
        if (hovered && tooltip.Length > 0)
            ImGui.SetTooltip(tooltip);
        return clicked;
    }

    /// <summary>Search field with a magnifier icon. Returns true when the text changed.</summary>
    public static bool Search(string id, string hint, ref string text, float width)
    {
        var pos = ImGui.GetCursorScreenPos();
        var h = ImGui.GetFrameHeight() + S(4);
        var focused = Anim.Get($"search.{id}.focus");
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, pos + new Vector2(width, h), ImGui.GetColorU32(ImGuiCol.FrameBg), h / 2);
        dl.AddRect(pos, pos + new Vector2(width, h), Col(Lerp(new Vector4(1, 1, 1, 0.06f), Accent, focused)), h / 2, ImDrawFlags.None, S(1.2f));
        var isz = IconSize(FontAwesomeIcon.Search);
        DrawIcon(dl, pos + new Vector2(S(12), (h - isz.Y) / 2), FontAwesomeIcon.Search, Col(Lerp(Muted, Accent, focused)));
        ImGui.SetCursorScreenPos(pos + new Vector2(S(18) + isz.X, S(2)));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, new Vector4(0, 0, 0, 0));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, new Vector4(0, 0, 0, 0));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, new Vector4(0, 0, 0, 0));
        ImGui.SetNextItemWidth(width - S(30) - isz.X);
        var changed = ImGui.InputTextWithHint($"##{id}", hint, ref text, 100);
        var active = ImGui.IsItemActive();
        ImGui.PopStyleColor(3);
        Anim.To($"search.{id}.focus", active ? 1f : 0f, 10f);
        ImGui.SetCursorScreenPos(pos);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }

    /// <summary>Muted section caption with a thin line.</summary>
    public static void Section(string text)
    {
        ImGui.Spacing();
        var pos = ImGui.GetCursorScreenPos();
        var ts = TextSize(text);
        ImGui.TextColored(Muted, text);
        var y = pos.Y + ts.Y / 2;
        var right = pos.X + ImGui.GetContentRegionAvail().X;
        if (right > pos.X + ts.X + S(12))
            ImGui.GetWindowDrawList().AddLine(new Vector2(pos.X + ts.X + S(10), y), new Vector2(right, y), Col(new Vector4(1, 1, 1, 0.07f)), S(1));
    }

    /// <summary>Small round count badge at <paramref name="pos"/> (centre).</summary>
    public static void Badge(ImDrawListPtr dl, Vector2 pos, string text, Vector4 color)
    {
        var ts = TextSize(text) * 0.85f;
        var r = Math.Max(ts.Y * 0.7f, ts.X / 2 + S(4));
        dl.AddRectFilled(pos - new Vector2(r, ts.Y * 0.7f), pos + new Vector2(r, ts.Y * 0.7f), Col(color), ts.Y);
        dl.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.85f, pos - ts / 2, Col(new Vector4(0.06f, 0.06f, 0.08f, 1)), text, 0);
    }

    /// <summary>Clickable list row with hover animation; content is drawn by the caller on top.</summary>
    public static bool Row(string id, float height, bool selected, out Vector2 min, out Vector2 max)
    {
        min = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        max = min + new Vector2(width, height);
        var clicked = ImGui.InvisibleButton($"##row{id}", new Vector2(width, height), ImGuiButtonFlags.None);
        var hv = Anim.To($"row.{id}", ImGui.IsItemHovered() ? 1f : 0f, 12f);
        var sel = Anim.To($"rowsel.{id}", selected ? 1f : 0f, 12f);
        var dl = ImGui.GetWindowDrawList();
        if (hv + sel > 0.01f)
            dl.AddRectFilled(min, max, Col(Accent, 0.06f * hv + 0.14f * sel), S(8));
        if (sel > 0.01f)
            dl.AddRectFilled(min + new Vector2(0, S(5)), new Vector2(min.X + S(3), max.Y - S(5)), Col(Accent, sel), S(2));
        return clicked;
    }

    /// <summary>Text with a soft shadow (for text drawn on coloured backgrounds).</summary>
    public static void ShadowText(ImDrawListPtr dl, Vector2 pos, uint color, string text, float alpha = 0.6f)
    {
        dl.AddText(pos + new Vector2(S(1), S(1)), Col(new Vector4(0, 0, 0, alpha)), text);
        dl.AddText(pos, color, text);
    }

    /// <summary>Fade/slide-in for page changes: call at the start of a page, then <see cref="EndPage"/>.</summary>
    public static void BeginPage(string key)
    {
        var a = Anim.To($"page.{key}", 1f, 9f, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, Math.Max(0.01f, a));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (1 - a) * S(24));
        ImGui.BeginGroup();
    }

    public static void EndPage()
    {
        ImGui.EndGroup();
        ImGui.PopStyleVar();
    }

    public static void ResetPage(string key) => Anim.Set($"page.{key}", 0f);
}
