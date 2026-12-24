namespace DbScriptTool.Core.Services;

/// <summary>Two same-length views of a script: comments blanked, and comments + string contents blanked. Newlines are kept so line numbers match.</summary>
public sealed record MaskedSql(string WithoutComments, string CodeOnly);

public static class SqlTextMasker
{
    public static MaskedSql Mask(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        var noComments = sql.ToCharArray();
        var codeOnly = sql.ToCharArray();
        var i = 0;
        while (i < sql.Length)
        {
            if (sql[i] == '-' && Next(sql, i) == '-')
            {
                i = BlankLineComment(sql, i, noComments, codeOnly);
            }
            else if (sql[i] == '/' && Next(sql, i) == '*')
            {
                i = BlankBlockComment(sql, i, noComments, codeOnly);
            }
            else if (sql[i] == '\'')
            {
                i = BlankStringContent(sql, i, codeOnly);
            }
            else
            {
                i++;
            }
        }

        return new MaskedSql(new string(noComments), new string(codeOnly));
    }

    private static char Next(string s, int i) => i + 1 < s.Length ? s[i + 1] : '\0';

    private static void Blank(char[] target, int index)
    {
        if (target[index] is not ('\r' or '\n'))
        {
            target[index] = ' ';
        }
    }

    private static int BlankLineComment(string sql, int start, char[] a, char[] b)
    {
        var i = start;
        while (i < sql.Length && sql[i] is not ('\r' or '\n'))
        {
            Blank(a, i);
            Blank(b, i);
            i++;
        }

        return i;
    }

    // T-SQL block comments nest.
    private static int BlankBlockComment(string sql, int start, char[] a, char[] b)
    {
        var depth = 0;
        var i = start;
        while (i < sql.Length)
        {
            if (sql[i] == '/' && Next(sql, i) == '*')
            {
                depth++;
                BlankPair(a, b, i);
                i += 2;
            }
            else if (sql[i] == '*' && Next(sql, i) == '/')
            {
                depth--;
                BlankPair(a, b, i);
                i += 2;
                if (depth == 0)
                {
                    break;
                }
            }
            else
            {
                Blank(a, i);
                Blank(b, i);
                i++;
            }
        }

        return i;
    }

    private static void BlankPair(char[] a, char[] b, int i)
    {
        Blank(a, i);
        Blank(b, i);
        Blank(a, i + 1);
        Blank(b, i + 1);
    }

    // Keeps the surrounding quotes so "LIKE '" patterns stay visible; '' inside a string is an escaped quote.
    private static int BlankStringContent(string sql, int start, char[] codeOnly)
    {
        var i = start + 1;
        while (i < sql.Length)
        {
            if (sql[i] == '\'')
            {
                if (Next(sql, i) == '\'')
                {
                    Blank(codeOnly, i);
                    Blank(codeOnly, i + 1);
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            Blank(codeOnly, i);
            i++;
        }

        return i;
    }
}
