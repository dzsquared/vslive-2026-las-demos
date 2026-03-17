using System.Text.Json;
using AgentsDb.Tests.Fixtures;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AgentsDb.Tests;

[Collection("Database")]
public class DabConfigSchemaAlignmentTests
{
    private readonly DatabaseFixture _db;
    private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "dab-config.json");

    public DabConfigSchemaAlignmentTests(DatabaseFixture db) => _db = db;

    [Fact]
    public async Task DabEntities_MapToRealTables()
    {
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(ConfigPath));
        var entities = doc.RootElement.GetProperty("entities");

        await using var conn = await _db.CreateOpenConnectionAsync();

        foreach (var entity in entities.EnumerateObject())
        {
            var sourceObject = entity.Value.GetProperty("source").GetProperty("object").GetString()!;

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT OBJECT_ID(@name)";
            cmd.Parameters.Add(new SqlParameter("@name", sourceObject));

            var result = await cmd.ExecuteScalarAsync();
            Assert.False(result is null or DBNull,
                $"DAB entity '{entity.Name}' references '{sourceObject}' which does not exist in the database");
        }
    }

    [Fact]
    public async Task DabFields_MapToRealColumns()
    {
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(ConfigPath));
        var entities = doc.RootElement.GetProperty("entities");

        await using var conn = await _db.CreateOpenConnectionAsync();

        foreach (var entity in entities.EnumerateObject())
        {
            var sourceObject = entity.Value.GetProperty("source").GetProperty("object").GetString()!;
            var fields = entity.Value.GetProperty("fields");

            foreach (var field in fields.EnumerateArray())
            {
                var fieldName = field.GetProperty("name").GetString()!;

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT COUNT(*)
                    FROM sys.columns
                    WHERE object_id = OBJECT_ID(@table) AND name = @column";
                cmd.Parameters.Add(new SqlParameter("@table", sourceObject));
                cmd.Parameters.Add(new SqlParameter("@column", fieldName));

                var count = (int)(await cmd.ExecuteScalarAsync())!;
                Assert.True(count == 1,
                    $"DAB entity '{entity.Name}' field '{fieldName}' does not map to a column in '{sourceObject}'");
            }
        }
    }

    [Fact]
    public async Task DabRelationshipFields_MatchForeignKeys()
    {
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(ConfigPath));
        var entities = doc.RootElement.GetProperty("entities");

        await using var conn = await _db.CreateOpenConnectionAsync();

        foreach (var entity in entities.EnumerateObject())
        {
            if (!entity.Value.TryGetProperty("relationships", out var relationships))
                continue;

            var sourceObject = entity.Value.GetProperty("source").GetProperty("object").GetString()!;

            foreach (var rel in relationships.EnumerateObject())
            {
                var sourceFields = rel.Value.GetProperty("source.fields");
                var targetFields = rel.Value.GetProperty("target.fields");
                var targetEntity = rel.Value.GetProperty("target.entity").GetString()!;
                var cardinality = rel.Value.GetProperty("cardinality").GetString()!;

                var sourceField = sourceFields[0].GetString()!;
                var targetField = targetFields[0].GetString()!;

                // For "one" cardinality, the source table has the FK column
                // For "many" cardinality, the target table has the FK column
                if (cardinality == "one")
                {
                    // source table should have a column matching sourceField
                    await using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        SELECT COUNT(*)
                        FROM sys.columns
                        WHERE object_id = OBJECT_ID(@table) AND name = @column";
                    cmd.Parameters.Add(new SqlParameter("@table", sourceObject));
                    cmd.Parameters.Add(new SqlParameter("@column", sourceField));

                    var count = (int)(await cmd.ExecuteScalarAsync())!;
                    Assert.True(count == 1,
                        $"Relationship '{entity.Name}.{rel.Name}': source field '{sourceField}' not found in '{sourceObject}'");
                }

                // Verify target entity's source object has the target field
                var targetEntityObj = entities.GetProperty(targetEntity);
                var targetSourceObject = targetEntityObj.GetProperty("source").GetProperty("object").GetString()!;

                await using var cmd2 = conn.CreateCommand();
                cmd2.CommandText = @"
                    SELECT COUNT(*)
                    FROM sys.columns
                    WHERE object_id = OBJECT_ID(@table) AND name = @column";
                cmd2.Parameters.Add(new SqlParameter("@table", targetSourceObject));
                cmd2.Parameters.Add(new SqlParameter("@column", targetField));

                var count2 = (int)(await cmd2.ExecuteScalarAsync())!;
                Assert.True(count2 == 1,
                    $"Relationship '{entity.Name}.{rel.Name}': target field '{targetField}' not found in '{targetSourceObject}'");
            }
        }
    }
}
