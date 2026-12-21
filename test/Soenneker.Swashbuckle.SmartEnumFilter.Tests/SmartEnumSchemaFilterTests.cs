using Ardalis.SmartEnum;
using Microsoft.OpenApi;
using Soenneker.Tests.HostedUnit;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Threading.Tasks;
using System.Threading;

namespace Soenneker.Swashbuckle.SmartEnumFilter.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class SmartEnumSchemaFilterTests : HostedUnitTest
{
    public SmartEnumSchemaFilterTests(Host host) : base(host)
    {
    }

    [Test]
    public async System.Threading.Tasks.Task RegisteredValuesAreSnapshottedAndReapplied()
    {
        string[] names = ["first", "second"];
        var map = new System.Collections.Generic.Dictionary<System.Type, System.Collections.Generic.IReadOnlyList<string>>
        {
            [typeof(string)] = names
        };
        var filter = new SmartEnumSchemaFilter(map);
        var context = new SchemaFilterContext(typeof(string), null!, new SchemaRepository(), null, null);
        names[0] = "changed";
        var schema = new OpenApiSchema();
        filter.Apply(schema, context);
        await Assert.That(schema.Enum![0]!.ToString()).IsEqualTo("first");
        schema.Enum.Clear();
        filter.Apply(schema, context);
        await Assert.That(schema.Enum!.Count).IsEqualTo(2);
    }

    [Test]
    public void Apply_should_ignore_schema_references()
    {
        var filter = new SmartEnumSchemaFilter();
        var schema = new OpenApiSchemaReference("RequestDataOptions", new OpenApiDocument(), "3.0");
        var context = new SchemaFilterContext(typeof(string), null!, new SchemaRepository(), null, null);

        filter.Apply(schema, context);
    }

    [Test]
    public async ValueTask Apply_should_use_smart_enum_names_instead_of_field_names(CancellationToken cancellationToken)
    {
        var filter = new SmartEnumSchemaFilter();
        var schema = new OpenApiSchema();
        var context = new SchemaFilterContext(typeof(TestStatus), null!, new SchemaRepository(), null, null);

        filter.Apply(schema, context);

        await Assert.That(schema.Enum).HasSingleItem();
        await Assert.That(schema.Enum![0]!.GetValue<string>()).IsEqualTo("in-progress");
    }

    private sealed class TestStatus : SmartEnum<TestStatus>
    {
        public static readonly TestStatus InProgress = new("in-progress", 1);

        private TestStatus(string name, int value) : base(name, value)
        {
        }
    }
}
