using System.Collections.Generic;

namespace Reconmap.Api.Domain.Entities;

public class ToolRecommendation
{
    public int Order { get; set; }
    public string CommandId { get; set; } = string.Empty;
    public string CommandName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string UsageId { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// Fully resolved arguments: no <c>{{{placeholders}}}</c> remain.
    /// </summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>True when the AI adapted the catalog example's arguments (and they passed the guardrails).</summary>
    public bool ArgumentsAdapted { get; set; }

    public string Rationale { get; set; } = string.Empty;
}

public class ToolRecommendationResponse
{
    public string Strategy { get; set; } = string.Empty;
    public List<ToolRecommendation> Recommendations { get; set; } = new();
}
