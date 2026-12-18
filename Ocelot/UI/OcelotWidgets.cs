using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Ocelot.Extensions;

namespace Ocelot.UI;

// Easing, sliding bar, page fade, gradients and card depth are from WrathCombo.
public static class OcelotWidgets
{
    private static readonly Dictionary<uint, float> Eased = [];
    private static readonly Dictionary<string, Vector2> NavBars = [];
    private static readonly Dictionary<string, (string Key, float Fade)> PageFades = [];
    private static readonly List<Vector2> OutlinePoints = [];
    private static Vector2? navTarget;

    private static float Scale => ImGuiHelpers.GlobalScale;

    // ImGui rounds its clip edge down; a half pixel here cuts off the cards' side borders.
    private static float CardPadding => MathF.Round(10f * Scale);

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

    public static CardScope Card(string? title, bool highlighted = false)
    {
        var card = new CardScope(highlighted ? OcelotTheme.GoldBright : OcelotTheme.PanelBorder);
        if (title != null)
        {
            ImGui.TextColored(highlighted ? OcelotTheme.GoldBright : OcelotUi.Header, title);
            ImGui.Spacing();
        }

        return card;
    }

    // Space the rows keep free on the right, for panels that only pad their left side.
    public static float RowInset { get; set; }

    public static bool SettingRow(string label, Vector2 controlSize, Func<bool> control, Action? help = null) =>
        SettingRow(label, controlSize, _ => control(), help);

    public static bool SwitchRow(string label, ref bool value, Action? help = null)
    {
        bool on = value;
        Vector2 size = new Vector2(34f, 20f) * Scale;
        bool changed = SettingRow(
            label,
            size,
            labelClicked =>
            {
                bool clicked = Toggle(size, on) || labelClicked;
                on ^= clicked;
                return clicked;
            },
            help);
        value = on;
        return changed;
    }

    public static bool ComboRow(string label, ref int index, string[] options, Action? help = null)
    {
        int selected = index;
        float height = ImGui.GetFrameHeight();
        float widest = options.Select(o => ImGui.CalcTextSize(o).X).DefaultIfEmpty(0f).Max();
        float width = Math.Clamp(
            widest + height + (ImGui.GetStyle().FramePadding.X * 2f),
            120f * Scale,
            Math.Max(120f * Scale, ImGui.GetContentRegionAvail().X * 0.5f));
        bool changed = SettingRow(
            label,
            new Vector2(width, height),
            () =>
            {
                ImGui.SetNextItemWidth(width);
                return ImGui.Combo("##value", ref selected, options, options.Length);
            },
            help);
        index = selected;
        return changed;
    }

    public static bool NumberRow(string label, ref int value, int min, int max, int step = 1, Action? help = null)
    {
        int number = value;
        bool changed = NumberRow(
            label,
            number > min,
            number < max,
            direction => number += direction * step,
            () => ImGui.InputInt("##value", ref number, 0),
            help);
        int clamped = Math.Clamp(number, min, max);
        changed &= clamped != value;
        value = clamped;
        return changed;
    }

    public static bool NumberRow(string label, ref float value, float min, float max, float step, string format, Action? help = null)
    {
        float number = value;
        bool changed = NumberRow(
            label,
            number > min,
            number < max,
            direction => number += direction * step,
            () => ImGui.InputFloat("##value", ref number, 0f, 0f, format),
            help);
        float clamped = Math.Clamp(number, min, max);
        changed &= clamped != value;
        value = clamped;
        return changed;
    }

    public static void IconTile(FontAwesomeIcon icon, float size, bool active)
    {
        Vector2 pos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(size));
        DrawIconTile(icon, pos, size, active ? 1f : 0f);
    }

    private static void DrawIconTile(FontAwesomeIcon icon, Vector2 pos, float size, float active)
    {
        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(pos, pos + new Vector2(size), ToU32(OcelotTheme.Gold with { W = 0.14f + (0.86f * active) }), size / 4f);
        string glyph = icon.ToIconString();
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            float fontSize = ImGui.GetFontSize() * Math.Min(1f, size * 0.55f / ImGui.GetFontSize());
            Vector2 glyphSize = ImGui.CalcTextSize(glyph) * (fontSize / ImGui.GetFontSize());
            drawList.AddText(
                UiBuilder.IconFont,
                fontSize,
                pos + ((new Vector2(size) - glyphSize) / 2f),
                ToU32(Vector4.Lerp(OcelotTheme.GoldBright, OcelotTheme.NavyDark, active)),
                glyph);
        }
    }

    private static bool SettingRow(string label, Vector2 controlSize, Func<bool, bool> control, Action? help)
    {
        ImGui.PushID(label);
        Vector2 start = ImGui.GetCursorPos();
        float right = start.X + ImGui.GetContentRegionAvail().X - RowInset;
        float labelWidth = Math.Max(60f * Scale, right - start.X - controlSize.X - OcelotUi.HelpMarkerWidth - (12f * Scale));
        float textHeight = ImGui.CalcTextSize(label, false, labelWidth).Y;
        float height = Math.Max(textHeight, controlSize.Y);

        ImGui.SetCursorPosY(start.Y + ((height - textHeight) / 2f));
        ImGui.PushTextWrapPos(start.X + labelWidth);
        ImGui.TextUnformatted(label);
        ImGui.PopTextWrapPos();
        bool labelClicked = ImGui.IsItemClicked();
        help?.Invoke();

        ImGui.SetCursorPos(new Vector2(right - controlSize.X, start.Y + ((height - controlSize.Y) / 2f)));
        bool changed = control(labelClicked);

        ImGui.SetCursorPos(new Vector2(start.X, start.Y + height));
        ImGui.Dummy(Vector2.Zero);
        ImGui.PopID();
        return changed;
    }

    private static bool NumberRow(string label, bool canLower, bool canRaise, Action<int> move, Func<bool> input, Action? help)
    {
        float button = ImGui.GetFrameHeight();
        float field = ImGui.CalcTextSize("00000").X + (ImGui.GetStyle().FramePadding.X * 2f);
        float gap = 2f * Scale;
        return SettingRow(
            label,
            new Vector2((button * 2f) + field + (gap * 2f), button),
            () =>
            {
                bool changed = StepButton("-", button, canLower, () => move(-1));
                ImGui.SameLine(0f, gap);
                ImGui.SetNextItemWidth(field);
                changed |= input();
                ImGui.SameLine(0f, gap);
                return changed | StepButton("+", button, canRaise, () => move(1));
            },
            help);
    }

    private static bool StepButton(string glyph, float size, bool enabled, Action move)
    {
        using var disabled = ImRaii.Disabled(!enabled);
        ImGui.PushButtonRepeat(true);
        bool pressed = ImGui.Button(glyph, new Vector2(size));
        ImGui.PopButtonRepeat();
        if (pressed)
        {
            move();
        }

        return pressed;
    }

    private static bool Toggle(Vector2 size, bool on)
    {
        Vector2 pos = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.InvisibleButton("##toggle", size);
        float hover = Ease("hover", ImGui.IsItemHovered());
        float progress = Ease("on", on);

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        float radius = size.Y / 2f;
        Vector4 off = Vector4.Lerp(OcelotTheme.Control, OcelotTheme.ControlActive, hover);
        drawList.AddRectFilled(pos, pos + size, ToU32(Vector4.Lerp(off, OcelotTheme.Gold, progress)), radius);
        drawList.AddCircleFilled(
            pos + new Vector2(radius + ((size.X - size.Y) * progress), radius),
            radius - (2f * Scale),
            ToU32(Vector4.Lerp(OcelotTheme.Slate, OcelotTheme.Navy, progress)));
        return clicked;
    }

    public static void TabUnderline()
    {
        Vector2 min = ImGui.GetItemRectMin();
        Vector2 max = ImGui.GetItemRectMax();
        ImGui.GetWindowDrawList().AddRectFilled(new Vector2(min.X, max.Y - (2f * Scale)), max, ToU32(OcelotTheme.Gold));
    }

    public static void DrawCard(Vector2 min, Vector2 max, Vector4 border)
    {
        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        float rounding = 10f * Scale;
        for (int i = 5; i >= 1; i--)
        {
            float spread = 1.5f * Scale * i;
            Vector2 drop = new(0f, 3f * Scale);
            drawList.AddRectFilled(
                min + drop - new Vector2(spread),
                max + drop + new Vector2(spread),
                ToU32(new Vector4(0f, 0f, 0f, 0.04f)),
                rounding + spread);
        }

        drawList.AddRectFilled(min, max, ToU32(OcelotTheme.NavyRaised), rounding);
        drawList.AddRect(min, max, ToU32(border), rounding);
    }

    public static bool SectionHeader(string label, string id)
    {
        using var colors = ImRaii.PushColor(ImGuiCol.Header, Vector4.Zero)
            .Push(ImGuiCol.HeaderHovered, OcelotTheme.Control with { W = 0.4f })
            .Push(ImGuiCol.HeaderActive, OcelotTheme.Control with { W = 0.6f })
            .Push(ImGuiCol.Text, OcelotUi.Header);
        using var border = ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f);
        return ImGui.CollapsingHeader($"{label}###{id}", ImGuiTreeNodeFlags.DefaultOpen);
    }

    public static int Switch(string id, int selected, params string[] labels)
    {
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { X = Scale });
        int result = selected;
        for (int i = 0; i < labels.Length; i++)
        {
            if (i > 0)
            {
                ImGui.SameLine();
            }

            using var colors = ImRaii.PushColor(ImGuiCol.Button, i == selected ? OcelotTheme.Gold with { W = 0.2f } : OcelotTheme.NavyDark)
                .Push(ImGuiCol.Text, i == selected ? OcelotTheme.GoldBright : OcelotTheme.Slate);
            if (ImGui.Button($"{labels[i]}###{id}{i}"))
            {
                result = i;
            }
        }

        return result;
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
        GradientOutline(
            ImGui.GetItemRectMin(),
            ImGui.GetItemRectMax(),
            ImGui.GetStyle().FrameRounding,
            1.5f * Scale,
            Ease($"{id}SearchFocus", ImGui.IsItemActive()));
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
            ImGui.TextColored(OcelotTheme.Slate, texts.NoResults);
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
                    ImGui.TextColored(OcelotUi.Header, heading);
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
            ToU32(OcelotTheme.NavyDark),
            style.WindowRounding,
            ImDrawFlags.RoundCornersBottomLeft);
        drawList.AddLine(new Vector2(right, top), new Vector2(right, bottom), ToU32(OcelotTheme.Border));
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
            drawList.AddText(new Vector2(textX, pos.Y + ((size - ImGui.GetTextLineHeight()) / 2f)), ToU32(OcelotTheme.Ivory), title);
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
        drawList.AddRectFilled(pos, pos + size, ToU32(OcelotTheme.Control with { W = 0.6f * hover * (1f - selected) }), rounding);
        drawList.AddRectFilled(pos, pos + size, ToU32(OcelotTheme.NavyRaised with { W = selected }), rounding);
        if (active)
        {
            navTarget = pos - ImGui.GetWindowPos();
        }

        float tile = 24f * Scale;
        float tileLeft = iconsOnly ? (size.X - tile) / 2f : 8f * Scale;
        DrawIconTile(icon, pos + new Vector2(tileLeft, (height - tile) / 2f), tile, selected);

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
            ToU32(Vector4.Lerp(OcelotTheme.Slate, OcelotTheme.Ivory, MathF.Max(hover, selected))),
            label);
        if (badge != null)
        {
            float badgeX = pos.X + size.X - ImGui.CalcTextSize(badge).X - (10f * Scale);
            drawList.AddText(new Vector2(badgeX, textY), ToU32(OcelotTheme.Slate), badge);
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
        uint top = ToU32(OcelotTheme.GoldBright);
        uint bottom = ToU32(OcelotTheme.GoldDark);
        ImGui.GetWindowDrawList().AddRectFilledMultiColor(topLeft, topLeft + new Vector2(3f * Scale, barHeight), top, top, bottom, bottom);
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

    private static void GradientOutline(Vector2 min, Vector2 max, float rounding, float thickness, float alpha)
    {
        if (alpha < 0.01f)
        {
            return;
        }

        min += new Vector2(thickness / 2f);
        max -= new Vector2(thickness / 2f);
        float width = Math.Max(1f, max.X - min.X);
        float r = Math.Clamp(rounding - (thickness / 2f), 0f, Math.Min(width, max.Y - min.Y) / 2f);

        List<Vector2> points = OutlinePoints;
        points.Clear();
        Vector2 tl = min + new Vector2(r), br = max - new Vector2(r);
        Vector2 tr = new(br.X, tl.Y), bl = new(tl.X, br.Y);
        Arc(tl, 180f);
        Edge(new Vector2(tl.X, min.Y), new Vector2(tr.X, min.Y));
        Arc(tr, 270f);
        Arc(br, 0f);
        Edge(new Vector2(br.X, max.Y), new Vector2(bl.X, max.Y));
        Arc(bl, 90f);

        ImDrawListPtr drawList = ImGui.GetWindowDrawList();
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Count];
            float at = Math.Clamp((((a.X + b.X) / 2f) - min.X) / width, 0f, 1f);
            drawList.AddLine(a, b, ToU32(Vector4.Lerp(OcelotTheme.GoldBright, OcelotTheme.GoldDark, at) with { W = alpha }), thickness);
        }

        return;

        void Arc(Vector2 centre, float fromDegrees)
        {
            for (int i = 0; i <= 6; i++)
            {
                (float sin, float cos) = MathF.SinCos((fromDegrees + (15f * i)) * MathF.PI / 180f);
                points.Add(centre + (new Vector2(cos, sin) * r));
            }
        }

        void Edge(Vector2 from, Vector2 to)
        {
            int count = Math.Max(1, (int)(Vector2.Distance(from, to) / (10f * Scale)));
            for (int i = 1; i < count; i++)
            {
                points.Add(Vector2.Lerp(from, to, i / (float)count));
            }
        }
    }

    private static uint ToU32(Vector4 color) => ImGui.GetColorU32(color);

    public sealed class PageScope : IDisposable
    {
        private readonly ImRaii.StyleDisposable fade;

        public bool Visible { get; }

        internal PageScope(string id, string title, string? description, FontAwesomeIcon icon, string version)
        {
            float padding = CardPadding;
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
            IconTile(icon, tile, false);

            ImGui.SetCursorPos(new Vector2(textLeft, textTop));
            ImGui.SetWindowFontScale(titleScale);
            ImGui.TextColored(OcelotTheme.GoldBright, title);
            ImGui.SetWindowFontScale(1f);

            if (description != null)
            {
                ImGui.SetCursorPos(new Vector2(textLeft, textTop + titleHeight));
                ImGui.PushTextWrapPos(textRight);
                ImGui.TextColored(OcelotTheme.Slate, description);
                ImGui.PopTextWrapPos();
            }

            ImGui.SetCursorPos(new Vector2(versionLeft, textTop + ((titleHeight - ImGui.GetTextLineHeight()) / 2f)));
            ImGui.TextColored(OcelotTheme.Slate, version);

            ImGui.SetCursorPos(new Vector2(left, top + barHeight));
            Vector2 line = ImGui.GetCursorScreenPos();
            uint bright = ToU32(OcelotTheme.GoldBright with { W = 0.85f });
            uint dim = ToU32(OcelotTheme.GoldDark with { W = 0.2f });
            ImGui.GetWindowDrawList().AddRectFilledMultiColor(line, line + new Vector2(right - left, 1.5f * Scale), bright, dim, dim, bright);

            float progress = PageFade(id, title);
            ImGui.SetCursorPos(new Vector2(left - padding, top + barHeight + (2f * Scale) + ((1f - progress) * 8f * Scale)));
            fade = ImRaii.PushStyle(ImGuiStyleVar.Alpha, 0.15f + (0.85f * progress));
            // Cards reach into this padding; ImGui clips at half of it.
            using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(padding * 2f, padding)))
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

    public sealed class CardScope : IDisposable
    {
        private readonly Vector2 min;
        private readonly float width;
        private readonly float padding;
        private readonly Vector4 border;

        internal CardScope(Vector4 border)
        {
            this.border = border;
            padding = CardPadding;
            min = ImGui.GetCursorScreenPos() - new Vector2(padding, 0f);
            width = ImGui.GetContentRegionAvail().X + (padding * 2f);

            ImDrawListPtr drawList = ImGui.GetWindowDrawList();
            drawList.ChannelsSplit(2);
            drawList.ChannelsSetCurrent(1);
            ImGui.SetCursorScreenPos(min + new Vector2(padding));
            ImGui.BeginGroup();
        }

        public void Dispose()
        {
            ImGui.EndGroup();
            Vector2 max = new(min.X + width, ImGui.GetItemRectMax().Y + padding);

            ImDrawListPtr drawList = ImGui.GetWindowDrawList();
            drawList.ChannelsSetCurrent(0);
            DrawCard(min, max, border);
            drawList.ChannelsMerge();

            ImGui.SetCursorScreenPos(new Vector2(min.X + padding, max.Y));
            ImGui.Dummy(Vector2.Zero);
        }
    }
}
