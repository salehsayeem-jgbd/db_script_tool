using DbScriptTool.Core.Services;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DbScriptTool.Infrastructure.Tests;

/// <summary>
/// Creates a throw-away seeded database. Server resolution: DBSCRIPT_TEST_SQL env var, then LocalDB.
/// When no server is reachable, <see cref="Available"/> is false and tests skip.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private string? _serverConnectionString;

    public bool Available { get; private set; }

    public string DatabaseName { get; } = "DbScriptTest_" + Guid.NewGuid().ToString("N")[..12];

    public string ServerConnectionString => _serverConnectionString!;

    public string DatabaseConnectionString =>
        new SqlConnectionStringBuilder(ServerConnectionString) { InitialCatalog = DatabaseName }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        var candidates = new List<string>();
        var env = Environment.GetEnvironmentVariable("DBSCRIPT_TEST_SQL");
        if (!string.IsNullOrWhiteSpace(env))
        {
            candidates.Add(env);
        }

        candidates.Add(@"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=20");

        foreach (var candidate in candidates)
        {
            try
            {
                await using var connection = new SqlConnection(candidate);
                await connection.OpenAsync();
                _serverConnectionString = candidate;
                Available = true;
                break;
            }
            catch (SqlException)
            {
            }
        }

        if (!Available)
        {
            return;
        }

        await ExecuteAsync($"CREATE DATABASE [{DatabaseName}]", database: null);
        foreach (var batch in SeedBatches)
        {
            await ExecuteAsync(batch, DatabaseName);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!Available)
        {
            return;
        }

        SqlConnection.ClearAllPools();
        await ExecuteAsync(
            $"ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DatabaseName}]",
            database: null);
    }

    public static string Mask(string s) => ConnectionStringMasker.MaskSecrets(s);

    private async Task ExecuteAsync(string sql, string? database)
    {
        var cs = database is null
            ? ServerConnectionString
            : new SqlConnectionStringBuilder(ServerConnectionString) { InitialCatalog = database }.ConnectionString;
        await using var connection = new SqlConnection(cs);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static readonly string[] SeedBatches =
    [
        "CREATE TABLE dbo.Customer (Id INT IDENTITY(1,1) CONSTRAINT PK_Customer PRIMARY KEY, Name NVARCHAR(100) NOT NULL, CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Customer_CreatedAt DEFAULT SYSUTCDATETIME(), NameUpper AS UPPER(Name))",
        "CREATE TABLE dbo.[Order] (Id INT IDENTITY(1,1) CONSTRAINT PK_Order PRIMARY KEY, CustomerId INT NOT NULL CONSTRAINT FK_Order_Customer FOREIGN KEY REFERENCES dbo.Customer(Id), Total DECIMAL(18,2) NOT NULL)",
        "CREATE VIEW dbo.vCustomerNames AS SELECT Id, Name FROM dbo.Customer",
        "CREATE PROCEDURE dbo.usp_GetCustomer @Id INT AS SELECT * FROM dbo.Customer WHERE Id = @Id",
        "CREATE FUNCTION dbo.fn_Double(@x INT) RETURNS INT AS BEGIN RETURN @x * 2 END",
        "CREATE PROCEDURE dbo.usp_Secret WITH ENCRYPTION AS SELECT 1",
    ];
}

[CollectionDefinition(Name)]
public sealed class SqlServerTestGroup : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SqlServer";
}

