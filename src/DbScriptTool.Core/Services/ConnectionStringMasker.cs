using System.Text.RegularExpressions;

namespace DbScriptTool.Core.Services;

/// <summary>Masks secrets in SQL connection strings and derives safe display names.</summary>
public static partial class ConnectionStringMasker
{
    public const string Mask = "****";

    private static readonly string[] SecretKeys = ["password", "pwd"];
    private static readonly string[] ServerKeys = ["data source", "server", "address", "addr", "network address"];
    private static readonly string[] DatabaseKeys = ["initial catalog", "database"];

    [GeneratedRegex(
        """\s*(?<k>[^=;]+?)\s*=\s*(?<v>"(?:[^"]|"")*"|'(?:[^']|'')*'|[^;]*)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex PairRegex();

    /// <summary>Replaces the value of Password/Pwd entries with <see cref="Mask"/>.</summary>
    public static string MaskSecrets(string? connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return string.Empty;
        }

        return PairRegex().Replace(connectionString, m =>
            IsSecret(m.Groups["k"].Value) ? $"{m.Groups["k"].Value}={Mask}" : m.Value);
    }

    /// <summary>Returns the Initial Catalog / Database value, or null when the string does not name one.</summary>
    public static string? GetDatabase(string? connectionString) => First(Parse(connectionString), DatabaseKeys);

    /// <summary>True when TrustServerCertificate is switched on (the app warns because it disables certificate validation).</summary>
    public static bool TrustsServerCertificate(string? connectionString)
    {
        var pairs = Parse(connectionString);
        var value = First(pairs, ["trustservercertificate", "trust server certificate"]);
        return value is not null && value.Trim().ToUpperInvariant() is "TRUE" or "YES" or "1";
    }

    /// <summary>Builds "server/database (auth)"; never contains a password.</summary>
    public static string BuildDisplayName(string? connectionString)
    {
        var pairs = Parse(connectionString);

        var server = First(pairs, ServerKeys) ?? "(unknown server)";
        var database = First(pairs, DatabaseKeys);
        var target = string.IsNullOrWhiteSpace(database) ? server : $"{server}/{database}";

        return $"{target} ({DescribeAuth(pairs)})";
    }

    private static string DescribeAuth(Dictionary<string, string> pairs)
    {
        if (pairs.TryGetValue("authentication", out var auth) && !string.IsNullOrWhiteSpace(auth))
        {
            return auth.Contains("Interactive", StringComparison.OrdinalIgnoreCase) ? "Entra ID" : auth;
        }

        if (pairs.TryGetValue("integrated security", out var integrated)
            && (integrated.Equals("true", StringComparison.OrdinalIgnoreCase)
                || integrated.Equals("sspi", StringComparison.OrdinalIgnoreCase)
                || integrated.Equals("yes", StringComparison.OrdinalIgnoreCase)))
        {
            return "Windows";
        }

        var user = First(pairs, ["user id", "uid"]);
        return string.IsNullOrWhiteSpace(user) ? "SQL" : $"SQL: {user}";
    }

    private static Dictionary<string, string> Parse(string? connectionString)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(connectionString))
        {
            return result;
        }

        foreach (Match m in PairRegex().Matches(connectionString))
        {
            var key = m.Groups["k"].Value.Trim();
            if (IsSecret(key))
            {
                continue;
            }

            result[key] = Unquote(m.Groups["v"].Value.Trim());
        }

        return result;
    }

    private static string? First(Dictionary<string, string> pairs, string[] keys)
    {
        foreach (var key in keys)
        {
            if (pairs.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static bool IsSecret(string key) =>
        Array.Exists(SecretKeys, s => s.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && (value[0] is '"' or '\'') && value[^1] == value[0])
        {
            return value[1..^1].Replace(new string(value[0], 2), value[0].ToString(), StringComparison.Ordinal);
        }

        return value;
    }
}
