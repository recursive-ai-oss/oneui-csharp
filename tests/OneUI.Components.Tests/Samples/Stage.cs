using OneUI.Components;
using RecursiveAI.OneWebRuntime.Proxies;

// Stand-ins for what a script runtime provides: the attributes are matched by their metadata name, the proxy by its tag.
namespace RecursiveAI.OneWebRuntime.Proxies
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class JsElementAttribute(string tagName) : Attribute
    {
        public string TagName { get; } = tagName;
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Event | AttributeTargets.Method)]
    public sealed class JsNameAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class JsSlotAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }
}

namespace OneUI.Components.Tests.Samples
{
    public sealed class TimeEventArgs(double seconds) : EventArgs
    {
        public double Seconds { get; } = seconds;
    }

    public enum Mode
    {
        Loop,
        Once,
    }

    [JsElement("x-player")]
    [JsSlot("header")]
    public sealed class PlayerProxy
    {
        public string? Src { get; set; }

        public int? Volume { get; set; }

        public bool Muted { get; set; }

        [JsName("activeTab")]
        public string? Current { get; set; }

        public int? Limit { get; set; }

        public Mode Mode { get; set; }

        [JsName("time-changed")]
        public event Action<TimeEventArgs>? TimeChanged;

        public event Action? Ready;

        public int Subscribers => (TimeChanged?.GetInvocationList().Length ?? 0) + (Ready?.GetInvocationList().Length ?? 0);

        public void RaiseTime(double seconds) => TimeChanged?.Invoke(new TimeEventArgs(seconds));

        public void RaiseReady() => Ready?.Invoke();
    }

    /// <summary>What a script runtime would implement: one proxy per node.</summary>
    public sealed class ProxyHost : IElementProxyHost
    {
        public Dictionary<int, PlayerProxy> Players { get; } = new();

        /// <summary>When set, asking for a node it does not know yet throws, as a host that maps nodes to real elements would.</summary>
        public Func<int, bool>? Exists { get; set; }

        public object GetProxy(int node, string tag)
        {
            if (Exists is { } exists && !exists(node))
            {
                throw new InvalidOperationException("node " + node + " does not exist yet");
            }

            if (tag != "x-player")
            {
                throw new InvalidOperationException("no proxy for " + tag);
            }

            if (!Players.TryGetValue(node, out PlayerProxy? p))
            {
                Players[node] = p = new PlayerProxy();
            }

            return p;
        }
    }

    public partial class Stage
    {
        [State]
        public partial string Source { get; set; }

        [State]
        public partial int Volume { get; set; }

        [State]
        public partial double Seconds { get; set; }

        [State]
        public partial bool IsReady { get; set; }

        [State]
        public partial int? Cap { get; set; }

        [State]
        public partial int Raw { get; set; }

        public ElementRef<PlayerProxy> Player { get; } = new();

        private void OnTime(TimeEventArgs a) => Seconds = a.Seconds;
    }
}
