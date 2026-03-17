using AgentsDb.Tests.Fixtures;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AgentsDb.Tests;

[Collection("Database")]
public class RelationshipTests
{
    private readonly DatabaseFixture _db;

    public RelationshipTests(DatabaseFixture db) => _db = db;

    [Fact]
    public async Task Product_Insert_WithValidCategory_Succeeds()
    {
        await using var conn = await _db.CreateOpenConnectionAsync();

        // Seed data should have CategoryId=1, insert a product referencing it
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO dbo.Product (Name, CategoryId, Price, Cost, Inventory)
            VALUES ('Test Product', 1, 9.99, 5.00, 10)";

        var rowsAffected = await cmd.ExecuteNonQueryAsync();
        Assert.Equal(1, rowsAffected);
    }

    [Fact]
    public async Task Product_Insert_WithInvalidCategory_Fails()
    {
        await using var conn = await _db.CreateOpenConnectionAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO dbo.Product (Name, CategoryId, Price, Cost, Inventory)
            VALUES ('Bad Product', 99999, 9.99, 5.00, 10)";

        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Contains("FK_Product_Category", ex.Message);
    }

    [Fact]
    public async Task SalesHistory_Insert_WithValidProduct_Succeeds()
    {
        await using var conn = await _db.CreateOpenConnectionAsync();

        // Seed data should have ProductId=1
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO dbo.SalesHistory (ProductId, SaleDate, UnitsSold, UnitPrice, ReturnFlag)
            VALUES (1, '2025-01-15', 5, 29.99, 0)";

        var rowsAffected = await cmd.ExecuteNonQueryAsync();
        Assert.Equal(1, rowsAffected);
    }

    [Fact]
    public async Task SalesHistory_Insert_WithInvalidProduct_Fails()
    {
        await using var conn = await _db.CreateOpenConnectionAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO dbo.SalesHistory (ProductId, SaleDate, UnitsSold, UnitPrice, ReturnFlag)
            VALUES (99999, '2025-01-15', 5, 29.99, 0)";

        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Contains("FK_SalesHistory_Product", ex.Message);
    }
}
