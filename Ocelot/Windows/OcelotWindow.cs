using Dalamud.Bindings.ImGui;
using Genesis;

namespace Ocelot.Windows;

public abstract class OcelotWindow(string name) : ThemedWindow(name), IWindow
{
    protected abstract void Render();

    protected override void DrawContent() => Render();

    public override void PreDraw()
    {
        base.PreDraw();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Colors.Text);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor();
        base.PostDraw();
    }
}
