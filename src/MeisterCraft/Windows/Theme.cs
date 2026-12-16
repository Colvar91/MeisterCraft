using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace MeisterCraft.Windows;

/// <summary>
/// The MeisterCraft look: night-blue surfaces, soft rounded shapes and the accent colour on every interactive element.
/// Pushed in <see cref="Dalamud.Interface.Windowing.Window.PreDraw"/> and popped in PostDraw of each MeisterCraft window.
/// </summary>
internal static class Theme
{
    public static readonly Vector4 Surface = new(0.055f, 0.063f, 0.098f, 0.97f);
    public static readonly Vector4 SurfaceRaised = new(0.105f, 0.118f, 0.172f, 1f);
    public static readonly Vector4 Ink = new(0.93f, 0.94f, 0.97f, 1f);

    public readonly record struct Pushed(int Colors, int Vars);

    public static Pushed Push()
    {
        var a = Ui.Accent;
        Vector4 A(float alpha) => a with { W = alpha };
        Vector4 Mix(Vector4 b, float t) => Vector4.Lerp(b, a, t) with { W = b.W };

        (ImGuiCol, Vector4)[] colors =
        [
            (ImGuiCol.Text, Ink),
            (ImGuiCol.TextDisabled, new Vector4(0.52f, 0.55f, 0.62f, 1f)),
            (ImGuiCol.WindowBg, Surface),
            (ImGuiCol.ChildBg, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.PopupBg, new Vector4(0.075f, 0.085f, 0.13f, 0.98f)),
            (ImGuiCol.Border, new Vector4(1, 1, 1, 0.08f)),
            (ImGuiCol.BorderShadow, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.FrameBg, new Vector4(0.12f, 0.135f, 0.19f, 1f)),
            (ImGuiCol.FrameBgHovered, new Vector4(0.16f, 0.175f, 0.24f, 1f)),
            (ImGuiCol.FrameBgActive, Mix(new Vector4(0.19f, 0.205f, 0.28f, 1f), 0.15f)),
            (ImGuiCol.TitleBg, new Vector4(0.05f, 0.058f, 0.09f, 1f)),
            (ImGuiCol.TitleBgActive, Mix(new Vector4(0.07f, 0.08f, 0.12f, 1f), 0.22f)),
            (ImGuiCol.TitleBgCollapsed, new Vector4(0.05f, 0.058f, 0.09f, 0.8f)),
            (ImGuiCol.ScrollbarBg, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.ScrollbarGrab, new Vector4(1, 1, 1, 0.10f)),
            (ImGuiCol.ScrollbarGrabHovered, new Vector4(1, 1, 1, 0.18f)),
            (ImGuiCol.ScrollbarGrabActive, A(0.8f)),
            (ImGuiCol.CheckMark, a),
            (ImGuiCol.SliderGrab, a),
            (ImGuiCol.SliderGrabActive, Ui.Brighten(a, 0.15f)),
            (ImGuiCol.Button, A(0.18f)),
            (ImGuiCol.ButtonHovered, A(0.32f)),
            (ImGuiCol.ButtonActive, A(0.48f)),
            (ImGuiCol.Header, A(0.14f)),
            (ImGuiCol.HeaderHovered, A(0.24f)),
            (ImGuiCol.HeaderActive, A(0.34f)),
            (ImGuiCol.Separator, new Vector4(1, 1, 1, 0.07f)),
            (ImGuiCol.SeparatorHovered, A(0.5f)),
            (ImGuiCol.SeparatorActive, a),
            (ImGuiCol.ResizeGrip, A(0.15f)),
            (ImGuiCol.ResizeGripHovered, A(0.35f)),
            (ImGuiCol.ResizeGripActive, A(0.6f)),
            (ImGuiCol.Tab, new Vector4(0.10f, 0.11f, 0.16f, 1f)),
            (ImGuiCol.TabHovered, A(0.3f)),
            (ImGuiCol.TabActive, Mix(new Vector4(0.12f, 0.13f, 0.19f, 1f), 0.3f)),
            (ImGuiCol.TabUnfocused, new Vector4(0.10f, 0.11f, 0.16f, 1f)),
            (ImGuiCol.TabUnfocusedActive, Mix(new Vector4(0.12f, 0.13f, 0.19f, 1f), 0.15f)),
            (ImGuiCol.TableHeaderBg, new Vector4(0.10f, 0.115f, 0.165f, 1f)),
            (ImGuiCol.TableBorderStrong, new Vector4(1, 1, 1, 0.08f)),
            (ImGuiCol.TableBorderLight, new Vector4(1, 1, 1, 0.05f)),
            (ImGuiCol.TableRowBg, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.TableRowBgAlt, new Vector4(1, 1, 1, 0.025f)),
            (ImGuiCol.TextSelectedBg, A(0.35f)),
            (ImGuiCol.NavHighlight, a),
            (ImGuiCol.PlotHistogram, a),
        ];
        foreach (var (col, value) in colors)
            ImGui.PushStyleColor(col, value);

        var s = ImGuiHelpers.GlobalScale;
        (ImGuiStyleVar, float)[] floats =
        [
            (ImGuiStyleVar.WindowRounding, 12 * s),
            (ImGuiStyleVar.ChildRounding, 10 * s),
            (ImGuiStyleVar.FrameRounding, 8 * s),
            (ImGuiStyleVar.PopupRounding, 10 * s),
            (ImGuiStyleVar.ScrollbarRounding, 10 * s),
            (ImGuiStyleVar.GrabRounding, 8 * s),
            (ImGuiStyleVar.TabRounding, 8 * s),
            (ImGuiStyleVar.ScrollbarSize, 11 * s),
            (ImGuiStyleVar.WindowBorderSize, 1),
            (ImGuiStyleVar.PopupBorderSize, 1),
            (ImGuiStyleVar.FrameBorderSize, 0),
        ];
        foreach (var (v, value) in floats)
            ImGui.PushStyleVar(v, value);
        (ImGuiStyleVar, Vector2)[] vectors =
        [
            (ImGuiStyleVar.WindowPadding, new Vector2(14, 12) * s),
            (ImGuiStyleVar.FramePadding, new Vector2(10, 6) * s),
            (ImGuiStyleVar.ItemSpacing, new Vector2(8, 7) * s),
            (ImGuiStyleVar.ItemInnerSpacing, new Vector2(6, 5) * s),
            (ImGuiStyleVar.CellPadding, new Vector2(8, 5) * s),
        ];
        foreach (var (v, value) in vectors)
            ImGui.PushStyleVar(v, value);
        return new Pushed(colors.Length, floats.Length + vectors.Length);
    }

    public static void Pop(Pushed pushed)
    {
        ImGui.PopStyleVar(pushed.Vars);
        ImGui.PopStyleColor(pushed.Colors);
    }
}
