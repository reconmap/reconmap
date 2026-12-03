using System.Text;

namespace Reconmap.Api.Application.Commands;

public static class CommandLine
{
    /// <summary>
    /// Splits a command line into arguments the same way the runner does (<c>splitCommandLine</c> in
    /// <c>src/runner/internal/app.go</c>): whitespace separates arguments, single or double quotes group them.
    /// No shell is involved.
    /// </summary>
    public static List<string> Split(string? commandLine)
    {
        var args = new List<string>();
        if (string.IsNullOrEmpty(commandLine)) return args;

        var current = new StringBuilder();
        char quote = '\0';
        var inArg = false;

        foreach (var c in commandLine)
        {
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else current.Append(c);
            }
            else if (c is '"' or '\'')
            {
                quote = c;
                inArg = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (!inArg) continue;
                args.Add(current.ToString());
                current.Clear();
                inArg = false;
            }
            else
            {
                current.Append(c);
                inArg = true;
            }
        }

        if (inArg) args.Add(current.ToString());
        return args;
    }
}
