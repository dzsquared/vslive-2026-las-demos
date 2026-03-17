using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace AgentsDb.Tests.Fixtures;

public class DatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest")
        .Build();

    public string ConnectionString => _container.GetConnectionString() + ";TrustServerCertificate=true";

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Build the database project
        var repoRoot = FindRepoRoot();
        var sqlprojDir = Path.Combine(repoRoot, "Session-Keynote", "database", "AgentsDb");
        var dacpacPath = Path.Combine(sqlprojDir, "bin", "Debug", "AgentsDb.dacpac");

        await RunProcessAsync("dotnet", $"build \"{sqlprojDir}/AgentsDb.sqlproj\" -c Debug /p:DSP=Microsoft.Data.Tools.Schema.Sql.Sql170DatabaseSchemaProvider", sqlprojDir);

        if (!File.Exists(dacpacPath))
            throw new FileNotFoundException($"Dacpac not found at {dacpacPath}");

        // Deploy via sqlpackage
        await RunProcessAsync("sqlpackage",
            $"/Action:Publish /SourceFile:\"{dacpacPath}\" /TargetConnectionString:\"{ConnectionString}\"",
            sqlprojDir);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task<SqlConnection> CreateOpenConnectionAsync()
    {
        var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task RunProcessAsync(string fileName, string arguments, string workingDirectory)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start {fileName}");

        var stdout = await process.StandardOutput.ReadToEndAsync();
        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"{fileName} exited with code {process.ExitCode}\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
    }

    private static string FindRepoRoot()
    {
        // Walk up from the test assembly location to find the repo root
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir, "Session-Keynote", "database")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }

        // Fallback: walk up from current directory
        dir = Directory.GetCurrentDirectory();
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir, "Session-Keynote", "database")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new DirectoryNotFoundException(
            "Could not locate repository root containing Session-Keynote/database");
    }
}

[CollectionDefinition("Database")]
public class DatabaseCollection : ICollectionFixture<DatabaseFixture>;
