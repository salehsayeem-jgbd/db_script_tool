using DbScriptTool.Core.Abstractions;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace DbScriptTool.Core.Services;

public sealed class SqlFormatterService : ISqlFormatter
{
    private const string CommentsNote =
        "Script contains comments; only keyword casing was applied so that no comment is lost.";

    private static readonly HashSet<TSqlTokenType> NonKeywordTokens =
    [
        TSqlTokenType.Identifier, TSqlTokenType.QuotedIdentifier, TSqlTokenType.AsciiStringLiteral,
        TSqlTokenType.UnicodeStringLiteral, TSqlTokenType.AsciiStringOrQuotedIdentifier, TSqlTokenType.Variable,
        TSqlTokenType.SingleLineComment, TSqlTokenType.MultilineComment, TSqlTokenType.WhiteSpace,
        TSqlTokenType.Integer, TSqlTokenType.Numeric, TSqlTokenType.Real, TSqlTokenType.Money, TSqlTokenType.HexLiteral,
        TSqlTokenType.Go, TSqlTokenType.EndOfFile,
    ];

    public FormatResult Format(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        if (string.IsNullOrWhiteSpace(sql))
        {
            return new FormatResult(sql, []);
        }

        var parser = new TSql170Parser(initialQuotedIdentifiers: true);
        using var reader = new StringReader(sql);
        var fragment = parser.Parse(reader, out var errors);
        if (errors.Count > 0)
        {
            return new FormatResult(sql, errors.Select(e => $"Line {e.Line}, column {e.Column}: {e.Message}").ToList());
        }

        var tokens = fragment.ScriptTokenStream;
        if (tokens.Any(t => t.TokenType is TSqlTokenType.SingleLineComment or TSqlTokenType.MultilineComment))
        {
            return new FormatResult(UppercaseKeywords(tokens), [], CommentsNote);
        }

        var generator = new Sql170ScriptGenerator(new SqlScriptGeneratorOptions
        {
            KeywordCasing = KeywordCasing.Uppercase,
            IndentationSize = 4,
        });
        generator.GenerateScript(fragment, out var formatted);
        return new FormatResult(formatted.TrimEnd() + Environment.NewLine, []);
    }

    private static string UppercaseKeywords(IList<TSqlParserToken> tokens) =>
        string.Concat(tokens.Select(t =>
            NonKeywordTokens.Contains(t.TokenType) || !t.Text.All(char.IsLetter) ? t.Text : t.Text.ToUpperInvariant()));
}
