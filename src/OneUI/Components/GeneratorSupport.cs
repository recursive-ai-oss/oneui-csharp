using System.ComponentModel;

namespace OneUI.GeneratorSupport;

/// <summary>Markup passed to a component between its tags (or inside a <c>&lt;template slot="name"&gt;</c>): a block built in the declaring component's scope, so its bindings follow the declaring component's state.</summary>
/// <remarks>For generated code, not a stable authoring API: it can change in any release.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class SlotContent
{
    /// <summary>Creates slot content.</summary>
    /// <param name="owner">The component whose state the content's bindings read (the one that declared the content).</param>
    /// <param name="build">Builds the content.</param>
    public SlotContent(OneUI.Components.Component owner, OneUI.Components.BlockBuilder build)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(build);
        Owner = owner;
        Build = build;
    }

    /// <summary>The declaring component.</summary>
    public OneUI.Components.Component Owner { get; }

    /// <summary>Builds the content.</summary>
    public OneUI.Components.BlockBuilder Build { get; }
}


/// <summary>
/// Written by the markup compiler into an assembly that declares markup components: the slot names of one component's template, so a
/// project that references the assembly can check <c>&lt;template slot="..."&gt;</c> against them at build time. Not for hand-written use.
/// </summary>
/// <remarks>For generated code, not a stable authoring API: it can change in any release.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ComponentSlotsAttribute : Attribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="componentType">The component's full type name, such as <c>Kit.Button</c>.</param>
    /// <param name="slots">The slot names its template declares (<c>"default"</c> for the unnamed one).</param>
    public ComponentSlotsAttribute(string componentType, params string[] slots)
    {
        ComponentType = componentType;
        Slots = slots;
    }

    /// <summary>The component's full type name.</summary>
    public string ComponentType { get; }

    /// <summary>The slot names its template declares.</summary>
    public string[] Slots { get; }
}
