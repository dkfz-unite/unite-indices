using System.Linq.Expressions;
using System.Reflection;

namespace Unite.Indices.Search.Engine2;

/// <summary>
/// Builds property access expressions through navigation properties.
/// Collections are accessed by their elements with First(), which NEST resolves to the field path of the element.
/// </summary>
internal static class TypeNavigation
{
    private static readonly MethodInfo _firstMethod = GetFirstMethod();


    /// <summary>
    /// Accesses the property; for collections the first element.
    /// </summary>
    public static Expression Access(Expression instance, PropertyInfo property)
    {
        Expression expression = Expression.Property(instance, property);
        var elementType = GetCollectionElementType(property.PropertyType);

        return elementType != null
            ? Expression.Call(_firstMethod.MakeGenericMethod(elementType), expression)
            : expression;
    }

    /// <summary>
    /// Element type of a collection type, null for other types (including string).
    /// </summary>
    public static Type GetCollectionElementType(Type type)
    {
        if (type == typeof(string))
            return null;

        if (type.IsArray)
            return type.GetElementType();

        var enumerableType = GetEnumerableInterfaceType(type);
        if (enumerableType != null)
            return GetEnumerableElementType(enumerableType);

        return null;
    }

    private static Type GetEnumerableInterfaceType(Type type)
    {
        // GetInterfaces() of an interface type doesn't include the type itself (e.g. a property declared as IEnumerable<T>).
        if (IsGenericEnumerable(type))
            return type;

        return type.GetInterfaces().FirstOrDefault(IsGenericEnumerable);
    }

    private static bool IsGenericEnumerable(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>);
    }

    private static Type GetEnumerableElementType(Type type)
    {
        return type.GetGenericArguments()[0];
    }

    /// <summary>
    /// Simple value (number, text, date, ...), not a navigation object.
    /// </summary>
    public static bool IsValue(Type type)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;

        return valueType.IsPrimitive
            || valueType.IsEnum
            || valueType == typeof(string)
            || valueType == typeof(decimal)
            || valueType == typeof(DateTime)
            || valueType == typeof(DateTimeOffset)
            || valueType == typeof(Guid);
    }


    /// <summary>
    /// Enumerable.First&lt;T&gt;(IEnumerable&lt;T&gt;), resolved by the compiler as in "document => document.Specimens.First()",
    /// so new overloads in future .NET versions can't make the lookup ambiguous.
    /// </summary>
    private static MethodInfo GetFirstMethod()
    {
        Expression<Func<IEnumerable<object>, object>> first = source => source.First();

        return ((MethodCallExpression)first.Body).Method.GetGenericMethodDefinition();
    }
}
