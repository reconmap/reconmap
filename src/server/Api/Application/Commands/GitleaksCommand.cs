using System.Collections.Generic;

namespace Reconmap.Api.Application.Commands;

public class GitleaksCommand : ICommand
{
    public string Id => "gitleaks";
    public string Name => "Gitleaks";
    public string Description => "Detects hardcoded secrets such as passwords, API keys and tokens in source code.";
    public string? MoreInfoUrl => "https://github.com/gitleaks/gitleaks";
    public string[] Tags => ["secrets", "sast", "sarif"];

    public IEnumerable<CommandUsageDefinition> Usages => new[]
    {
        new CommandUsageDefinition
        {
            Id = "gitleaks-dir-sarif",
            Description = "Scan the working tree for secrets (redacted) and output in SARIF format.",
            ExecutablePath = "gitleaks",
            // --redact keeps secret values out of the report; --exit-code 0 so leaks do not mark the run as failed.
            Arguments = "dir . --report-format sarif --report-path results.sarif --redact --exit-code 0 --no-banner",
            OutputCapturingMode = "file",
            OutputFilename = "results.sarif",
            OutputParser = "sarif"
        }
    };
}
