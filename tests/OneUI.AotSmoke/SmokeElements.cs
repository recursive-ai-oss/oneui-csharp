using OneUI.Components;

namespace RecursiveAI.OneWebRuntime.Proxies
{
    // Stand-ins for the attributes a script runtime defines; the markup compiler matches them by name only.
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class JsElementAttribute(string tagName) : Attribute
    {
        public string TagName { get; } = tagName;
    }
}

namespace OneUI.AotSmoke
{
    [RecursiveAI.OneWebRuntime.Proxies.JsElement("x-meter")]
    public sealed class MeterProxy
    {
        public int? Level { get; set; }

        public event Action<int>? Changed;

        public void Raise(int level) => Changed?.Invoke(level);
    }

    public sealed class MeterHost : IElementProxyHost
    {
        public MeterProxy Proxy { get; } = new();

        public object GetProxy(int node, string tag) => Proxy;
    }

    /// <summary>Uses a typed custom element and an untyped one, for the ahead-of-time smoke run.</summary>
    public partial class SmokeElements
    {
        [State]
        public partial int Level { get; set; }

        [State]
        public partial int Seen { get; set; }

        public ElementRef<MeterProxy> Meter { get; } = new();
    }
}
