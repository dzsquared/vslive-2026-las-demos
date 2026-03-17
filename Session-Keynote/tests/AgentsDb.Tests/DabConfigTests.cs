using System.Text.Json;
using Xunit;

namespace AgentsDb.Tests;

public class DabConfigTests
{
    private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "dab-config.json");

    private static JsonDocument LoadConfig() => JsonDocument.Parse(File.ReadAllText(ConfigPath));

    [Fact]
    public void DabConfig_IsValidJson()
    {
        var text = File.ReadAllText(ConfigPath);
        var doc = JsonDocument.Parse(text);
        Assert.NotNull(doc);
    }

    [Fact]
    public void DabConfig_HasExpectedEntities()
    {
        using var doc = LoadConfig();
        var entities = doc.RootElement.GetProperty("entities");

        var names = new List<string>();
        foreach (var prop in entities.EnumerateObject())
            names.Add(prop.Name);

        Assert.Contains("Category", names);
        Assert.Contains("Product", names);
        Assert.Contains("SalesHistory", names);
        Assert.Equal(3, names.Count);
    }

    [Theory]
    [InlineData("Category", "dbo.Category")]
    [InlineData("Product", "dbo.Product")]
    [InlineData("SalesHistory", "dbo.SalesHistory")]
    public void DabConfig_EntitiesHaveCorrectSourceObjects(string entityName, string expectedSource)
    {
        using var doc = LoadConfig();
        var entity = doc.RootElement.GetProperty("entities").GetProperty(entityName);
        var source = entity.GetProperty("source").GetProperty("object").GetString();

        Assert.Equal(expectedSource, source);
    }

    [Fact]
    public void DabConfig_McpIsEnabled()
    {
        using var doc = LoadConfig();
        var mcp = doc.RootElement.GetProperty("runtime").GetProperty("mcp");
        Assert.True(mcp.GetProperty("enabled").GetBoolean());
    }

    [Theory]
    [InlineData("Category", new[] { "CategoryId", "Name" })]
    [InlineData("Product", new[] { "ProductId", "Name", "CategoryId", "Price", "Cost", "Inventory" })]
    [InlineData("SalesHistory", new[] { "Id", "ProductId", "SaleDate", "UnitsSold", "UnitPrice", "ReturnFlag" })]
    public void DabConfig_EntityFieldsMatchExpected(string entityName, string[] expectedFields)
    {
        using var doc = LoadConfig();
        var entity = doc.RootElement.GetProperty("entities").GetProperty(entityName);
        var fields = entity.GetProperty("fields");

        var fieldNames = new List<string>();
        foreach (var field in fields.EnumerateArray())
            fieldNames.Add(field.GetProperty("name").GetString()!);

        Assert.Equal(expectedFields.OrderBy(f => f), fieldNames.OrderBy(f => f));
    }

    [Fact]
    public void DabConfig_CategoryHasPrimaryKeyOnCategoryId()
    {
        using var doc = LoadConfig();
        var fields = doc.RootElement.GetProperty("entities").GetProperty("Category").GetProperty("fields");

        foreach (var field in fields.EnumerateArray())
        {
            var name = field.GetProperty("name").GetString();
            var isPk = field.GetProperty("primary-key").GetBoolean();

            if (name == "CategoryId")
                Assert.True(isPk, "CategoryId should be primary key");
            else
                Assert.False(isPk, $"{name} should not be primary key");
        }
    }

    [Theory]
    [InlineData("Category", "products", "many", "Product")]
    [InlineData("Product", "category", "one", "Category")]
    [InlineData("SalesHistory", "product", "one", "Product")]
    public void DabConfig_RelationshipsAreConsistent(
        string entityName, string relationshipName, string expectedCardinality, string expectedTarget)
    {
        using var doc = LoadConfig();
        var relationships = doc.RootElement
            .GetProperty("entities")
            .GetProperty(entityName)
            .GetProperty("relationships");

        var rel = relationships.GetProperty(relationshipName);
        Assert.Equal(expectedCardinality, rel.GetProperty("cardinality").GetString());
        Assert.Equal(expectedTarget, rel.GetProperty("target.entity").GetString());
    }

    [Fact]
    public void DabConfig_AllEntitiesAreReadOnlyAnonymous()
    {
        using var doc = LoadConfig();
        var entities = doc.RootElement.GetProperty("entities");

        foreach (var entity in entities.EnumerateObject())
        {
            var permissions = entity.Value.GetProperty("permissions");
            var first = permissions[0];
            Assert.Equal("anonymous", first.GetProperty("role").GetString());

            var actions = first.GetProperty("actions");
            Assert.Single(actions.EnumerateArray());
            Assert.Equal("read", actions[0].GetProperty("action").GetString());
        }
    }
}
