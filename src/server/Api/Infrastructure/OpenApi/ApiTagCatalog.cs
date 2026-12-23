namespace Reconmap.Api.Infrastructure.OpenApi;

/// <summary>
/// How a controller appears in the OpenAPI document: the tag (section) it is listed under,
/// and the nouns used to build operation summaries such as "List projects" or "Get project".
/// </summary>
public sealed record ApiResource(string Tag, string Singular, string Plural);

/// <summary>
/// Display names and descriptions for the sections of the API reference.
/// Keyed by controller name without the "Controller" suffix.
/// </summary>
public static class ApiTagCatalog
{
    public static readonly IReadOnlyDictionary<string, string> TagDescriptions = new Dictionary<string, string>
    {
        ["Projects"] = "Engagements and their lifecycle: client, scope, dates, status and members.",
        ["Tasks"] = "Work items inside projects. A task can be backed by a command that a runner executes.",
        ["Findings"] = "Vulnerabilities and other security findings, with triage, remediation and statistics.",
        ["Finding categories"] = "Categories used to classify findings.",
        ["Assets"] = "Hosts, URLs, networks, applications… of a project, and whether each one is in scope.",
        ["Attachments"] = "Files uploaded to projects, tasks, findings and other entities.",
        ["Comments"] = "Discussion threads on projects, tasks and findings.",
        ["Commands"] = "Security tool definitions that runners execute, with their output parsers, usages and schedules.",
        ["Runners"] = "`reconmapd` agents that register with the API, report their status and execute commands.",
        ["Jobs"] = "Executions of commands on runners: what is queued, running and finished, and on which runner.",
        ["Scans"] = "Scan runs and the status of each of their tasks.",
        ["Repositories"] = "Source code repositories linked to projects, and their scans.",
        ["Reports"] = "Report templates, generated project reports and their delivery.",
        ["Organisations"] = "Clients, the service provider and other organisations, with their contacts.",
        ["Users"] = "Platform users, their activity and administrative actions.",
        ["API tokens"] = "Personal API tokens for scripts, the CLI and CI jobs. Send them in the `Authorization: Bearer` header.",
        ["Sessions"] = "Opening and closing dashboard sessions.",
        ["Notifications"] = "In-app notifications and their real-time stream (server-sent events).",
        ["Search"] = "Search history of the current user.",
        ["Audit log"] = "Record of the actions performed by users, with statistics.",
        ["Webhooks"] = "Outgoing HTTP callbacks fired on platform events.",
        ["Integrations"] = "Issue trackers and other third-party services findings can be published to.",
        ["System"] = "Instance-wide settings and status: upload limits, custom fields, AI and mail settings, health and usage.",
        ["Import and export"] = "Bulk export and import of platform data.",
        ["Real-time"] = "WebSocket endpoint for live updates."
    };

    private static readonly Dictionary<string, ApiResource> Resources = new()
    {
        ["Projects"] = new("Projects", "project", "projects"),
        ["ProjectMembers"] = new("Projects", "project member", "project members"),
        ["Tasks"] = new("Tasks", "task", "tasks"),
        ["Findings"] = new("Findings", "finding", "findings"),
        ["FindingStats"] = new("Findings", "finding statistic", "finding statistics"),
        ["FindingsCategories"] = new("Finding categories", "finding category", "finding categories"),
        ["Assets"] = new("Assets", "asset", "assets"),
        ["Attachments"] = new("Attachments", "attachment", "attachments"),
        ["Comments"] = new("Comments", "comment", "comments"),
        ["Commands"] = new("Commands", "command", "commands"),
        ["CommandUsages"] = new("Commands", "command usage", "command usages"),
        ["CommandSchedules"] = new("Commands", "command schedule", "command schedules"),
        ["Runners"] = new("Runners", "runner", "runners"),
        ["Jobs"] = new("Jobs", "job", "jobs"),
        ["ScanRuns"] = new("Scans", "scan run", "scan runs"),
        ["Repositories"] = new("Repositories", "repository", "repositories"),
        ["Reports"] = new("Reports", "report", "reports"),
        ["Organisations"] = new("Organisations", "organisation", "organisations"),
        ["OrganisationContacts"] = new("Organisations", "organisation contact", "organisation contacts"),
        ["Users"] = new("Users", "user", "users"),
        ["UserApiTokens"] = new("API tokens", "API token", "API tokens"),
        ["Sessions"] = new("Sessions", "session", "sessions"),
        ["Notifications"] = new("Notifications", "notification", "notifications"),
        ["Searches"] = new("Search", "search", "searches"),
        ["AuditLog"] = new("Audit log", "audit log entry", "audit log entries"),
        ["Webhooks"] = new("Webhooks", "webhook", "webhooks"),
        ["Integrations"] = new("Integrations", "integration", "integrations"),
        ["JiraIntegrations"] = new("Integrations", "Jira integration", "Jira integrations"),
        ["AzureDevopsIntegrations"] = new("Integrations", "Azure DevOps integration", "Azure DevOps integrations"),
        ["System"] = new("System", "system setting", "system settings"),
        ["SystemData"] = new("Import and export", "data export", "data exports"),
        ["SystemDataImport"] = new("Import and export", "data import", "data imports"),
        ["Ws"] = new("Real-time", "WebSocket connection", "WebSocket connections")
    };

    /// <summary>
    /// Summaries for actions whose method name does not describe what they do.
    /// Keyed by "Controller.Action".
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> SummaryOverrides = new Dictionary<string, string>
    {
        ["Sessions.GetSessions"] = "Open a session (log in)",
        ["Sessions.CloseSession"] = "Close the session (log out)",
        ["Assets.EnsureOne"] = "Create an asset unless it already exists",
        ["Assets.Enrich"] = "Get AI recommendations for an asset",
        ["Commands.UploadOutput"] = "Upload and process command output",
        ["Commands.RecommendTools"] = "Recommend tools with AI",
        ["Runners.PatchRunner"] = "Record runner heartbeat",
        ["Runners.BootRunner"] = "Register runner boot",
        ["Jobs.Claim"] = "Claim the next queued job (runners only)",
        ["Jobs.RenewLease"] = "Renew the lease of a running job (runners only)",
        ["Jobs.ReportResult"] = "Report the result of a job (runners only)",
        ["Jobs.Retry"] = "Retry a failed job",
        ["Jobs.Cancel"] = "Cancel a queued job",
        ["Searches.GetRecents"] = "List recent searches",
        ["Notifications.GetStream"] = "Stream notifications (server-sent events)",
        ["Ws.Get"] = "Open a WebSocket connection",
        ["Users.ExecuteAction"] = "Run an administrative action on a user",
        ["System.GetStatus"] = "Get system health",
        ["System.Get"] = "List exportable entities",
        ["SystemData.GetData"] = "Export data",
        ["SystemDataImport.ImportData"] = "Import data",
        ["FindingStats.GetStats"] = "Get finding statistics",
        ["AuditLog.GetStats"] = "Get audit log statistics",
        ["Reports.Send"] = "Send report by email",
        ["Reports.GetTemplates"] = "List report templates",
        ["Reports.CreateTemplate"] = "Upload report template",
        ["Findings.PutRemediation"] = "Update finding remediation",
        ["Findings.PostTriage"] = "Triage finding",
        ["Attachments.CreateMany"] = "Upload attachments",
        ["ProjectMembers.GetProjectMembers"] = "List project members",
        ["ProjectMembers.DeleteProjectMember"] = "Remove project member",
        ["Projects.GetProjectCategories"] = "List project categories",
        ["Commands.GetOutputParsers"] = "List output parsers",
        ["CommandSchedules.GetAll"] = "List all command schedules",
        ["CommandSchedules.GetMany"] = "List schedules of a command",
        ["CommandSchedules.CreateOne"] = "Schedule command",
        ["CommandSchedules.DeleteOne"] = "Delete command schedule",
        ["Repositories.CreateScan"] = "Scan repository",
        ["Users.GetActivity"] = "List user activity",
        ["System.GetUsage"] = "Get instance usage",
        ["System.GetAiSettings"] = "Get AI settings",
        ["System.UpdateAiSettings"] = "Update AI settings"
    };

    public static ApiResource Resolve(string controllerName) =>
        Resources.TryGetValue(controllerName, out var resource)
            ? resource
            : new ApiResource(controllerName, controllerName.ToLowerInvariant(), controllerName.ToLowerInvariant());
}
