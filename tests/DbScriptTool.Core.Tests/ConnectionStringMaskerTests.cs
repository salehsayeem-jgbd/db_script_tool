using DbScriptTool.Core.Services;
using FluentAssertions;
using Xunit;

namespace DbScriptTool.Core.Tests;

public class ConnectionStringMaskerTests
{
    [Theory]
    [InlineData("Server=s;Database=d;Password=secret;", "Server=s;Database=d;Password=****;")]
    [InlineData("Server=s;Pwd=secret", "Server=s;Pwd=****")]
    [InlineData("Server=s;PASSWORD = se;cret ;User Id=u", "Server=s;PASSWORD=****;cret ;User Id=u")]
    [InlineData("Server=s;Password=\"se;cret\";User Id=u", "Server=s;Password=****;User Id=u")]
    [InlineData("Server=s;Password='it''s;x';Database=d", "Server=s;Password=****;Database=d")]
    [InlineData("Server=s;Integrated Security=true", "Server=s;Integrated Security=true")]
    public void MaskSecrets_hides_password_values(string input, string expected)
    {
        // Note: an unquoted ';' ends the value, so the 3rd case only masks up to the first ';'.
        ConnectionStringMasker.MaskSecrets(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MaskSecrets_handles_empty(string? input) =>
        ConnectionStringMasker.MaskSecrets(input).Should().BeEmpty();

    [Theory]
    [InlineData("Server=srv;Database=db;Integrated Security=SSPI", "srv/db (Windows)")]
    [InlineData("Data Source=srv;Initial Catalog=db;User Id=bob;Password=x", "srv/db (SQL: bob)")]
    [InlineData("Server=srv;Authentication=Active Directory Interactive", "srv (Entra ID)")]
    [InlineData("Server=srv;Database=db;Authentication=Active Directory Default", "srv/db (Active Directory Default)")]
    [InlineData("garbage", "(unknown server) (SQL)")]
    public void BuildDisplayName_is_safe_and_readable(string input, string expected)
    {
        var name = ConnectionStringMasker.BuildDisplayName(input);

        name.Should().Be(expected);
        name.Should().NotContainEquivalentOf("password");
    }

    [Theory]
    [InlineData("Server=srv;Initial Catalog=Sales;Integrated Security=true", "Sales")]
    [InlineData("Server=srv;Database=db1", "db1")]
    [InlineData("Server=srv", null)]
    [InlineData(null, null)]
    public void GetDatabase_reads_the_catalog(string? input, string? expected) =>
        ConnectionStringMasker.GetDatabase(input).Should().Be(expected);

    [Theory]
    [InlineData("Server=s;TrustServerCertificate=True", true)]
    [InlineData("Server=s;Trust Server Certificate=true", true)]
    [InlineData("Server=s;TrustServerCertificate=yes", true)]
    [InlineData("Server=s;TrustServerCertificate=False", false)]
    [InlineData("Server=s", false)]
    public void TrustsServerCertificate_detects_the_flag(string input, bool expected) =>
        ConnectionStringMasker.TrustsServerCertificate(input).Should().Be(expected);
}
