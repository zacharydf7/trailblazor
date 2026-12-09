using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Docs.Examples;

// One of an enum's values, as listed under a parameter of that enum type.
public sealed record ApiValue(string Name, string Description, bool Default);

// Name is how the table shows the member, such as a method's signature, and ShortName its own name, such as
// RefreshAsync. Id is its anchor on its page; a description may link to another table as [text](path#id).
public sealed record ApiMember(string Name, string ShortName, string Type, string Default, string Description,
    bool Required, string Id, IReadOnlyList<ApiValue> Values);

// A method's or a property's Type is what it returns, and an enum value's its number; only a group of settable values
// has defaults. A group with no TypeHeading has no types to show.
public sealed record ApiGroup(string Name, IReadOnlyList<ApiMember> Members, bool Defaults,
    string? TypeHeading = "Type");

public sealed record ApiType(string Name, string Id, string Summary, IReadOnlyList<ApiGroup> Groups)
{
    public IReadOnlyList<ApiMember> Members => [.. Groups.SelectMany(group => group.Members)];
}

// Builds the docs site's API tables from the library's types and its XML documentation.
public static partial class ApiDocs
{
    private static readonly Lazy<IReadOnlyDictionary<string, XElement>> Summaries = new(LoadSummaries);

    // Each type with a table, in the order the docs list them, and the page that holds its table.
    private static readonly Lazy<IReadOnlyList<(Type Type, string Path)>> Tables = new(() => [.. ExampleCatalog.All
        .SelectMany(example => example.Api.Select(type => (type, path: $"components/{example.Name}/api")))
        .Concat(GuideCatalog.All.SelectMany(guide => guide.Api.Select(type => (type, path: guide.Path))))
        .DistinctBy(page => page.type)]);

    // Where each type with a table lives, so a cross-reference to it can link there.
    private static readonly Lazy<IReadOnlyDictionary<Type, string>> Pages =
        new(() => Tables.Value.ToDictionary(table => table.Type, table => table.Path));

    // Methods every component has, which a component's Methods table leaves out.
    private static readonly HashSet<string> SharedComponentMethods = ["SetParametersAsync", "Dispose", "DisposeAsync"];

    // Blazor's own members that a component inherits, as TbErrorBoundary does, whose XML documentation isn't embedded.
    private static readonly Dictionary<string, string> BlazorMembers = new()
    {
        ["P:Microsoft.AspNetCore.Components.ErrorBoundaryBase.ChildContent"] =
            "The content, shown until a component inside it throws.",
        ["P:Microsoft.AspNetCore.Components.ErrorBoundaryBase.ErrorContent"] = "Shown in place of the content once "
            + "it catches an error, given the exception. Without it, the boundary shows its own message.",
        ["P:Microsoft.AspNetCore.Components.ErrorBoundaryBase.MaximumErrorCount"] = "The most errors it catches. "
            + "Past that, the next error is treated as fatal, as an uncaught error is: Blazor's error UI shows, and on "
            + "Blazor Server the circuit ends. Recover() starts the count over.",
        ["M:Microsoft.AspNetCore.Components.ErrorBoundaryBase.Recover"] =
            "Shows the content again after an error, as the Retry button does; OnRecovered runs once it has.",
    };

    private static readonly Dictionary<Type, string> Aliases = new()
    {
        [typeof(bool)] = "bool",
        [typeof(int)] = "int",
        [typeof(long)] = "long",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(string)] = "string",
        [typeof(object)] = "object",
        [typeof(void)] = "void",
    };

    // A component lists its parameters, apart from Class, Style and attributes, which every component takes, in
    // Parameters, Content and Events groups, each with its required parameters first, then the public properties of
    // its own that aren't parameters, such as a layout to save, then its own methods. A type a caller makes, such as
    // options or a controller, lists the properties it sets with their defaults, then its read-only properties, events
    // and methods. A service interface, or a handle the library hands out, which has no constructor to call, lists its
    // properties, events and methods, leaving out the accessor methods the compiler makes for the first two. An enum
    // lists its values, with their numbers unless they're just 0, 1, 2 and so on.
    public static ApiType Describe(Type type)
    {
        var id = IdOf(type);
        if (type.IsEnum)
        {
            var values = EnumFields(type).Select(field => new ApiMember(field.Name, field.Name,
                $"{field.GetRawConstantValue()}", "", Summary($"F:{DocId(type)}.{field.Name}"), false,
                Anchor(id, field.Name), [])).ToList();
            var counted = values.Index().All(value => value.Item.Type == $"{value.Index}");
            return new(TypeName(type), id, Summary($"T:{type.FullName}"),
                Groups(new ApiGroup("Values", values, false, counted ? null : "Number")));
        }

        var component = type.IsAssignableTo(typeof(IComponent));
        if (type.IsInterface || (!component && !type.IsValueType && type.GetConstructor(Type.EmptyTypes) is null))
        {
            var context = new NullabilityInfoContext();
            return new(TypeName(type), id, Summary($"T:{type.FullName}"), Groups(
                new("Properties", Properties(type.GetProperties(), context, id), false),
                new("Events", Events(type, id), false), new("Methods", OwnMethods(type, id), false)));
        }

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => component
                ? property.IsDefined(typeof(ParameterAttribute)) && property.DeclaringType != typeof(TbComponentBase)
                : property.SetMethod is { IsPublic: true })
            .OrderByDescending(property => property.IsDefined(typeof(EditorRequiredAttribute)))
            .ThenBy(property => Depth(property.DeclaringType!))
            .ThenBy(property => property.MetadataToken)
            .ToList();
        var defaults = CreateForDefaults(type);
        var members = properties.Select(property => (property, member: Member(property, defaults, id))).ToList();
        if (!component)
        {
            var context = new NullabilityInfoContext();
            return new(TypeName(type), id, Summary($"T:{type.FullName}"), Groups(
                new("Properties", [.. members.Select(pair => pair.member)], true),
                new("Read-only properties", Properties(type.GetProperties()
                    .Where(property => property.SetMethod is not { IsPublic: true }), context, id), false),
                new("Events", Events(type, id), false), new("Methods", OwnMethods(type, id), false)));
        }

        var nullability = new NullabilityInfoContext();
        return new(TypeName(type), id, Summary($"T:{type.FullName}"), Groups(
            new("Parameters", Kind(members, KindOf.Value), true),
            new("Content", Kind(members, KindOf.Content), false),
            new("Events", Kind(members, KindOf.Event), false),
            new("Properties", Properties(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => !property.IsDefined(typeof(ParameterAttribute))
                    && property.DeclaringType != typeof(TbComponentBase)), nullability, id), false),
            new("Methods", Methods(type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => (method.DeclaringType!.IsAssignableTo(typeof(TbComponentBase))
                        || BlazorMembers.ContainsKey($"M:{method.DeclaringType.FullName}.{method.Name}"))
                    && !SharedComponentMethods.Contains(method.Name)), id), false),
            new("For derived classes", type.IsAbstract ? Protected(type, nullability, id) : [], false)));
    }

    // An abstract base such as TbDialogContent is used through the protected members a derived class reads or
    // overrides; those that ComponentBase declares belong to Blazor, even where the library overrides them.
    private static IReadOnlyList<ApiMember> Protected(Type type, NullabilityInfoContext nullability, string id)
    {
        const BindingFlags declared = BindingFlags.NonPublic | BindingFlags.Instance;
        static bool Ours(MemberInfo member) => member.DeclaringType!.Assembly == typeof(TbComponentBase).Assembly;
        static bool Inherited(MethodInfo? method) => method is { IsFamily: true } or { IsFamilyOrAssembly: true };
        return
        [
            .. type.GetProperties(declared).Where(property => Inherited(property.GetMethod) && Ours(property))
                .OrderBy(property => property.MetadataToken)
                .Select(property => InterfaceProperty(property, nullability, id)),
            .. Methods(type.GetMethods(declared)
                .Where(method => Inherited(method) && Ours(method.GetBaseDefinition())), id),
        ];
    }

    /// <summary>A type's anchor on its page, such as "tbtreeview" for TbTreeView&lt;TItem, TKey&gt;.</summary>
    public static string IdOf(Type type) => type.Name.Split('`')[0].ToLowerInvariant();

    private static IReadOnlyList<ApiGroup> Groups(params ApiGroup[] groups) =>
        [.. groups.Where(group => group.Members.Count > 0)];

    private enum KindOf { Value, Content, Event }

    private static IReadOnlyList<ApiMember> Kind(List<(PropertyInfo Property, ApiMember Member)> members,
        KindOf kind) =>
        [.. members.Where(pair => KindOfType(pair.Property.PropertyType) == kind).Select(pair => pair.Member)];

    private static KindOf KindOfType(Type type) => type switch
    {
        _ when type == typeof(RenderFragment) => KindOf.Content,
        { IsGenericType: true } when type.GetGenericTypeDefinition() == typeof(RenderFragment<>) => KindOf.Content,
        _ when type == typeof(EventCallback) => KindOf.Event,
        { IsGenericType: true } when type.GetGenericTypeDefinition() == typeof(EventCallback<>) => KindOf.Event,
        _ => KindOf.Value,
    };

    private static string Anchor(string type, string member) => $"{type}-{member.ToLowerInvariant()}";

    // Properties every attribute has, such as TypeId, aren't the library's API.
    private static IReadOnlyList<ApiMember> Properties(IEnumerable<PropertyInfo> properties,
        NullabilityInfoContext context, string id) =>
        [.. properties.Where(property => property.DeclaringType!.Assembly != typeof(object).Assembly)
            .OrderBy(property => Depth(property.DeclaringType!)).ThenBy(property => property.MetadataToken)
            .Select(property => InterfaceProperty(property, context, id))];

    private static IReadOnlyList<ApiMember> Events(Type type, string id) =>
        [.. type.GetEvents().OrderBy(eventInfo => eventInfo.MetadataToken)
            .Select(eventInfo => new ApiMember($"event {eventInfo.Name}", eventInfo.Name,
                TypeName(eventInfo.EventHandlerType!), "",
                Summary($"E:{DocId(Definition(eventInfo.DeclaringType!))}.{eventInfo.Name}"), false,
                Anchor(id, eventInfo.Name), []))];

    // Methods every object or value has aren't the library's API, nor are a record's Equals, ToString and
    // Deconstruct, which come from the compiler.
    private static IReadOnlyList<ApiMember> OwnMethods(Type type, string id) =>
        Methods(type.GetMethods().Where(method => method.DeclaringType!.Assembly != typeof(object).Assembly
            && !method.IsDefined(typeof(CompilerGeneratedAttribute))
            && method.Name is not (nameof(Equals) or nameof(GetHashCode))), id);

    private static IReadOnlyList<ApiMember> Methods(IEnumerable<MethodInfo> methods, string id)
    {
        var listed = methods.Where(method => !method.IsSpecialName).ToList();
        var seen = new Dictionary<string, int>();
        return [.. listed.OrderBy(method => Depth(method.DeclaringType!)).ThenBy(method => method.MetadataToken)
            .Select(method =>
            {
                // When overloads also share a type parameter count, the later ones' row ids get -2, -3 and so on.
                var key = MethodKey(method.Name, method.GetGenericArguments().Length, listed);
                var count = seen[key] = seen.GetValueOrDefault(key) + 1;
                return Method(method, Anchor(id, count == 1 ? key : $"{key}-{count}"));
            })];
    }

    // Overloads that differ in their type parameter count share a name, so their row ids add the count.
    private static string MethodKey(string name, int arity, IEnumerable<MethodInfo> methods) =>
        methods.Any(method => method.Name == name && !method.IsSpecialName
            && method.GetGenericArguments().Length != arity) ? $"{name}-{arity}" : name;

    private static ApiMember Member(PropertyInfo property, object defaults, string type)
    {
        var name = TypeName(property.PropertyType, new NullabilityInfoContext().Create(property));
        // A generic component's defaults come from its instance made with object, so read through that type.
        var value = FormatDefault(defaults.GetType().GetProperty(property.Name)!.GetValue(defaults));
        return new(property.Name, property.Name, name, value, Summary(property),
            property.IsDefined(typeof(EditorRequiredAttribute)), Anchor(type, property.Name),
            Values(property.PropertyType, value));
    }

    private static IReadOnlyList<ApiValue> Values(Type type, string value)
    {
        var options = Nullable.GetUnderlyingType(type) ?? type;
        return options.IsEnum
            ? [.. EnumFields(options).Select(field => new ApiValue(field.Name,
                Summary($"F:{DocId(options)}.{field.Name}"), value == $"{options.Name}.{field.Name}"))]
            : [];
    }

    private static IEnumerable<FieldInfo> EnumFields(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(field => field.MetadataToken);

    // An indexer shows as this[...], and its summary is found by its parameter types, as a method's is.
    private static ApiMember InterfaceProperty(PropertyInfo property, NullabilityInfoContext context, string owner)
    {
        var index = property.GetIndexParameters();
        var type = TypeName(property.PropertyType, context.Create(property));
        if (index.Length == 0)
        {
            var accessors = property.SetMethod is { IsPublic: true } ? "get; set;" : "get;";
            return new($"{property.Name} {{ {accessors} }}", property.Name, type, "", Summary(property), false,
                Anchor(owner, property.Name), []);
        }

        var signature = string.Join(", ", index.Select(parameter => Parameter(parameter, context)));
        var types = string.Join(',', index.Select(parameter => DocId(parameter.ParameterType)));
        return new($"this[{signature}] {{ get; }}", "this", type, "",
            Summary($"P:{DocId(property.DeclaringType!)}.{property.Name}({types})"), false, Anchor(owner, "this"), []);
    }

    /// <summary>The plain-text summary the XML documentation gives a property, such as a built-in palette.</summary>
    public static string Describe(PropertyInfo property) => Summary(property, links: false);

    private static ApiMember Method(MethodInfo method, string id)
    {
        var context = new NullabilityInfoContext();
        var parameters = method.GetParameters();
        var signature = string.Join(", ", parameters.Select(parameter => Parameter(parameter, context)));
        var types = parameters.Length == 0 ? ""
            : $"({string.Join(',', parameters.Select(parameter => DocId(parameter.ParameterType)))})";
        // The XML documentation counts a generic method's type parameters after two backticks, such as Show``2.
        var arguments = method.GetGenericArguments();
        var (shown, name) = arguments.Length == 0 ? (method.Name, method.Name)
            : ($"{method.Name}<{string.Join(", ", arguments.Select(argument => argument.Name))}>",
                $"{method.Name}``{arguments.Length}");
        var summary = Summary($"M:{DocId(Definition(method.DeclaringType!))}.{name}{types}");
        if (summary.Length == 0)
        {
            // An override with no summary of its own, such as a field's FocusAsync, has its base's.
            summary = Summary($"M:{DocId(Definition(method.GetBaseDefinition().DeclaringType!))}.{name}{types}");
        }

        return new($"{shown}({signature})", method.Name,
            TypeName(method.ReturnType, context.Create(method.ReturnParameter)), "", summary, false, id, []);
    }

    private static string Parameter(ParameterInfo parameter, NullabilityInfoContext context)
    {
        // An out parameter's type is a reference to the type it hands back.
        var text = parameter.IsOut
            ? $"out {TypeName(parameter.ParameterType.GetElementType()!, context.Create(parameter))} {parameter.Name}"
            : $"{TypeName(parameter.ParameterType, context.Create(parameter))} {parameter.Name}";
        if (!parameter.HasDefaultValue)
        {
            return text;
        }

        // A struct's default, such as a CancellationToken's, also reads as null.
        var isStruct = parameter.ParameterType.IsValueType && Nullable.GetUnderlyingType(parameter.ParameterType) is null;
        var value = parameter.DefaultValue is { } given ? FormatDefault(given) : isStruct ? "default" : "null";
        return $"{text} = {value}";
    }

    // The type as the XML documentation names it: a generic type itself keeps its arity, as DialogReference`1, a use
    // of one has its type arguments in braces, and a type parameter is its position, after two backticks for a
    // method's and one for a type's.
    private static string DocId(Type type) => type switch
    {
        { IsByRef: true } => $"{DocId(type.GetElementType()!)}@",
        { IsGenericMethodParameter: true } => $"``{type.GenericParameterPosition}",
        { IsGenericTypeParameter: true } => $"`{type.GenericParameterPosition}",
        { IsGenericTypeDefinition: true } => type.FullName!.Replace('+', '.'),
        { IsGenericType: true } => $"{type.Namespace}.{type.Name[..type.Name.IndexOf('`')]}"
            + $"{{{string.Join(',', type.GetGenericArguments().Select(DocId))}}}",
        _ => type.FullName!.Replace('+', '.'),
    };

    // Bases come first, so a field lists its value and label before the parameters of its own kind.
    private static int Depth(Type type) => type.BaseType is null ? 0 : 1 + Depth(type.BaseType);

    // A component whose type arguments depend on each other, so object can't stand in for all of them.
    private static readonly Dictionary<Type, Type> Closed = new()
    {
        [typeof(TbDialogContentHost<,>)] = typeof(TbDialogContentHost<RenameDialog, string>),
        // An abstract base is read through a class that derives from it.
        [typeof(TbDialogContent<>)] = typeof(RenameDialog),
        [typeof(TbFieldBase<>)] = typeof(AppColorField),
    };

    // Generic components are made concrete with object, or int where the type must be a struct, since their defaults
    // don't depend on the type argument.
    private static object CreateForDefaults(Type type)
    {
        var concrete = Closed.TryGetValue(type, out var closed) ? closed
            : type.IsGenericTypeDefinition
                ? type.MakeGenericType([.. type.GetGenericArguments().Select(argument =>
                    argument.GenericParameterAttributes.HasFlag(
                        GenericParameterAttributes.NotNullableValueTypeConstraint) ? typeof(int) : typeof(object))])
                : type;
        return Activator.CreateInstance(concrete)!;
    }

    private static string FormatDefault(object? value) => value switch
    {
        bool flag => flag ? "true" : "false",
        string text => $"\"{text}\"",
        Enum option => $"{option.GetType().Name}.{option}".Replace(", ", $" | {option.GetType().Name}.",
            StringComparison.Ordinal),
        TimeSpan span => span.ToString(),
        GridSpan span => span.ToString(),
        TimeOnly time => time.ToString("HH:mm", CultureInfo.InvariantCulture),
        int or long or float or double or decimal => Convert.ToString(value, CultureInfo.InvariantCulture)!,
        IEnumerable items => FormatList([.. items.Cast<object?>().Select(FormatDefault)]),
        // A callback, a fragment or an object has no default worth showing.
        _ => "",
    };

    // A list of objects with no text of their own is left out, as one of them would be.
    private static string FormatList(IReadOnlyList<string> items) =>
        items.Contains("") ? "" : $"[{string.Join(", ", items)}]";

    // With nullability, a reference type marked nullable gets a ?, here or in a type argument.
    public static string TypeName(Type type, NullabilityInfo? nullability = null)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return $"{TypeName(underlying)}?";
        }

        var mark = nullability?.ReadState == NullabilityState.Nullable ? "?" : "";
        if (Aliases.TryGetValue(type, out var alias))
        {
            return alias + mark;
        }

        if (!type.IsGenericType)
        {
            return type.Name + mark;
        }

        var name = type.Name[..type.Name.IndexOf('`')];
        var arguments = type.GetGenericArguments().Select((argument, index) =>
            TypeName(argument, nullability?.GenericTypeArguments[index]));
        return $"{name}<{string.Join(", ", arguments)}>{mark}";
    }

    private static string Summary(PropertyInfo property, bool links = true) =>
        Summary($"P:{Definition(property.DeclaringType!).FullName}.{property.Name}", links);

    // A member a generic base declares is documented on the base's definition, such as TbFieldBase`1.
    private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    private static string Summary(string member, bool links = true) =>
        Summaries.Value.TryGetValue(member, out var summary) ? Text(summary, links)
            : BlazorMembers.GetValueOrDefault(member, "");

    // Turns a summary into text: a cref shows its own text, or else its last two names, such as Variant.Outlined, and
    // links to its table when it has one.
    private static string Text(XElement summary, bool links)
    {
        var parts = summary.Nodes().Select(node => node switch
        {
            XText text => text.Value,
            XElement { Name.LocalName: "see" } see when see.Attribute("cref") is { } cref =>
                CrefText(see.Value.Trim() is { Length: > 0 } own ? own : ShortName(cref.Value), cref.Value, links),
            XElement { Name.LocalName: "see" } see => see.Attribute("langword")?.Value ?? see.Value,
            XElement { Name.LocalName: "paramref" or "typeparamref" } reference =>
                reference.Attribute("name")?.Value ?? "",
            XElement element => element.Value,
            _ => "",
        });
        return Whitespace().Replace(string.Concat(parts), " ").Trim();
    }

    private static string CrefText(string text, string cref, bool links) =>
        links && LinkOf(cref) is { } link ? $"[{text}]({link})" : text;

    // A type's table, or a member's row in it, on the API page that lists the type.
    private static string? LinkOf(string cref)
    {
        var name = cref[2..].Split('(')[0];
        var member = cref.StartsWith("T:", StringComparison.Ordinal) ? null : name[(name.LastIndexOf('.') + 1)..];
        var owner = Tabled(OwnerOf(cref));
        if (owner is null || !Pages.Value.TryGetValue(owner, out var page))
        {
            return null;
        }

        if (member is null)
        {
            return $"{page}#{IdOf(owner)}";
        }

        var arity = member.Contains('`', StringComparison.Ordinal) ? int.Parse(member[(member.LastIndexOf('`') + 1)..],
            CultureInfo.InvariantCulture) : 0;
        var key = MethodKey(Arity().Replace(member, ""), arity, owner.GetMethods());
        return $"{page}#{IdOf(owner)}-{key.ToLowerInvariant()}";
    }

    // The type a cref names, or whose member it names.
    private static Type? OwnerOf(string cref)
    {
        var name = cref[2..].Split('(')[0];
        return typeof(TbComponentBase).Assembly.GetType(cref.StartsWith("T:", StringComparison.Ordinal) ? name
            : name[..name.LastIndexOf('.')]);
    }

    // A base without a table of its own, such as TbColumnBase`1, is read in the table of the first type the docs list
    // that derives from it, such as TbColumn.
    private static Type? Tabled(Type? type) => type is null || Pages.Value.ContainsKey(type) ? type
        : Tables.Value.Select(table => table.Type)
            .FirstOrDefault(tabled => tabled.BaseType is { } parent && Definition(parent) == type) ?? type;

    // A member of a base without a table is named for the type whose table holds it, such as TbColumn.Filterable.
    private static string ShortName(string cref)
    {
        var names = cref[(cref.IndexOf(':') + 1)..].Split('(')[0].Split('.');
        if (!cref.StartsWith("T:", StringComparison.Ordinal) && OwnerOf(cref) is { } owner
            && Tabled(owner) is { } tabled && tabled != owner)
        {
            names[^2] = tabled.Name;
        }

        var name = cref.StartsWith("T:", StringComparison.Ordinal) ? names[^1] : string.Join('.', names[^2..]);
        return Arity().Replace(name, "");
    }

    private static IReadOnlyDictionary<string, XElement> LoadSummaries()
    {
        var assembly = typeof(ApiDocs).Assembly;
        return new[] { "Api/Trailblazor.xml", "Api/Trailblazor.PdfViewer.xml" }
            .SelectMany(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)
                    ?? throw new InvalidOperationException($"The library's XML documentation, {name}, isn't embedded.");
                return XDocument.Load(stream).Descendants("member").ToList();
            })
            .Where(member => member.Element("summary") is not null)
            .ToDictionary(member => (string)member.Attribute("name")!, member => member.Element("summary")!);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"`+\d+")]
    private static partial Regex Arity();
}
