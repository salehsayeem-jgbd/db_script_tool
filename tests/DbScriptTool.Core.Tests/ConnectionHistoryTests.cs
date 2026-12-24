using DbScriptTool.Core;
using DbScriptTool.Core.Models;
using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public class ConnectionHistoryTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
    private static readonly ConnectionStoreData Empty = new();

    [Fact]
    public void Remember_adds_newest_first_and_sets_last()
    {
        var (d1, p1) = ConnectionHistory.Remember(Empty, "Server=a", Now);
        var (d2, p2) = ConnectionHistory.Remember(d1, "Server=b", Now);

        d2.Items.Select(i => i.Id).Should().Equal(p2.Id, p1.Id);
        d2.LastConnectionId.Should().Be(p2.Id);
    }

    [Fact]
    public void Remember_dedupes_case_insensitively_keeping_id_and_pin()
    {
        var (d1, p1) = ConnectionHistory.Remember(Empty, "Server=a", Now);
        d1 = ConnectionHistory.SetPinned(d1, p1.Id, true);
        var (d2, _) = ConnectionHistory.Remember(d1, "Server=b", Now);

        var (d3, again) = ConnectionHistory.Remember(d2, "  SERVER=A  ", Now.AddMinutes(1));

        d3.Items.Should().HaveCount(2);
        again.Id.Should().Be(p1.Id);
        again.IsPinned.Should().BeTrue();
        d3.Items[0].Id.Should().Be(p1.Id);
    }

    [Fact]
    public void Remember_evicts_oldest_unpinned_at_cap_and_never_a_pinned_one()
    {
        var data = Empty;
        Guid pinnedId = default;
        for (var i = 0; i < ConnectionStoreData.MaxItems; i++)
        {
            var (d, p) = ConnectionHistory.Remember(data, $"Server=s{i}", Now);
            data = d;
            if (i == 0)
            {
                pinnedId = p.Id;
                data = ConnectionHistory.SetPinned(data, p.Id, true);
            }
        }

        var (result, added) = ConnectionHistory.Remember(data, "Server=new", Now);

        result.Items.Should().HaveCount(ConnectionStoreData.MaxItems);
        result.Items.Should().Contain(p => p.Id == pinnedId);
        result.Items.Should().NotContain(p => p.ConnectionString == "Server=s1");
        result.Items[0].Id.Should().Be(added.Id);
    }

    [Fact]
    public void Remember_fails_when_all_50_are_pinned()
    {
        var data = Empty;
        for (var i = 0; i < ConnectionStoreData.MaxItems; i++)
        {
            var (d, p) = ConnectionHistory.Remember(data, $"Server=s{i}", Now);
            data = ConnectionHistory.SetPinned(d, p.Id, true);
        }

        var act = () => ConnectionHistory.Remember(data, "Server=new", Now);

        act.Should().Throw<DbToolException>().WithMessage("Unpin a connection first.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Remember_rejects_empty(string input)
    {
        var act = () => ConnectionHistory.Remember(Empty, input, Now);

        act.Should().Throw<DbToolException>();
    }

    [Fact]
    public void Remove_clears_last_when_it_was_the_removed_one()
    {
        var (d, p) = ConnectionHistory.Remember(Empty, "Server=a", Now);

        var result = ConnectionHistory.Remove(d, p.Id);

        result.Items.Should().BeEmpty();
        result.LastConnectionId.Should().BeNull();
    }
}
