namespace Swashbuckle.AspNetCore.SwaggerGen;

public static class TypeExtensions
{
    public static bool IsOneOf(this Type type, params Type[] possibleTypes)
    {
        return Array.IndexOf(possibleTypes, type) >= 0;
    }

    public static bool IsAssignableTo(this Type type, Type baseType)
    {
        return baseType.IsAssignableFrom(type);
    }

    public static bool IsAssignableToOneOf(this Type type, params Type[] possibleBaseTypes)
    {
        foreach (var possibleBaseType in possibleBaseTypes)
        {
            if (possibleBaseType.IsAssignableFrom(type))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsConstructedFrom(this Type type, Type genericType, out Type constructedType)
    {
        for (var candidate = type; candidate != null; candidate = candidate.BaseType)
        {
            if (IsConstructedFromDefinition(candidate, genericType))
            {
                constructedType = candidate;
                return true;
            }
        }

        if (genericType.IsInterface)
        {
            foreach (var candidate in type.GetInterfaces())
            {
                if (IsConstructedFromDefinition(candidate, genericType))
                {
                    constructedType = candidate;
                    return true;
                }
            }
        }

        constructedType = null;
        return false;

        static bool IsConstructedFromDefinition(Type candidate, Type genericType)
            => candidate.IsConstructedGenericType && candidate.GetGenericTypeDefinition() == genericType;
    }

    public static bool IsReferenceOrNullableType(this Type type)
    {
        return !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
    }

    public static object GetDefaultValue(this Type type)
    {
        return type.IsValueType
            ? Activator.CreateInstance(type)
            : null;
    }

    public static Type[] GetInheritanceChain(this Type type)
    {
        if (type.IsInterface)
        {
            return type.GetInterfaces();
        }

        var inheritanceChain = new List<Type>();

        var current = type;
        while (current.BaseType != null)
        {
            inheritanceChain.Add(current.BaseType);
            current = current.BaseType;
        }

        return [.. inheritanceChain];
    }
}
