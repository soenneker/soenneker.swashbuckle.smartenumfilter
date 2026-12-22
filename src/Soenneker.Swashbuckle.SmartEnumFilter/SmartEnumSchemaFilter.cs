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
    private readonly Dictionary<Type, string[]>? _values;

    /// <summary>Discovers enum fields at runtime. Use explicit value registrations when trimming.</summary>
    [RequiresUnreferencedCode("Runtime schema discovery requires preserved enum fields. Supply an explicit type-to-values map.")]
    public SmartEnumSchemaFilter() => _discover = static type =>
        _fields.TryGetValue(type, out FieldInfo[]? fields) ? fields : _fields.GetValue(type, Discover);

    /// <summary>Uses statically registered schema values without reflection.</summary>
    public SmartEnumSchemaFilter(IReadOnlyDictionary<Type, IReadOnlyList<string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.GetType() == typeof(Dictionary<Type, IReadOnlyList<string>>))
        {
            _values = new Dictionary<Type, string[]>(values.Count);
            foreach (var pair in (Dictionary<Type, IReadOnlyList<string>>)values)
                _values.Add(pair.Key, pair.Value.ToArray());
        }
        else
            _values = values.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray());
    }

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema mutable)
            return;

        List<JsonNode> entries;
        if (_values is not null)
        {
            if (!_values.TryGetValue(context.Type, out string[]? values))
                return;

            entries = new List<JsonNode>(values.Length);
            for (int i = 0; i < values.Length; i++)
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
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            if (!current.IsGenericType)
                continue;

            Type definition = current.GetGenericTypeDefinition();
            if (definition == typeof(Ardalis.SmartEnum.SmartEnum<>) || definition == typeof(Ardalis.SmartEnum.SmartEnum<,>))
            {
                FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
                int firstOther = 0;
                while (firstOther < fields.Length && fields[firstOther].FieldType == type)
                    firstOther++;
                if (firstOther == fields.Length)
                    return fields;

                int count = firstOther;
                for (int i = firstOther + 1; i < fields.Length; i++)
                {
                    if (fields[i].FieldType == type)
                        count++;
                }

                if (count == 0)
                    return [];

                var matches = new FieldInfo[count];
                fields.AsSpan(0, firstOther).CopyTo(matches);
                int index = firstOther;
                for (int i = firstOther + 1; index < count; i++)
                {
                    if (fields[i].FieldType == type)
                        matches[index++] = fields[i];
                }

                return matches;
            }
        }

        return _notEnum;
    }
}
