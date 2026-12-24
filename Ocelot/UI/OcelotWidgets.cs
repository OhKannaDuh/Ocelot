using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Genesis;
using Ocelot.Extensions;

namespace Ocelot.UI;

// Easing, sliding bar, page fade and card depth are from WrathCombo.
public static class OcelotWidgets
{
    private static readonly Dictionary<uint, float> Eased = [];
    private static readonly Dictionary<string, Vector2> NavBars = [];
    private static readonly Dictionary<string, (string Key, float Fade)> PageFades = [];
    private static Vector2? navTarget;

    private static float Scale => ImGuiHelpers.GlobalScale;

    private static float PagePadding => MathF.Round(10f * Scale);

    public sealed record MenuPage(string Heading, string Id, string Label, FontAwesomeIcon Icon);

    public sealed record MenuTexts(string Title, string SearchHint, string NoResults, string Collapse, string Expand);

    public sealed class MenuState
    {
        public string Search = string.Empty;

        public bool Collapsed;

        public bool FocusSearch;
    }

    public static void SideMenu(
        string id,
        IReadOnlyList<MenuPage> pages,
        ref string selected,
        MenuState state,
        MenuTexts texts,
        IDalamudTextureWrap? logo,
        IReadOnlyDictionary<string, int>? hits)
    {
        bool iconsOnly = state.Collapsed;
        if (iconsOnly)
        {
            state.Search = string.Empty;
        }

        float rowHeight = 34f * Scale;
        float labelWidth = pages.Select(p => ImGui.CalcTextSize(p.Label).X).DefaultIfEmpty(0f).Max();
        float width = iconsOnly ? 60f * Scale : MathF.Max(200f * Scale, labelWidth + rowHeight + 54f * Scale);
        DrawMenuPanel(width);

        using var menu = ImRaii.Child($"{id}Menu", new Vector2(width, 0), false);
        if (!menu)
        {
            return;
        }

        MenuTitle(texts.Title, logo, iconsOnly);
        DrawSearch(id, state, texts, rowHeight);

        float listHeight = ImGui.GetContentRegionAvail().Y - rowHeight - ImGui.GetStyle().ItemSpacing.Y;
        using (var list = ImRaii.Child($"{id}MenuList", new Vector2(0, listHeight), false))
        {
            if (list)
            {
                DrawPages(id, pages, ref selected, texts, iconsOnly, rowHeight, hits);
            }
        }

        if (MenuRow(
                "CollapseMenu",
                state.Collapsed ? FontAwesomeIcon.AngleDoubleRight : FontAwesomeIcon.AngleDoubleLeft,
                state.Collapsed ? texts.Expand : texts.Collapse,
                false,
                iconsOnly,
                rowHeight))
        {
            state.Collapsed = !state.Collapsed;
        }
    }

    public static PageScope Page(string id, string title, string? description, FontAwesomeIcon icon, string version) =>
        new(id, title, description, icon, version);

    public static bool SectionHeader(string label, string id)
    {
        using var colors = ImRaii.PushColor(ImGuiCol.Header, Vector4.Zero)
            .Push(ImGuiCol.HeaderHovered, Theme.Colors.Control with { W = 0.4f })
            .Push(ImGuiCol.HeaderActive, Theme.Colors.Control with { W = 0.6f })
            .Push(ImGuiCol.Text, Theme.Colors.Accent.Heading);
        using var border = ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f);
        return ImGui.CollapsingHeader($"{label}###{id}", ImGuiTreeNodeFlags.DefaultOpen);
    }

    private static void DrawSearch(string id, MenuState state, MenuTexts texts, float rowHeight)
    {
        if (state.Collapsed)
        {
            if (MenuRow("SearchMenu", FontAwesomeIcon.Search, texts.SearchHint, false, true, rowHeight))
            {
                state.Collapsed = false;
                state.FocusSearch = true;
            }

            return;
        }

        ImGui.SetNextItemWidth(-1);
        if (state.FocusSearch)
        {
            ImGui.SetKeyboardFocusHere();
            state.FocusSearch = false;
        }

        ImGui.InputTextWithHint($"##{id}Search", texts.SearchHint, ref state.Search, 64, ImGuiInputTextFlags.AutoSelectAll);
        ImGui.GetWindowDrawList().AddRect(
            ImGui.GetItemRectMin(),
            ImGui.GetItemRectMax(),
            ToU32(Theme.Colors.Accent.Main with { W = Ease($"{id}SearchFocus", ImGui.IsItemActive()) }),
            ImGui.GetStyle().FrameRounding,
            ImDrawFlags.None,
            1.5f * Scale);
    }

    private static void DrawPages(
        string id,
        IReadOnlyList<MenuPage> pages,
        ref string selected,
        MenuTexts texts,
        bool iconsOnly,
        float rowHeight,
        IReadOnlyDictionary<string, int>? hits)
    {
        if (hits is { Count: 0 })
        {
            ImGui.TextColored(Theme.Colors.Muted, texts.NoResults);
        }

        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { Y = 2f * Scale });
        navTarget = null;
        string? heading = null;
        foreach (MenuPage page in pages)
        {
            if (hits != null && !hits.ContainsKey(page.Id))
            {
                continue;
            }

            if (page.Heading != heading)
            {
                heading = page.Heading;
                ImGui.Spacing();
                if (iconsOnly)
                {
                    ImGui.Separator();
                }
                else if (heading.Length > 0)
                {
                    ImGui.SetWindowFontScale(0.9f);
                    ImGui.TextColored(Theme.Colors.Accent.Heading, heading);
                    ImGui.SetWindowFontScale(1f);
                }
            }

            if (MenuRow(page.Id, page.Icon, page.Label, page.Id == selected, iconsOnly, rowHeight, hits?[page.Id].ToString()))
            {
                selected = page.Id;
            }
        }

        DrawNavBar(id, rowHeight);
    }

    // The window's own clip rect stops at its padding.
    private static void DrawMenuPanel(float width)
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        Vector2 window = ImGui.GetWindowPos();
        float left = window.X + style.WindowBorderSize;
        float top = window.Y + ImGui.GetCursorStartPos().Y - style.WindowPadding.Y;
        float right = ImGui.GetCursorScreenPos().X + width + (style.ItemSpacing.X / 2f);
        float bottom = window.Y + ImGui.GetWindowSize().Y - style.WindowBorderSize;

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        drawList.PushClipRect(new Vector2(left, top), new Vector2(right + 1, bottom), false);
        drawList.AddRectFilled(
            new Vector2(left, top),
            new Vector2(right, bottom),
            ToU32(Theme.Colors.Panel),
            style.WindowRounding,
            ImDrawFlags.RoundCornersBottomLeft);
        drawList.AddLine(new Vector2(right, top), new Vector2(right, bottom), ToU32(Theme.Colors.PanelBorder));
        drawList.PopClipRect();
    }

    private static void MenuTitle(string title, IDalamudTextureWrap? logo, bool iconsOnly)
    {
        float size = 36f * Scale;
        Vector2 pos = ImGui.GetCursorScreenPos();
        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        float textX = pos.X;
        if (logo != null)
        {
            Vector2 min = iconsOnly ? pos with { X = pos.X + ((ImGui.GetContentRegionAvail().X - size) / 2f) } : pos;
            drawList.AddImageRounded(logo.Handle, min, min + new Vector2(size), Vector2.Zero, Vector2.One, uint.MaxValue, 6f * Scale);
            textX += size + (8f * Scale);
        }

        if (!iconsOnly)
        {
            drawList.AddText(new Vector2(textX, pos.Y + ((size - ImGui.GetTextLineHeight()) / 2f)), ToU32(Theme.Colors.Text), title);
        }

        ImGui.Dummy(new Vector2(ImGui.GetContentRegionAvail().X, size));
    }

    private static bool MenuRow(
        string id,
        FontAwesomeIcon icon,
        string label,
        bool active,
        bool iconsOnly,
        float height,
        string? badge = null)
    {
        Vector2 pos = ImGui.GetCursorScreenPos();
        Vector2 size = new(ImGui.GetContentRegionAvail().X, height);
        bool clicked = ImGui.InvisibleButton(id, size);
        bool hovered = ImGui.IsItemHovered();
        float hover = Ease(id + "Hover", hovered);
        float selected = Ease(id + "Active", active);

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        float rounding = 8f * Scale;
        drawList.AddRectFilled(pos, pos + size, ToU32(Theme.Colors.Control with { W = 0.6f * hover * (1f - selected) }), rounding);
        drawList.AddRectFilled(pos, pos + size, ToU32(Theme.Colors.Control with { W = Theme.Colors.Control.W * selected }), rounding);
        if (active)
        {
            navTarget = pos - ImGui.GetWindowPos();
        }

        float tile = 24f * Scale;
        float tileLeft = iconsOnly ? (size.X - tile) / 2f : 8f * Scale;
        Widgets.DrawIconTile(icon, pos + new Vector2(tileLeft, (height - tile) / 2f), tile, selected);

        if (iconsOnly)
        {
            if (hovered)
            {
                PropertyInfoExtensions.DrawWrappedTooltip(label);
            }

            return clicked;
        }

        float textY = pos.Y + ((height - ImGui.GetTextLineHeight()) / 2f);
        drawList.AddText(
            new Vector2(pos.X + tileLeft + tile + (10f * Scale), textY),
            ToU32(Vector4.Lerp(Theme.Colors.Muted, Theme.Colors.Text, MathF.Max(hover, selected))),
            label);
        if (badge != null)
        {
            float badgeX = pos.X + size.X - ImGui.CalcTextSize(badge).X - (10f * Scale);
            drawList.AddText(new Vector2(badgeX, textY), ToU32(Theme.Colors.Muted), badge);
        }

        return clicked;
    }

    private static void DrawNavBar(string id, float rowHeight)
    {
        if (navTarget is not { } target)
        {
            return;
        }

        Vector2 at = NavBars.TryGetValue(id, out Vector2 last) ? last + ((target - last) * Step(22f)) : target;
        if (Vector2.Distance(at, target) < 0.3f)
        {
            at = target;
        }

        NavBars[id] = at;

        float barHeight = rowHeight / 2f;
        Vector2 topLeft = ImGui.GetWindowPos() + at + new Vector2(0, (rowHeight - barHeight) / 2f);
        ImGui.GetWindowDrawList().AddRectFilled(topLeft, topLeft + new Vector2(3f * Scale, barHeight), ToU32(Theme.Colors.Accent.Main));
    }

    private static float Step(float rate) => 1f - MathF.Exp(-rate * Math.Min(ImGui.GetIO().DeltaTime, 0.1f));

    private static float Ease(string id, bool on)
    {
        uint key = ImGui.GetID(id);
        float target = on ? 1f : 0f;
        float value = Eased.GetValueOrDefault(key, target);
        value += (target - value) * Step(18f);
        if (MathF.Abs(target - value) < 0.005f)
        {
            value = target;
        }

        Eased[key] = value;
        return value;
    }

    private static float PageFade(string id, string key)
    {
        if (!PageFades.TryGetValue(id, out (string Key, float Fade) page) || page.Key != key)
        {
            page = (key, PageFades.ContainsKey(id) ? 0f : 1f);
        }
        else
        {
            page.Fade = page.Fade > 0.995f ? 1f : page.Fade + ((1f - page.Fade) * Step(14f));
        }

        PageFades[id] = page;
        return page.Fade;
    }

    private static uint ToU32(Vector4 color) => ImGui.GetColorU32(color);

    public sealed class PageScope : IDisposable
    {
        private readonly ImRaii.StyleDisposable fade;

        public bool Visible { get; }

        internal PageScope(string id, string title, string? description, FontAwesomeIcon icon, string version)
        {
            float padding = PagePadding;
            ImGui.BeginGroup();

            const float titleScale = 1.25f;
            float top = ImGui.GetCursorPosY();
            float left = ImGui.GetCursorPosX() + padding;
            float right = ImGui.GetContentRegionMax().X - padding;
            float tile = 40f * Scale;
            float inset = 8f * Scale;
            float textLeft = left + tile + (12f * Scale);
            float versionLeft = right - ImGui.CalcTextSize(version).X;
            float textRight = versionLeft - (12f * Scale);
            float titleHeight = ImGui.GetTextLineHeight() * titleScale;
            float textHeight = titleHeight + (description == null ? 0f : ImGui.CalcTextSize(description, false, textRight - textLeft).Y);
            float barHeight = Math.Max(tile, textHeight) + (inset * 2f);
            float textTop = top + ((barHeight - textHeight) / 2f);

            ImGui.SetCursorPos(new Vector2(left, top + ((barHeight - tile) / 2f)));
            Widgets.IconTile(icon, tile);

            ImGui.SetCursorPos(new Vector2(textLeft, textTop));
            ImGui.SetWindowFontScale(titleScale);
            ImGui.TextColored(Theme.Colors.Text, title);
            ImGui.SetWindowFontScale(1f);

            if (description != null)
            {
                ImGui.SetCursorPos(new Vector2(textLeft, textTop + titleHeight));
                ImGui.PushTextWrapPos(textRight);
                ImGui.TextColored(Theme.Colors.Muted, description);
                ImGui.PopTextWrapPos();
            }

            ImGui.SetCursorPos(new Vector2(versionLeft, textTop + ((titleHeight - ImGui.GetTextLineHeight()) / 2f)));
            ImGui.TextColored(Theme.Colors.Muted, version);

            ImGui.SetCursorPos(new Vector2(left, top + barHeight));
            Vector2 line = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddRectFilled(line, line + new Vector2(right - left, 1.5f * Scale), ToU32(Theme.Colors.PanelBorder));

            float progress = PageFade(id, title);
            ImGui.SetCursorPos(new Vector2(left - padding, top + barHeight + (2f * Scale) + ((1f - progress) * 8f * Scale)));
            fade = ImRaii.PushStyle(ImGuiStyleVar.Alpha, 0.15f + (0.85f * progress));
            using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(padding)))
            {
                Visible = ImGui.BeginChild($"{id}Page", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
            }
        }

        public void Dispose()
        {
            ImGui.EndChild();
            fade.Dispose();
            ImGui.EndGroup();
        }
    }
}
