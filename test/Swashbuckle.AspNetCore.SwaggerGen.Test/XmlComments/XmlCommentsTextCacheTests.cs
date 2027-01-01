using System.Xml.XPath;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public static class XmlCommentsTextCacheTests
{
    [Fact]
    public static void GetText_ReusesCachedText_ForSameNode()
    {
        var options = new SwaggerGeneratorOptions { XmlCommentEndOfLine = "\n" };
        var target = new XmlCommentsTextCache(options);

        var node = CreateNavigator("<doc><summary>First\nsummary</summary><summary>Second\nsummary</summary></doc>");
        var first = node.Clone();

        Assert.Equal("First\nsummary", target.GetText(node));

        // Only text that is not already cached uses the new value
        options.XmlCommentEndOfLine = "\r\n";

        Assert.True(node.MoveToNext());

        Assert.Equal("First\nsummary", target.GetText(first));
        Assert.Equal("Second\r\nsummary", target.GetText(node));
    }

    [Fact]
    public static void GetText_ReturnsTextForEachNode_IfNavigatorIsMoved()
    {
        var target = new XmlCommentsTextCache(new SwaggerGeneratorOptions());
        var node = CreateNavigator("<doc><summary>First</summary><summary>Second</summary></doc>");

        for (int i = 0; i < 2; i++)
        {
            Assert.Equal("First", target.GetText(node));
            Assert.True(node.MoveToNext());

            Assert.Equal("Second", target.GetText(node));
            Assert.True(node.MoveToPrevious());
        }
    }

    [Fact]
    public static void GetText_UsesDefaultEndOfLine_IfNoOptions()
    {
        var target = new XmlCommentsTextCache(null);
        var node = CreateNavigator("<doc><summary>First\nsummary</summary></doc>");

        Assert.Equal($"First{Environment.NewLine}summary", target.GetText(node));
    }

    private static XPathNavigator CreateNavigator(string xml)
    {
        using var reader = new StringReader(xml);
        var navigator = new XPathDocument(reader).CreateNavigator();

        Assert.True(navigator.MoveToFirstChild());
        Assert.True(navigator.MoveToFirstChild());

        return navigator;
    }
}
