using System.Collections.ObjectModel;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public static class TypeExtensionsTests
{
    [Theory]
    [InlineData(typeof(IDictionary<string, int>), typeof(IDictionary<,>), typeof(IDictionary<string, int>))]
    [InlineData(typeof(IDictionary<string, int>), typeof(IEnumerable<>), typeof(IEnumerable<KeyValuePair<string, int>>))]
    [InlineData(typeof(Dictionary<string, int>), typeof(Dictionary<,>), typeof(Dictionary<string, int>))]
    [InlineData(typeof(Dictionary<string, int>), typeof(IReadOnlyDictionary<,>), typeof(IReadOnlyDictionary<string, int>))]
    [InlineData(typeof(CustomKeyedCollection), typeof(KeyedCollection<,>), typeof(KeyedCollection<string, Guid>))]
    [InlineData(typeof(CustomKeyedCollection), typeof(IEnumerable<>), typeof(IEnumerable<Guid>))]
    [InlineData(typeof(MultipleEnumerables), typeof(List<>), typeof(List<int>))]
    [InlineData(typeof(MultipleEnumerables), typeof(IEnumerable<>), typeof(IEnumerable<int>))]
    [InlineData(typeof(int[]), typeof(IEnumerable<>), typeof(IEnumerable<int>))]
    [InlineData(typeof(int?), typeof(Nullable<>), typeof(int?))]
    public static void IsConstructedFrom_ReturnsConstructedType_IfTypeMatches(Type type, Type genericType, Type expected)
    {
        Assert.True(type.IsConstructedFrom(genericType, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(typeof(int), typeof(IEnumerable<>))]
    [InlineData(typeof(object), typeof(List<>))]
    [InlineData(typeof(List<int>), typeof(IDictionary<,>))]
    [InlineData(typeof(List<int>), typeof(KeyedCollection<,>))]
    [InlineData(typeof(IList<int>), typeof(List<>))]
    [InlineData(typeof(List<>), typeof(List<>))]
    public static void IsConstructedFrom_ReturnsFalse_IfTypeDoesNotMatch(Type type, Type genericType)
    {
        Assert.False(type.IsConstructedFrom(genericType, out var actual));
        Assert.Null(actual);
    }

    [Fact]
    public static void IsOneOf_ReturnsCorrectValue()
    {
        Assert.True(typeof(int).IsOneOf(typeof(string), typeof(int)));
        Assert.False(typeof(int).IsOneOf(typeof(string), typeof(object)));
        Assert.False(typeof(int).IsOneOf());
    }

    [Fact]
    public static void IsAssignableToOneOf_ReturnsCorrectValue()
    {
        Assert.True(typeof(MemoryStream).IsAssignableToOneOf(typeof(string), typeof(Stream)));
        Assert.False(typeof(Stream).IsAssignableToOneOf(typeof(string), typeof(MemoryStream)));
        Assert.False(typeof(Stream).IsAssignableToOneOf());
    }

    private sealed class CustomKeyedCollection : KeyedCollection<string, Guid>
    {
        protected override string GetKeyForItem(Guid item) => item.ToString();
    }

    private sealed class MultipleEnumerables : List<int>, IEnumerable<string>
    {
        IEnumerator<string> IEnumerable<string>.GetEnumerator() => throw new NotImplementedException();
    }
}
