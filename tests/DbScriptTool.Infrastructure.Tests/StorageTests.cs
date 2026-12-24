using System.Text;
using System.Text.RegularExpressions;
using DbScriptTool.Core.Models;
using DbScriptTool.Infrastructure.Sql;
using DbScriptTool.Infrastructure.Storage;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Infrastructure.Tests;

public sealed class StorageTests : IDisposable
{
    private const string Cs = "Server=srv1;Database=db1;User Id=sa;Password=Sup3rSecret!;";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dbscript-" + Guid.NewGuid().ToString("N"));

    public StorageTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public async Task Settings_round_trip()
    {
        using var store = new JsonSettingsStore(Path.Combine(_dir, "s.json"));
        await store.SaveAsync(new AppSettings { Theme = ThemePreference.Dark, LastDatabase = "x" }, TestContext.Current.CancellationToken);

        var loaded = await store.LoadAsync(TestContext.Current.CancellationToken);

        loaded.Theme.Should().Be(ThemePreference.Dark);
        loaded.LastDatabase.Should().Be("x");
    }

    [Fact]
    public async Task Settings_corrupt_file_falls_back_to_defaults()
    {
        var path = Path.Combine(_dir, "s.json");
        await File.WriteAllTextAsync(path, "{ not json", TestContext.Current.CancellationToken);
        using var store = new JsonSettingsStore(path);

        var loaded = await store.LoadAsync(TestContext.Current.CancellationToken);

        loaded.Should().BeEquivalentTo(new AppSettings());
    }

    [Fact]
    public async Task Connections_are_encrypted_on_disk_and_round_trip()
    {
        var path = Path.Combine(_dir, "c.dat");
        using var store = new DpapiConnectionStore(path);
        var ct = TestContext.Current.CancellationToken;

        var profile = await store.RememberAsync(Cs, ct);
        var data = await store.LoadAsync(ct);

        data.LastConnectionId.Should().Be(profile.Id);
        data.Items.Should().ContainSingle().Which.ConnectionString.Should().Be(Cs);
        var raw = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path, ct));
        raw.Should().NotContain("Sup3rSecret").And.NotContain("srv1");
    }

    [Fact]
    public async Task Connections_pin_remove_and_clear_last()
    {
        using var store = new DpapiConnectionStore(Path.Combine(_dir, "c.dat"));
        var ct = TestContext.Current.CancellationToken;
        var p = await store.RememberAsync(Cs, ct);

        await store.SetPinnedAsync(p.Id, true, ct);
        (await store.LoadAsync(ct)).Items[0].IsPinned.Should().BeTrue();

        await store.ClearLastAsync(ct);
        var afterClear = await store.LoadAsync(ct);
        afterClear.LastConnectionId.Should().BeNull();
        afterClear.Items.Should().HaveCount(1);

        await store.SetPinnedAsync(p.Id, false, ct);
        await store.RemoveAsync(p.Id, ct);
        (await store.LoadAsync(ct)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Connections_corrupt_file_is_quarantined()
    {
        var path = Path.Combine(_dir, "c.dat");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4], TestContext.Current.CancellationToken);
        using var store = new DpapiConnectionStore(path);

        var data = await store.LoadAsync(TestContext.Current.CancellationToken);

        data.Items.Should().BeEmpty();
        File.Exists(path + ".bad").Should().BeTrue();
    }

    [Fact]
    public void SqlQueries_are_read_only()
    {
        var forbidden = new Regex(@"\b(INSERT|UPDATE|DELETE|ALTER|CREATE|DROP|EXEC|EXECUTE|TRUNCATE|MERGE|GRANT)\b", RegexOptions.IgnoreCase);
        var queries = typeof(SqlQueries).GetFields()
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (f.Name, Sql: (string)f.GetRawConstantValue()!))
            .ToList();

        queries.Should().NotBeEmpty();
        foreach (var (name, sql) in queries)
        {
            forbidden.IsMatch(sql).Should().BeFalse($"{name} must be read-only");
        }
    }
}


