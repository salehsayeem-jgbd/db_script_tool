using DbScriptTool.Core.Abstractions;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace DbScriptTool.Core.Tests;

public sealed class ExportServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dbscript-export-" + Guid.NewGuid().ToString("N"));
    private readonly IObjectScriptService _scripts = Substitute.For<IObjectScriptService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static DbObject Proc(string name, string schema = "dbo") => new(name, schema, DbObjectType.Procedure);

    [Fact]
    public async Task Writes_one_utf8_file_per_object_and_reports_progress()
    {
        var a = Proc("usp_A");
        var b = Proc("usp_B", "sales");
        _scripts.GetScriptAsync(a, Arg.Any<CancellationToken>()).Returns("CREATE PROC a -- ünïcode");
        _scripts.GetScriptAsync(b, Arg.Any<CancellationToken>()).Returns("CREATE PROC b");
        var reports = new List<ExportProgress>();

        var result = await new ExportService(_scripts).ExportAsync([a, b], _folder, new SyncProgress<ExportProgress>(reports.Add), Ct);

        result.Succeeded.Should().Be(2);
        result.Failed.Should().BeEmpty();
        (await File.ReadAllTextAsync(Path.Combine(_folder, "dbo.usp_A.sql"), Ct)).Should().Be("CREATE PROC a -- ünïcode");
        File.Exists(Path.Combine(_folder, "sales.usp_B.sql")).Should().BeTrue();
        File.ReadAllBytes(Path.Combine(_folder, "dbo.usp_A.sql")).Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        reports.Select(r => (r.Completed, r.Total)).Should().Equal((1, 2), (2, 2));
    }

    [Fact]
    public async Task Per_file_failures_are_collected_and_do_not_stop_the_export()
    {
        var ok = Proc("ok");
        var encrypted = Proc("encrypted");
        var broken = Proc("broken");
        _scripts.GetScriptAsync(ok, Arg.Any<CancellationToken>()).Returns("OK");
        _scripts.GetScriptAsync(encrypted, Arg.Any<CancellationToken>()).Returns((string?)null);
        _scripts.GetScriptAsync(broken, Arg.Any<CancellationToken>()).Returns<Task<string?>>(_ => throw new DbToolException("boom"));

        var result = await new ExportService(_scripts).ExportAsync([encrypted, broken, ok], _folder, null, Ct);

        result.Succeeded.Should().Be(1);
        result.Failed.Select(f => f.Item.Name).Should().Equal("encrypted", "broken");
        result.Failed[0].Message.Should().Contain("unavailable");
        result.Failed[1].Message.Should().Be("boom");
    }

    [Fact]
    public async Task Invalid_and_duplicate_file_names_are_sanitized_and_made_unique()
    {
        var one = Proc("a/b");
        var two = Proc("a?b");
        var three = Proc("..\\evil");
        _scripts.GetScriptAsync(Arg.Any<DbObject>(), Arg.Any<CancellationToken>()).Returns("x");

        var result = await new ExportService(_scripts).ExportAsync([one, two, three], _folder, null, Ct);

        result.Succeeded.Should().Be(3);
        var files = Directory.GetFiles(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        files.Should().Equal("dbo..._evil.sql", "dbo.a_b.sql", "dbo.a_b_2.sql");
        Directory.GetParent(_folder)!.GetFiles("*evil*").Should().BeEmpty();
    }

    [Fact]
    public async Task Existing_files_are_overwritten()
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(Path.Combine(_folder, "dbo.p.sql"), "old", Ct);
        _scripts.GetScriptAsync(Arg.Any<DbObject>(), Arg.Any<CancellationToken>()).Returns("new");

        await new ExportService(_scripts).ExportAsync([Proc("p")], _folder, null, Ct);

        (await File.ReadAllTextAsync(Path.Combine(_folder, "dbo.p.sql"), Ct)).Should().Be("new");
    }

    [Fact]
    public async Task Cancellation_throws_and_keeps_files_already_written()
    {
        using var cts = new CancellationTokenSource();
        var first = Proc("first");
        var second = Proc("second");
        _scripts.GetScriptAsync(first, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cts.Cancel();
            return "one";
        });
        _scripts.GetScriptAsync(second, Arg.Any<CancellationToken>()).Returns("two");

        var act = () => new ExportService(_scripts).ExportAsync([first, second], _folder, null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        File.Exists(Path.Combine(_folder, "dbo.second.sql")).Should().BeFalse();
    }

    [Fact]
    public async Task Unusable_folder_throws_DbToolException()
    {
        var file = Path.Combine(Path.GetTempPath(), "dbscript-file-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(file, "x", Ct);
        try
        {
            var act = () => new ExportService(_scripts).ExportAsync([Proc("p")], Path.Combine(file, "sub"), null, Ct);

            await act.Should().ThrowAsync<DbToolException>();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Very_long_names_are_truncated()
    {
        ExportService.BuildFileName(Proc(new string('x', 400))).Length.Should().BeLessThanOrEqualTo(204);
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}

public sealed class ObjectScriptServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Table_uses_generated_ddl_and_module_uses_definition()
    {
        var gateway = Substitute.For<IDatabaseGateway>();
        gateway.GetTableMetadataAsync("dbo", "Customer", Arg.Any<CancellationToken>()).Returns(SampleTables.Customer());
        gateway.GetModuleDefinitionAsync("dbo", "p", Arg.Any<CancellationToken>()).Returns("CREATE PROC p");
        var service = new ObjectScriptService(gateway);

        (await service.GetScriptAsync(new DbObject("Customer", "dbo", DbObjectType.Table), Ct)).Should().Contain("CREATE TABLE [dbo].[Customer]");
        (await service.GetScriptAsync(new DbObject("p", "dbo", DbObjectType.Procedure), Ct)).Should().Be("CREATE PROC p");
    }
}
