using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;

namespace MeisterCraft.Windows;

/// <summary>What the banner shows on its right side.</summary>
internal readonly record struct BannerInfo(
    string Status,
    Vector4 StatusColor,
    bool Busy,
    float Progress,
    bool ShowProgress,
    string? Stats,
    string? Calculating,
    int CraftsDone);

/// <summary>
/// Animated header of the main window, flush with the window edges right under the title bar: night sky with drifting
/// stars, flowing aurora bands, a forge (anvil with a glowing workpiece and a hammer striking it, faster while crafting),
/// a shimmering title, live status and a spark burst after every finished craft. Can be collapsed.
/// </summary>
internal sealed class Banner : IDisposable
{
    private readonly IFontHandle _titleFont;
    private readonly (float X, float Y, float Size, float Speed, float Phase, bool Big)[] _stars;
    private readonly List<(Vector2 Pos, Vector2 Vel, float Life, float MaxLife, float Size)> _sparks = new();
    private readonly Random _rng = new(11);
    private int _lastCrafts = -1;
    private float _forgePhase = 0.3f; // 0..1 per hammer blow, the blow lands at 1
    private float _forgeFlash;        // 1 right after a blow, fades out

    public Banner()
    {
        _titleFont = Svc.PluginInterface.UiBuilder.FontAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Jupiter, 34f));
        var rng = new Random(5);
        _stars = Enumerable.Range(0, 80)
            .Select(_ => ((float)rng.NextDouble(), (float)rng.NextDouble(), 0.6f + (float)rng.NextDouble() * 1.4f,
                0.2f + (float)rng.NextDouble() * 0.8f, (float)(rng.NextDouble() * Math.Tau), rng.NextDouble() < 0.08))
            .ToArray();
    }

    public void Dispose() => _titleFont.Dispose();

    /// <summary>
    /// Draws the banner over the full window width (into the window padding, right under the title bar). Must be the
    /// first thing drawn in the window. Returns true when the status pill was clicked.
    /// </summary>
    public bool Draw(BannerInfo info, ref bool compact)
    {
        var s = Ui.S(1);
        var t = Anim.Enabled ? Anim.Time : 0f;
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.1f);
        var style = ImGui.GetStyle();
        var pad = style.WindowPadding;
        var cursor = ImGui.GetCursorScreenPos();
        var winPos = ImGui.GetWindowPos();
        var border = style.WindowBorderSize;
        var expand = Anim.To("banner.expand", compact ? 0f : 1f, 9f);
        var height = Ui.S(54) + Ui.S(62) * expand;
        var p0 = new Vector2(winPos.X + border, cursor.Y - pad.Y);
        var width = ImGui.GetWindowSize().X - border * 2;
        var p1 = p0 + new Vector2(width, height);
        var right = p1.X - pad.X; // inner right edge, in line with the content below
        var dl = ImGui.GetWindowDrawList();
        var accent = Ui.Accent;

        // the window clips its content to the inside of the padding: the banner reaches the edges
        dl.PushClipRect(p0, p1, false);

        // 1. sky gradient, slowly breathing towards the accent colour
        var breathe = 0.5f + 0.5f * MathF.Sin(t * 0.4f);
        var tl = Ui.Lerp(new Vector4(0.10f, 0.12f, 0.27f, 1f), accent, 0.10f + 0.08f * breathe);
        var tr = new Vector4(0.13f, 0.07f, 0.21f, 1f);
        var br = Ui.Lerp(new Vector4(0.05f, 0.05f, 0.12f, 1f), accent, 0.06f);
        var bl = new Vector4(0.04f, 0.05f, 0.11f, 1f);
        dl.AddRectFilledMultiColor(p0, p1, Ui.Col(tl), Ui.Col(tr), Ui.Col(br), Ui.Col(bl));

        // 2. drifting, twinkling stars
        foreach (var star in _stars)
        {
            var x = p0.X + Frac(star.X - t * 0.004f * star.Speed) * width;
            var y = p0.Y + star.Y * height;
            var twinkle = 0.25f + 0.6f * (0.5f + 0.5f * MathF.Sin(t * (1.2f + star.Speed * 2) + star.Phase));
            if (star.Big)
                Sparkle(dl, new Vector2(x, y), Ui.S(4.5f) * (0.7f + 0.3f * twinkle), new Vector4(1f, 0.95f, 0.85f, twinkle));
            else
                dl.AddCircleFilled(new Vector2(x, y), star.Size * s * 0.8f, Ui.Col(new Vector4(1, 1, 1, twinkle * 0.8f)), 8);
        }

        // 3. aurora bands flowing from right to left
        Aurora(dl, p0, width, height, t, 0.66f, Ui.S(9), 0.9f, 0.0f, 0.16f);
        Aurora(dl, p0, width, height, t, 0.76f, Ui.S(12), 0.6f, 2.1f, 0.11f);
        Aurora(dl, p0, width, height, t, 0.56f, Ui.S(7), 1.3f, 4.0f, 0.07f);

        // 4. the forge: anvil, glowing workpiece and a hammer striking it
        var u = height - Ui.S(18);
        var boxMin = new Vector2(p0.X + pad.X, p0.Y + (height - u) / 2);
        var sceneWidth = u * 1.4f;
        var pulse = 0.5f + 0.5f * MathF.Sin(t * 1.6f);
        var contact = DrawForge(dl, boxMin, u, dt, info.Busy, out var impact);
        if (impact)
            Strike(contact, u);

        // 5. a big burst after every finished craft
        if (info.CraftsDone != _lastCrafts)
        {
            if (_lastCrafts >= 0 && info.CraftsDone > _lastCrafts && Anim.Enabled)
                Burst(contact, u);
            _lastCrafts = info.CraftsDone;
        }
        UpdateSparks(dl, dt);

        // 6. title with a shimmer sweep, subtitle and stats
        var textX = boxMin.X + sceneWidth + Ui.S(12);
        var titleScale = 0.72f + 0.28f * expand;
        Vector2 titleSize;
        var titleY = p0.Y + Ui.S(8) + (height - Ui.S(54)) * 0.12f;
        using (_titleFont.Available ? _titleFont.Push() : null)
        {
            var font = ImGui.GetFont();
            var fontSize = ImGui.GetFontSize() * titleScale * (_titleFont.Available ? 1f : 1.6f);
            titleSize = ImGui.CalcTextSize("MeisterCraft", false, -1f) * (fontSize / ImGui.GetFontSize());
            var pos = new Vector2(textX, compact && expand < 0.5f ? p0.Y + (height - titleSize.Y) / 2 : titleY);
            dl.AddText(font, fontSize, pos + new Vector2(Ui.S(2), Ui.S(2)), Ui.Col(new Vector4(0, 0, 0, 0.55f)), "MeisterCraft", 0);
            dl.AddText(font, fontSize, pos, Ui.Col(Ui.Lerp(new Vector4(1f, 0.9f, 0.62f, 1f), accent, 0.45f)), "MeisterCraft", 0);
            // shimmer: a bright band moves across the title every few seconds
            var cycle = (t * 0.32f) % 1.6f;
            if (Anim.Enabled && cycle < 1f)
            {
                var bandX = pos.X - Ui.S(40) + cycle * (titleSize.X + Ui.S(80));
                dl.PushClipRect(new Vector2(bandX - Ui.S(18), pos.Y), new Vector2(bandX + Ui.S(18), pos.Y + titleSize.Y), true);
                dl.AddText(font, fontSize, pos, Ui.Col(new Vector4(1, 1, 1, 0.75f)), "MeisterCraft", 0);
                dl.PopClipRect();
            }
            Sparkle(dl, pos + new Vector2(titleSize.X + Ui.S(8), Ui.S(4)), Ui.S(5) * (0.7f + 0.3f * pulse), new Vector4(1f, 0.95f, 0.8f, 0.9f));
        }
        if (expand > 0.05f)
        {
            var a = Math.Clamp((expand - 0.3f) / 0.7f, 0, 1);
            var y = titleY + titleSize.Y + Ui.S(4);
            Ui.ShadowText(dl, new Vector2(textX, y), Ui.Col(new Vector4(0.9f, 0.91f, 0.96f, 0.85f * a)), "Exakter Crafting-Solver · 100 % Qualität · Cosmic Exploration", 0.5f * a);
            if (info.Stats != null)
                Ui.ShadowText(dl, new Vector2(textX, y + ImGui.GetTextLineHeight() + Ui.S(3)), Ui.Col(accent, 0.9f * a), info.Stats, 0.5f * a);
        }

        // 7. progress line along the bottom edge while crafting
        if (info.ShowProgress)
        {
            var f = Anim.To("banner.progress", Math.Clamp(info.Progress, 0, 1), 5f, 0f);
            var y = p1.Y - Ui.S(3);
            dl.AddRectFilled(new Vector2(p0.X, y), new Vector2(p1.X, p1.Y), Ui.Col(new Vector4(1, 1, 1, 0.08f)));
            var x = p0.X + width * f;
            dl.AddRectFilledMultiColor(new Vector2(p0.X, y), new Vector2(x, p1.Y), Ui.Col(accent, 0.4f), Ui.Col(accent), Ui.Col(accent), Ui.Col(accent, 0.4f));
            dl.AddCircleFilled(new Vector2(x, y + Ui.S(1.5f)), Ui.S(5), Ui.Col(accent, 0.35f + 0.3f * pulse), 16);
        }

        dl.PopClipRect();

        // 8. lower edge: a fine accent line and a soft shadow that fades into the window
        dl.PushClipRect(new Vector2(p0.X, p1.Y - Ui.S(1)), new Vector2(p1.X, p1.Y + Ui.S(10)), false);
        dl.AddLine(new Vector2(p0.X, p1.Y - 0.5f), new Vector2(p1.X, p1.Y - 0.5f), Ui.Col(accent, 0.35f), Ui.S(1));
        var shadow = Ui.Col(new Vector4(0, 0, 0, 0.30f));
        var clear = Ui.Col(new Vector4(0, 0, 0, 0));
        dl.AddRectFilledMultiColor(new Vector2(p0.X, p1.Y), new Vector2(p1.X, p1.Y + Ui.S(10)), shadow, shadow, clear, clear);
        dl.PopClipRect();

        // 9. status pill (click: progress window) and collapse button, right-aligned
        var clicked = false;
        var pillText = info.Status.Length > 46 ? info.Status[..46].TrimEnd() : info.Status;
        var pillSize = ImGui.CalcTextSize(pillText, false, -1f) + new Vector2(Ui.S(30), Ui.S(10));
        var toggleSize = Ui.S(24);
        var pillPos = new Vector2(right - toggleSize - Ui.S(10) - pillSize.X, p0.Y + (compact && expand < 0.5f ? (height - pillSize.Y) / 2 : Ui.S(10)));
        if (pillPos.X > textX + titleSize.X + Ui.S(30))
        {
            ImGui.SetCursorScreenPos(pillPos);
            clicked = ImGui.InvisibleButton("##bannerStatus", pillSize, ImGuiButtonFlags.None);
            var hv = Anim.To("banner.pill", ImGui.IsItemHovered() ? 1f : 0f, 12f);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Fortschrittsfenster öffnen");
            dl.AddRectFilled(pillPos, pillPos + pillSize, Ui.Col(new Vector4(0.03f, 0.03f, 0.07f, 0.55f + 0.2f * hv)), pillSize.Y / 2);
            dl.AddRect(pillPos, pillPos + pillSize, Ui.Col(info.StatusColor, 0.45f + 0.4f * hv), pillSize.Y / 2, ImDrawFlags.None, Ui.S(1));
            var dot = pillPos + new Vector2(Ui.S(13), pillSize.Y / 2);
            if (info.Busy && Anim.Enabled)
            {
                var ring = (t % 1.4f) / 1.4f;
                dl.AddCircleFilled(dot, Ui.S(4) + Ui.S(6) * ring, Ui.Col(info.StatusColor, 0.4f * (1 - ring)), 16);
            }
            dl.AddCircleFilled(dot, Ui.S(4), Ui.Col(info.StatusColor), 16);
            dl.AddText(pillPos + new Vector2(Ui.S(22), Ui.S(5)), Ui.Col(new Vector4(0.95f, 0.95f, 0.98f, 1)), pillText);

            if (info.Calculating != null && expand > 0.5f)
            {
                var calcPos = new Vector2(pillPos.X, pillPos.Y + pillSize.Y + Ui.S(8));
                var r = Ui.S(6);
                var c = calcPos + new Vector2(r + Ui.S(6), ImGui.GetTextLineHeight() / 2);
                dl.PathClear();
                dl.PathArcTo(c, r, t * 6, t * 6 + MathF.PI * 1.3f, 16);
                dl.PathStroke(Ui.Col(accent), ImDrawFlags.None, Ui.S(2));
                var calc = info.Calculating.Length > 40 ? info.Calculating[..40].TrimEnd() : info.Calculating;
                Ui.ShadowText(dl, calcPos + new Vector2(Ui.S(22), 0), Ui.Col(accent), calc);
            }
        }
        ImGui.SetCursorScreenPos(new Vector2(right - toggleSize, p0.Y + Ui.S(8)));
        if (Ui.IconButton("bannerToggle", compact ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronUp,
                compact ? "Banner vergrößern" : "Banner verkleinern", new Vector4(0.9f, 0.9f, 0.95f, 1f), toggleSize))
            compact = !compact;

        // reserve the space: the content below starts right under the banner
        ImGui.SetCursorScreenPos(cursor);
        ImGui.Dummy(new Vector2(right - cursor.X, p1.Y - cursor.Y));
        return clicked;
    }

    // ------------------------------------------------------------------ forge

    /// <summary>
    /// Draws anvil, workpiece and hammer into a box of height <paramref name="u"/> (width 1.4 u) and advances the
    /// hammer. Returns the point where the hammer hits the workpiece; <paramref name="impact"/> is true in the frame a
    /// blow lands.
    /// </summary>
    private Vector2 DrawForge(ImDrawListPtr dl, Vector2 boxMin, float u, float dt, bool busy, out bool impact)
    {
        impact = false;
        var accent = Ui.Accent;
        var cx = boxMin.X + 0.64f * u;
        var faceY = boxMin.Y + 0.67f * u;
        Vector2 V(float x, float y) => new(cx + x * u, faceY + y * u);

        // hammer motion: lift, short hold at the top, then a fast blow; faster while crafting
        if (Anim.Enabled)
        {
            _forgePhase += dt / (busy ? 1.15f : 2.3f);
            if (_forgePhase >= 1f)
            {
                _forgePhase -= MathF.Floor(_forgePhase);
                impact = true;
                _forgeFlash = 1f;
            }
        }
        _forgeFlash = Math.Max(0f, _forgeFlash - dt * 3.5f);
        var raise = Anim.Enabled ? HammerRaise(_forgePhase) : 0.5f;
        var flash = _forgeFlash;

        // soft glow behind the anvil
        var glowPulse = Anim.Enabled ? 0.5f + 0.5f * MathF.Sin(Anim.Time * 1.6f) : 0.5f;
        for (var i = 3; i >= 1; i--)
            dl.AddCircleFilled(V(0.05f, -0.05f), u * (0.30f + 0.09f * i), Ui.Col(accent, (0.04f + 0.03f * glowPulse) / i), 40);

        // anvil (all shapes clockwise for clean anti-aliasing)
        var body = Ui.Col(Ui.Lerp(new Vector4(0.15f, 0.17f, 0.24f, 1f), accent, 0.10f));
        var face = Ui.Col(Ui.Lerp(new Vector4(0.27f, 0.30f, 0.40f, 1f), accent, 0.10f));
        var edge = Ui.Col(new Vector4(0.82f, 0.86f, 1f, 0.55f));
        dl.AddQuadFilled(V(-0.10f, 0.24f), V(0.20f, 0.24f), V(0.36f, 0.34f), V(-0.26f, 0.34f), body);   // foot
        dl.AddQuadFilled(V(-0.18f, 0.10f), V(0.28f, 0.10f), V(0.17f, 0.25f), V(-0.07f, 0.25f), body);   // waist
        dl.AddTriangleFilled(V(-0.62f, 0.025f), V(-0.30f, 0f), V(-0.30f, 0.11f), face);                  // horn
        dl.AddRectFilled(V(-0.30f, 0f), V(0.42f, 0.11f), face, Ui.S(2));                                 // face
        dl.AddLine(V(-0.61f, 0.024f), V(-0.30f, 0.002f), edge, Ui.S(1));
        dl.AddLine(V(-0.30f, 0.002f), V(0.41f, 0.002f), edge, Ui.S(1));
        dl.AddLine(V(-0.26f, 0.335f), V(0.36f, 0.335f), Ui.Col(accent, 0.35f), Ui.S(1));

        // glowing workpiece; brighter right after a blow
        var heat = Ui.Lerp(new Vector4(1f, 0.42f, 0.10f, 1f), new Vector4(1f, 0.92f, 0.65f, 1f), 0.25f + 0.75f * flash);
        var ingotMin = V(0f, -0.045f);
        var ingotMax = V(0.15f, 0f);
        var ingotCenter = (ingotMin + ingotMax) / 2;
        dl.AddCircleFilled(ingotCenter, u * (0.14f + 0.06f * flash), Ui.Col(new Vector4(1f, 0.5f, 0.15f, 0.16f + 0.3f * flash)), 24);
        dl.AddRectFilled(ingotMin, ingotMax, Ui.Col(heat), Ui.S(1.5f));
        var contact = V(0.075f, -0.045f);

        // hammer: rotates around the hand; at rest the handle is level and the head stands on the workpiece
        const float length = 0.56f, halfLength = 0.11f, halfWidth = 0.065f;
        var pivot = V(0.075f + length, -0.045f - halfLength);
        var d = new Vector2(-MathF.Cos(raise), -MathF.Sin(raise)); // along the handle, towards the head
        var n = new Vector2(d.Y, -d.X);                             // across the head, towards its striking face
        var head = pivot + d * (length * u);
        var handleW = Math.Max(Ui.S(1.5f), u * 0.045f);
        dl.AddLine(pivot - d * (0.10f * u), head, Ui.Col(new Vector4(0.50f, 0.32f, 0.18f, 1f)), handleW);
        dl.AddLine(pivot - d * (0.10f * u) - n * (handleW * 0.25f), head - n * (handleW * 0.25f), Ui.Col(new Vector4(0.78f, 0.55f, 0.32f, 0.7f)), Math.Max(1f, handleW * 0.35f));
        var c1 = head - d * (halfWidth * u) - n * (halfLength * u);
        var c2 = head + d * (halfWidth * u) - n * (halfLength * u);
        var c3 = head + d * (halfWidth * u) + n * (halfLength * u);
        var c4 = head - d * (halfWidth * u) + n * (halfLength * u);
        dl.AddQuadFilled(c1, c4, c3, c2, Ui.Col(new Vector4(0.52f, 0.56f, 0.66f, 1f)));
        dl.AddLine(c1, c2, Ui.Col(new Vector4(0.9f, 0.93f, 1f, 0.7f)), Ui.S(1));                      // back face, lit
        dl.AddLine(c4, c3, Ui.Col(Ui.Lerp(new Vector4(0.3f, 0.32f, 0.4f, 1f), heat, flash)), Ui.S(1.5f)); // striking face

        // flash where the blow lands
        if (flash > 0.01f)
        {
            dl.AddCircleFilled(contact, u * (0.06f + 0.10f * (1 - flash)), Ui.Col(new Vector4(1f, 0.85f, 0.5f, 0.55f * flash)), 24);
            dl.AddCircleFilled(contact, u * 0.03f * flash, Ui.Col(new Vector4(1f, 1f, 0.9f, flash)), 12);
        }
        return contact;
    }

    /// <summary>Angle of the hammer (0 = on the workpiece) over one blow (phase 0..1, the blow lands at 1).</summary>
    private static float HammerRaise(float phase)
    {
        const float top = 0.80f, extra = 0.05f;
        if (phase < 0.10f)
            return 0.10f * MathF.Sin(MathF.PI * phase / 0.10f); // small rebound
        if (phase < 0.22f)
            return 0f;
        if (phase < 0.70f)
        {
            var k = (phase - 0.22f) / 0.48f;
            return top * k * k * (3 - 2 * k); // lift
        }
        if (phase < 0.80f)
            return top + extra * MathF.Sin(MathF.PI / 2 * (phase - 0.70f) / 0.10f); // wind-up
        var f = (phase - 0.80f) / 0.20f;
        return (top + extra) * (1 - f * f); // the blow, faster and faster
    }

    /// <summary>A few sparks from a hammer blow.</summary>
    private void Strike(Vector2 at, float size)
    {
        for (var i = 0; i < 9; i++)
        {
            var side = i % 2 == 0 ? -1f : 1f;
            var a = -MathF.PI / 2 + side * (0.35f + (float)_rng.NextDouble() * 0.9f);
            var speed = size * (0.8f + (float)_rng.NextDouble() * 1.2f);
            var life = 0.3f + (float)_rng.NextDouble() * 0.4f;
            _sparks.Add((at, new Vector2(MathF.Cos(a), MathF.Sin(a)) * speed, life, life, Ui.S(0.8f + (float)_rng.NextDouble() * 1.2f)));
        }
    }

    // ------------------------------------------------------------------ helpers

    private static float Frac(float v) => v - MathF.Floor(v);

    private static void Aurora(ImDrawListPtr dl, Vector2 p0, float width, float height, float t, float baseY, float amp, float speed, float phase, float alpha)
    {
        var step = Ui.S(6);
        var accent = Ui.Accent;
        var top = Ui.Col(accent, alpha);
        var bottom = Ui.Col(accent, 0f);
        var y0 = p0.Y + baseY * height;
        Vector2? last = null;
        for (var x = 0f; x <= width + step; x += step)
        {
            var y = y0 + amp * MathF.Sin(x / Ui.S(90) + t * speed + phase) + amp * 0.5f * MathF.Sin(x / Ui.S(37) - t * speed * 1.7f + phase * 2);
            dl.AddRectFilledMultiColor(new Vector2(p0.X + x, y), new Vector2(p0.X + x + step + 1, p0.Y + height), top, top, bottom, bottom);
            var pt = new Vector2(p0.X + x, y);
            if (last is { } l)
                dl.AddLine(l, pt, Ui.Col(new Vector4(1f, 0.92f, 0.7f, alpha * 1.6f)), Ui.S(1.2f));
            last = pt;
        }
    }

    private static void Sparkle(ImDrawListPtr dl, Vector2 c, float r, Vector4 color)
    {
        var col = Ui.Col(color);
        dl.AddCircleFilled(c, r * 1.6f, Ui.Col(color with { W = color.W * 0.18f }), 16);
        dl.AddTriangleFilled(c + new Vector2(0, -r * 2), c + new Vector2(r * 0.28f, 0), c + new Vector2(-r * 0.28f, 0), col);
        dl.AddTriangleFilled(c + new Vector2(0, r * 2), c + new Vector2(-r * 0.28f, 0), c + new Vector2(r * 0.28f, 0), col);
        dl.AddTriangleFilled(c + new Vector2(-r * 2, 0), c + new Vector2(0, -r * 0.28f), c + new Vector2(0, r * 0.28f), col);
        dl.AddTriangleFilled(c + new Vector2(r * 2, 0), c + new Vector2(0, r * 0.28f), c + new Vector2(0, -r * 0.28f), col);
    }

    private void Burst(Vector2 center, float size)
    {
        for (var i = 0; i < 26; i++)
        {
            var a = -MathF.PI / 2 + ((float)_rng.NextDouble() - 0.5f) * MathF.PI * 1.6f;
            var speed = size * (1.2f + (float)_rng.NextDouble() * 2.2f);
            var life = 0.6f + (float)_rng.NextDouble() * 0.7f;
            _sparks.Add((center, new Vector2(MathF.Cos(a), MathF.Sin(a)) * speed, life, life, Ui.S(1.2f + (float)_rng.NextDouble() * 1.8f)));
        }
    }

    private void UpdateSparks(ImDrawListPtr dl, float dt)
    {
        for (var i = _sparks.Count - 1; i >= 0; i--)
        {
            var (pos, vel, life, max, size) = _sparks[i];
            life -= dt;
            if (life <= 0)
            {
                _sparks.RemoveAt(i);
                continue;
            }
            vel.Y += Ui.S(260) * dt;
            vel *= 1 - 1.4f * dt;
            var next = pos + vel * dt;
            var a = life / max;
            dl.AddLine(pos, next, Ui.Col(new Vector4(1f, 0.85f, 0.45f, a * 0.7f)), size);
            dl.AddCircleFilled(next, size, Ui.Col(new Vector4(1f, 0.96f, 0.82f, a)), 8);
            _sparks[i] = (next, vel, life, max, size);
        }
    }
}
