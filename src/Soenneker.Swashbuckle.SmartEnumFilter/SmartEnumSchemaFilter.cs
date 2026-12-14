using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Soenneker.Swashbuckle.SmartEnumFilter;

/// <summary>Maps enum-like model types to their string values in OpenAPI schemas.</summary>
public sealed class SmartEnumSchemaFilter : ISchemaFilter
{
    private static readonly ConditionalWeakTable<Type, FieldInfo[]> _fields = new();
    private static readonly FieldInfo[] _notEnum = new FieldInfo[0];
    private readonly Func<Type, FieldInfo[]>? _discover;
    private readonly Dictionary<Type, IReadOnlyList<string>>? _values;

    /// <summary>Discovers enum fields at runtime. Use explicit value registrations when trimming.</summary>
    [RequiresUnreferencedCode("Runtime schema discovery requires preserved enum fields. Supply an explicit type-to-values map.")]
    public SmartEnumSchemaFilter() => _discover = static type => _fields.GetValue(type, Discover);

    /// <summary>Uses statically registered schema values without reflection.</summary>
    public SmartEnumSchemaFilter(IReadOnlyDictionary<Type, IReadOnlyList<string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value.ToArray());
    }

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema mutable)
            return;

        List<JsonNode> entries;
        if (_values is not null)
        {
            if (!_values.TryGetValue(context.Type, out IReadOnlyList<string>? values))
                return;

            entries = new List<JsonNode>(values.Count);
            for (int i = 0; i < values.Count; i++)
                entries.Add(JsonValue.Create(values[i])!);
        }
        else
        {
            FieldInfo[] fields = _discover!(context.Type);
            if (ReferenceEquals(fields, _notEnum))
                return;

            entries = new List<JsonNode>(fields.Length);
            foreach (FieldInfo field in fields)
            {
                if (field.GetValue(null)?.ToString() is { } value)
                    entries.Add(JsonValue.Create(value)!);
            }
        }

        mutable.Type = JsonSchemaType.String;
        mutable.Enum = entries;
        mutable.Properties = null;
    }

    [RequiresUnreferencedCode("Runtime schema discovery requires preserved enum fields.")]
    private static FieldInfo[] Discover(Type type)
    {
        if (!IsTypeDerivedFromGenericType(type, typeof(Ardalis.SmartEnum.SmartEnum<>)) && !IsTypeDerivedFromGenericType(type, typeof(Ardalis.SmartEnum.SmartEnum<,>)))
            return _notEnum;
        return type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(field => field.FieldType == type)
            .ToArray();
    }

    private static bool IsTypeDerivedFromGenericType(Type? typeToCheck, Type genericType)
    {
        while (true)
        {
            if (typeToCheck == typeof(object))
            {
                return false;
            }

            if (typeToCheck == null)
            {
                return false;
            }

            if (typeToCheck.IsGenericType && typeToCheck.GetGenericTypeDefinition() == genericType)
            {
                return true;
            }

            typeToCheck = typeToCheck.BaseType;
        }
    }
}
