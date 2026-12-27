using System;
using System.Text.RegularExpressions;

internal static class ThemeTest
{
    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
    }

    private static void CheckKey(string content, string key, string label)
    {
        string pattern = @"(?m)^[ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*[^ \t\r\n#]";
        Check(Regex.Matches(content, pattern).Count == 1, label + " expected one " + key);
    }

    private static void Exercise(string eol, string label)
    {
        string before = "model = \"test-model\"" + eol
            + "[features]" + eol
            + "example = true" + eol + eol;
        string heading = "[desktop]" + eol;
        string field = "preferredEditor = \"sample\"  # keep this comment" + eol;
        string after = "[projects.\"Example project\"]" + eol
            + "trust_level = \"trusted\"" + eol;
        string input = before + heading + field + eol + after;
        string enabled = ReadingTheme.Transform(input, true);

        Check(enabled.StartsWith(before + heading, StringComparison.Ordinal), label + " changed prefix");
        Check(enabled.EndsWith(after, StringComparison.Ordinal), label + " changed following section");
        Check(enabled.Replace(eol, "").IndexOfAny(new char[] { '\r', '\n' }) < 0,
            label + " mixed line endings");
        int start = before.Length + heading.Length;
        string desktop = enabled.Substring(start, enabled.Length - start - after.Length);
        Check(desktop.Contains(field), label + " changed unrelated desktop field");
        CheckKey(desktop, "codeFontSize", label);
        CheckKey(desktop, "appearanceLightCodeThemeId", label);
        CheckKey(desktop, "appearanceDarkCodeThemeId", label);
        Check(ReadingTheme.Transform(enabled, true) == enabled, label + " repeated apply changed file");
        Check(ReadingTheme.Transform(enabled, false) == input, label + " undo failed exact round trip");

        string edited = enabled.Replace("sample", "another-editor").Replace("example = true", "example = false");
        string expected = input.Replace("sample", "another-editor").Replace("example = true", "example = false");
        Check(ReadingTheme.Transform(edited, false) == expected, label + " undo lost unrelated edits");

        string userEdit = enabled.Replace("codeFontSize = 14", "codeFontSize = 18");
        string keep = before + heading + "codeFontSize = 18" + eol + field + eol + after;
        Check(ReadingTheme.Transform(userEdit, false) == keep, label + " undo lost modified theme value");

        // A setting moved outside our markers is no longer ours to delete.
        string moved = enabled.Replace("codeFontSize = 14" + eol, "")
            .Replace(field, field + "codeFontSize = 14" + eol);
        Check(ReadingTheme.Transform(moved, false) == input.Replace(field, field + "codeFontSize = 14" + eol),
            label + " undo changed settings outside the block");

        string existing = "codeFontSize = 21  # my setting" + eol;
        string custom = before + heading + existing + field + eol + after;
        string result;
        try
        {
            result = ReadingTheme.Transform(custom, true);
        }
        catch (System.IO.InvalidDataException ex)
        {
            Console.WriteLine(label + " existing preference rejected: " + ex.Message);
            return;
        }
        Check(result.Contains(existing), label + " existing setting overwritten");
        CheckKey(result, "codeFontSize", label + " existing setting");
        if (result != custom)
            Check(ReadingTheme.Transform(result, false) == custom, label + " undo changed existing setting");
    }

    public static int Main()
    {
        try
        {
            Exercise("\n", "LF");
            Exercise("\r\n", "CRLF");
            Console.WriteLine("Theme tests passed (LF and CRLF).");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Theme test failed: " + ex);
            return 1;
        }
    }
}
