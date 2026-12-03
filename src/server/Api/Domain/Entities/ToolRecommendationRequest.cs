namespace Reconmap.Api.Domain.Entities;

public class ToolRecommendationRequest
{
    public string Target { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string Objective { get; set; } = ScanObjectives.FullReconnaissance;
    public Guid ProjectId { get; set; }
}

public static class ScanObjectives
{
    public const string FullReconnaissance = "Full reconnaissance";
    public const string WebScan = "Web scan";
    public const string CodeAudit = "Code audit";
    public const string SslTlsCheck = "SSL/TLS check";
    public const string NetworkScan = "Network scan";
    public const string DnsEnumeration = "DNS enumeration";
    public const string SecretsScan = "Secrets scan";
    public const string DependencyAudit = "Dependency audit";
    public const string IacAudit = "IaC audit";

    public static readonly string[] All =
        [FullReconnaissance, WebScan, NetworkScan, DnsEnumeration, SslTlsCheck, CodeAudit, SecretsScan, DependencyAudit, IacAudit];
}
