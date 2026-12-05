using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Generated code names every type in full, so a component compiles without the usings of the types it mentions.</summary>
public class QualifiedTypeTests
{
    private static readonly MetadataReference Attributes = Gen.Library("RecursiveAI.OneWebRuntime.Proxies",
        "[System.AttributeUsage(System.AttributeTargets.Class)] public sealed class JsElementAttribute(string tagName) : System.Attribute { public string TagName { get; } = tagName; }");

    // Everything here lives in a namespace the component's file never imports.
    private static readonly MetadataReference Lib = Gen.Library("Far.Away",
        """
        public enum Theme { Light, Dark }
        public class Item { public string Name { get; set; } = ""; }
        public class Box<T> { public T? Value { get; set; } }
        public static class Holder { public enum Inner { A, B } public class Nested { } }
        public sealed class PickArgs : System.EventArgs { public int Index { get; init; } }
        [RecursiveAI.OneWebRuntime.Proxies.JsElement("x-pick")]
        public class PickProxy
        {
            public Theme Theme { get; set; }
            public Holder.Inner Kind { get; set; }
            public event System.Action<PickArgs>? Picked;
            public event System.EventHandler<PickArgs>? Chosen;
        }
        """, [Attributes]);

    private static Gen.Result Run(string cs, string html, bool hot = false) =>
        Gen.Run(cs, html, references: [Attributes, Lib], hot: hot);

    private static void Clean(Gen.Result r)
    {
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void StateOfAnotherNamespaceNeedsNoUsing()
    {
        Gen.Result r = Run(
            "public partial class Comp { [State] public partial Far.Away.Theme Theme { get; set; } [State] public partial Far.Away.Item? Item { get; set; } " +
            "[State] public partial Far.Away.Box<Far.Away.Item> Boxed { get; set; } [State] public partial Far.Away.Holder.Inner Inner { get; set; } " +
            "[State] public partial Far.Away.Item[] Items { get; set; } [State] public partial Far.Away.Theme? MaybeTheme { get; set; } " +
            "[State] public partial System.Collections.Generic.List<Far.Away.Box<Far.Away.Holder.Nested>> Deep { get; set; } " +
            "[State] public partial (Far.Away.Theme T, int N) Pair { get; set; } }",
            "<p>{Theme}</p>");
        Clean(r);
        // Every mention of the library's types carries global::, so the component's file needs no usings.
        Assert.DoesNotMatch(@"(?<!global::)\bFar\.Away\.", r.Source);
    }

    [Fact]
    public void EnumMembersInExpressionsAreWrittenByTheUser()
    {
        Gen.Result r = Run(
            "public partial class Comp { [State] public partial Far.Away.Theme Theme { get; set; } }",
            "<p class:dark=\"{Theme == Far.Away.Theme.Dark}\">{Theme}</p>");
        Clean(r);
    }

    [Fact]
    public void ParamOfAnotherNamespaceNeedsNoUsing()
    {
        Gen.Result r = Gen.Run(
            "public partial class Comp { [State] public partial Far.Away.Theme Theme { get; set; } [State] public partial Far.Away.Box<Far.Away.Item> Box { get; set; } }",
            "<Leaf Mode=\"{Theme}\" Box=\"{Box}\" />",
            references: [Attributes, Lib],
            extraCs: "public partial class Leaf : Component { [Param] public partial Far.Away.Theme Mode { get; set; } [Param] public partial Far.Away.Box<Far.Away.Item>? Box { get; set; } }",
            more: [("Leaf", "<i>{Mode}</i>")]);
        Clean(r);
    }

    [Fact]
    public void ProxyPropertiesAndEventsOfAnotherNamespaceNeedNoUsing()
    {
        Gen.Result r = Run(
            "public partial class Comp { [State] public partial Far.Away.Theme Theme { get; set; } public ElementRef<Far.Away.PickProxy> Pick { get; } = new(); " +
            "public void OnPick(Far.Away.PickArgs a) { } public int Last { get; set; } }",
            "<x-pick ref=\"{Pick}\" theme=\"{Theme}\" kind=\"{Far.Away.Holder.Inner.B}\" on:picked=\"OnPick\" on:chosen=\"{Last = e.Index}\"></x-pick>");
        Clean(r);
    }

    [Fact]
    public void ProxyEnumWrittenAsTextNeedsNoUsing()
    {
        Gen.Result r = Run(
            "public partial class Comp { }",
            "<x-pick theme=\"Dark\" kind=\"B\"></x-pick>");
        Clean(r);
        Assert.Contains("global::Far.Away.Theme.Dark", r.Source, StringComparison.Ordinal);
        Assert.Contains("global::Far.Away.Holder.Inner.B", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void EachItemOfAnotherNamespaceNeedsNoUsing()
    {
        Gen.Result r = Run(
            "public partial class Comp { [State] public partial System.Collections.Generic.List<Far.Away.Item> Items { get; set; } }",
            "<ul><template each=\"{Items}\" item=\"it\" key=\"{it.Name}\"><li>{it.Name}</li></template></ul>");
        Clean(r);
    }

    [Fact]
    public void TheHotReloadTableNamesTypesInFullToo()
    {
        Gen.Result r = Run(
            "public partial class Comp { [State] public partial Far.Away.Theme Theme { get; set; } [State] public partial Far.Away.Box<Far.Away.Item>? Boxed { get; set; } " +
            "public ElementRef<Far.Away.PickProxy> Pick { get; } = new(); public void OnPick(Far.Away.PickArgs a) { } }",
            "<x-pick ref=\"{Pick}\" theme=\"{Theme}\" on:picked=\"OnPick\"></x-pick>", hot: true);
        Clean(r);
        Assert.Contains("HotSupport", r.Source, StringComparison.Ordinal);
    }
}
