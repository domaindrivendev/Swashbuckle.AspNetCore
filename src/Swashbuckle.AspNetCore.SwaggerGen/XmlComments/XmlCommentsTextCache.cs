using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Xml.XPath;

namespace Swashbuckle.AspNetCore.SwaggerGen;

/// <summary>
/// Caches the humanized text of the nodes of an XML comments file. The comments do not change while the application
/// is running, but the same nodes are read for each document that is generated, and often many times for each one.
/// </summary>
internal sealed class XmlCommentsTextCache(SwaggerGeneratorOptions options)
{
    private readonly ConcurrentDictionary<XPathNavigator, string> _cache = new(NodeComparer.Instance);
    private readonly SwaggerGeneratorOptions _options = options;

    public string GetText(XPathNavigator node)
    {
        if (!_cache.TryGetValue(node, out var text))
        {
            text = XmlCommentsTextHelper.Humanize(node.InnerXml, _options?.XmlCommentEndOfLine);

            // A navigator is a cursor that its owner can move to another node, so use a copy as the key
            _cache.TryAdd(node.Clone(), text);
        }

        return text;
    }

    // Compares navigators by the node they are positioned on, rather than by reference
    private sealed class NodeComparer : IEqualityComparer<XPathNavigator>
    {
        public static readonly NodeComparer Instance = new();

        public bool Equals(XPathNavigator x, XPathNavigator y) => XPathNavigator.NavigatorComparer.Equals(x, y);

        public int GetHashCode([DisallowNull] XPathNavigator obj) => XPathNavigator.NavigatorComparer.GetHashCode(obj);
    }
}
