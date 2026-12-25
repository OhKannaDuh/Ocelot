using System.Reflection;
using Genesis;
using Ocelot.Config.Fields;
using Ocelot.Extensions;
using Ocelot.Services.Translation;

namespace Ocelot.Config.Renderers;

public sealed class CheckboxRenderer : IFieldRenderer<CheckboxAttribute>
{
    public bool Render(object target, PropertyInfo prop, CheckboxAttribute attr, Type owner, ITranslator translator)
    {
        if (prop.PropertyType != typeof(bool))
        {
            throw new InvalidOperationException(
                $"[Checkbox] can only be used on bool properties. {prop.DeclaringType?.Name}.{prop.Name} is {prop.PropertyType.Name}.");
        }

        var value = (bool)(prop.GetValue(target) ?? false);

        var label = prop.Label(owner, translator);
        var help = prop.Help(owner, translator);
        var disabledHelp = prop.DisabledHelp(owner, translator);
        var changed = attr.Switch
            ? Widgets.SwitchRow(label, ref value, help, disabledHelp: disabledHelp)
            : Widgets.CheckRow(label, ref value, help, disabledHelp: disabledHelp);

        if (changed)
        {
            prop.SetValue(target, value);
        }

        return changed;
    }
}
