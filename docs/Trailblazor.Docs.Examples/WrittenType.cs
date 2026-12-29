using System.Reflection;

namespace Trailblazor.Docs.Examples;

// Names a member's type with each ? its declaration has, from the flags the compiler stores: one for each part of the
// type, in order, where 2 means a ?. NullabilityInfo can't tell, since it reads an unconstrained type parameter as
// nullable whether or not it has one.
internal sealed class WrittenType
{
    private readonly byte[] _flags;
    private int _next;

    private WrittenType(IEnumerable<CustomAttributeData> attributes, MemberInfo? declaring) =>
        _flags = Flags(attributes, "NullableAttribute") ?? FlagsAround(declaring);

    // The type itself, such as a table's heading, with no ? on a reference type.
    public static string Name(Type type) => new WrittenType([], null).Name(type, null);

    public static string Name(PropertyInfo property)
    {
        var declared = Declared(property);
        return new WrittenType(declared.CustomAttributes, declared.DeclaringType)
            .Name(property.PropertyType, declared.PropertyType);
    }

    // A parameter of a method or an indexer, or the return value of a method.
    public static string Name(ParameterInfo parameter)
    {
        var member = Declared(parameter.Member);
        var declared = member switch
        {
            MethodInfo method when parameter.Position < 0 => method.ReturnParameter,
            MethodBase method => method.GetParameters()[parameter.Position],
            _ => ((PropertyInfo)member).GetMethod!.GetParameters()[parameter.Position],
        };
        return new WrittenType(declared.CustomAttributes, declared.Member)
            .Name(Unwrapped(parameter.ParameterType), Unwrapped(declared.ParameterType));
    }

    // type is declared with a generic base's type parameters filled in. A type that fills one in has no flags here, so
    // it gets no ? of its own.
    private string Name(Type type, Type? declared)
    {
        var mark = declared is not null && NextIsNullable(declared) ? "?" : "";
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return $"{Name(underlying, declared?.GetGenericArguments().FirstOrDefault())}?";
        }

        if (type.IsArray)
        {
            return $"{Name(type.GetElementType()!, declared?.GetElementType())}[]{mark}";
        }

        var name = ApiDocs.OwnName(type);
        if (!type.IsGenericType)
        {
            return name + mark;
        }

        var parts = declared is { IsGenericType: true } ? declared.GetGenericArguments() : null;
        var arguments = type.GetGenericArguments().Select((argument, index) => Name(argument, parts?[index]));
        return $"{name}<{string.Join(", ", arguments)}>{mark}";
    }

    // A value type that isn't generic has no flag, and neither has the Nullable<T> around one that's nullable. A single
    // flag stands for every part.
    private bool NextIsNullable(Type declared)
    {
        if (declared is { IsValueType: true, IsGenericType: false, IsGenericParameter: false }
            || Nullable.GetUnderlyingType(declared) is not null)
        {
            return false;
        }

        return (_flags.Length == 1 ? _flags[0] : _flags.ElementAtOrDefault(_next++)) == 2;
    }

    private static T Declared<T>(T member)
        where T : MemberInfo => member.DeclaringType is { IsGenericType: true } type
            ? (T)type.GetGenericTypeDefinition().GetMemberWithSameMetadataDefinitionAs(member) : member;

    // An out parameter's type is a reference to the type it hands back.
    private static Type Unwrapped(Type type) => type.IsByRef ? type.GetElementType()! : type;

    // Without flags of its own, a member has those of the nearest method or type around it that has any.
    private static byte[] FlagsAround(MemberInfo? declaring) => declaring is null ? []
        : Flags(declaring.CustomAttributes, "NullableContextAttribute") ?? FlagsAround(declaring.DeclaringType);

    private static byte[]? Flags(IEnumerable<CustomAttributeData> attributes, string name) => attributes
        .Where(attribute => attribute.AttributeType.Name == name)
        .Select(attribute => attribute.ConstructorArguments[0].Value switch
        {
            byte every => [every],
            // What WebAssembly's runtime gives for an array, where the desktop's gives an argument for each byte.
            byte[] flags => flags,
            IEnumerable<CustomAttributeTypedArgument> flags => flags.Select(flag => (byte)flag.Value!).ToArray(),
            var other => throw new InvalidOperationException($"{name} holds a {other?.GetType()}."),
        })
        .FirstOrDefault();
}
