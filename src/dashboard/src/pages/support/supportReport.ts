import type { ServiceStatus, SystemHealth } from "api/system";

interface SupportReportInput {
    generatedAt: Date;
    user: { id?: string | number; role?: string } | null | undefined;
    client: {
        url: string;
        build: string | undefined;
        userAgent: string;
        browserLanguage: string;
        uiLanguage: string;
        timeZone: string;
        viewport: string;
        screen: string;
        online: boolean;
        cookiesEnabled: boolean;
        sseState: string;
    };
    configuration: {
        apiUrl: string;
        notificationsUrl: string;
        keycloakUrl: string;
        keycloakRealm: string;
        keycloakClientId: string;
        contextPath: string;
    };
    health: { data?: SystemHealth; isLoading: boolean; error?: unknown };
}

const formatService = (status: ServiceStatus): string =>
    status.reachable ? `ok (${status.latencyMs} ms)` : "DOWN";

const formatHealth = (health: SupportReportInput["health"]): [string, string][] => {
    if (health.isLoading) {
        return [["Status", "checking…"]];
    }
    if (health.error || !health.data) {
        const message = health.error instanceof Error ? health.error.message : String(health.error ?? "no data");
        return [["Status", `UNREACHABLE (${message})`]];
    }
    const { data } = health;
    return [
        ["REST API", "ok"],
        ["Database", formatService(data.databaseServer)],
        ["Key-value store", formatService(data.keyValueServer)],
        ["Message queue", formatService(data.messageQueueServer)],
        [
            "MCP server",
            data.mcpServer.configured
                ? formatService({ reachable: data.mcpServer.reachable, latencyMs: data.mcpServer.latencyMs ?? 0 })
                : "not configured",
        ],
        ["Attachments storage", data.attachmentsDirectory ? "writable" : "NOT WRITABLE"],
    ];
};

const section = (title: string, rows: [string, string][]): string => {
    const width = Math.max(...rows.map(([label]) => label.length));
    const lines = rows.map(([label, value]) => `${(label + ":").padEnd(width + 2)}${value}`);
    return [`## ${title}`, ...lines].join("\n");
};

const buildSupportReport = ({ generatedAt, user, client, configuration, health }: SupportReportInput): string =>
    [
        `# Reconmap support report (${generatedAt.toISOString()})`,
        section("Dashboard", [
            ["URL", client.url],
            ["Build", client.build || "(development)"],
            ["UI language", client.uiLanguage],
        ]),
        section("Browser", [
            ["User agent", client.userAgent],
            ["Language", client.browserLanguage],
            ["Time zone", client.timeZone],
            ["Viewport", client.viewport],
            ["Screen", client.screen],
            ["Online", client.online ? "yes" : "no"],
            ["Cookies", client.cookiesEnabled ? "enabled" : "disabled"],
        ]),
        section("User", [
            ["ID", String(user?.id ?? "(unknown)")],
            ["Role", user?.role ?? "(none)"],
        ]),
        section("Configuration", [
            ["API URL", configuration.apiUrl],
            ["Notifications URL", configuration.notificationsUrl],
            ["Keycloak URL", configuration.keycloakUrl],
            ["Keycloak realm", configuration.keycloakRealm],
            ["Keycloak client", configuration.keycloakClientId],
            ["Context path", configuration.contextPath],
        ]),
        section("Services", [...formatHealth(health), ["Notifications (SSE)", client.sseState]]),
    ].join("\n\n") + "\n";

export { buildSupportReport };
export type { SupportReportInput };
