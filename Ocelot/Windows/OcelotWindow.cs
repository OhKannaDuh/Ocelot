using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Ocelot.UI;

namespace Ocelot.Windows;

public abstract class OcelotWindow(string name) : Window(name), IWindow
{
    protected abstract void Render();

    public override void PreDraw()
    {
        OcelotTheme.Push();
        ImGui.PushStyleColor(ImGuiCol.Text, OcelotTheme.GoldBright);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor();
        OcelotTheme.Pop();
    }

    public override void Draw()
    {
        using var text = ImRaii.PushColor(ImGuiCol.Text, OcelotTheme.Ivory);
        Render();
    }
}
