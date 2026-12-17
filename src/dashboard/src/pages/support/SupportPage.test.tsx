import { act, fireEvent, render, screen } from "@testing-library/react";
import { AuthContext } from "contexts/AuthContext";
import { buildSupportReport, type SupportReportInput } from "./supportReport";

const { healthQuery } = vi.hoisted(() => ({ healthQuery: vi.fn() }));

vi.mock("api/system.js", () => ({
    useSystemHealthQuery: () => healthQuery(),
}));

import SupportPage from "./SupportPage";

const healthy = {
    attachmentsDirectory: true,
    databaseServer: { reachable: true, latencyMs: 3 },
    keyValueServer: { reachable: true, latencyMs: 1 },
    messageQueueServer: { reachable: false, latencyMs: 12 },
    mcpServer: { configured: false, reachable: false, latencyMs: null },
};

const baseInput: SupportReportInput = {
    generatedAt: new Date("2026-12-17T10:00:00Z"),
    user: { id: 7, role: "administrator" },
    client: {
        url: "https://reconmap.example",
        build: "abc123",
        userAgent: "TestAgent/1.0",
        browserLanguage: "en-GB, en",
        uiLanguage: "en",
        timeZone: "Europe/Madrid",
        viewport: "1280x800",
        screen: "1920x1080 @1x",
        online: true,
        cookiesEnabled: true,
        sseState: "Open",
    },
    configuration: {
        apiUrl: "https://api.example",
        notificationsUrl: "https://ws.example",
        keycloakUrl: "https://login.example",
        keycloakRealm: "reconmap",
        keycloakClientId: "dashboard",
        contextPath: "/",
    },
    health: { data: healthy, isLoading: false },
};

describe("buildSupportReport", () => {
    it("includes client, configuration and service details", () => {
        const report = buildSupportReport(baseInput);

        expect(report).toContain("2026-12-17T10:00:00.000Z");
        expect(report).toContain("abc123");
        expect(report).toContain("Europe/Madrid");
        expect(report).toContain("https://login.example");
        expect(report).toMatch(/Database:\s+ok \(3 ms\)/);
        expect(report).toMatch(/Message queue:\s+DOWN/);
        expect(report).toMatch(/MCP server:\s+not configured/);
        expect(report).toMatch(/Notifications \(SSE\):\s+Open/);
    });

    it("reports an unreachable API", () => {
        const report = buildSupportReport({ ...baseInput, health: { isLoading: false, error: new Error("Failed to fetch") } });

        expect(report).toContain("UNREACHABLE (Failed to fetch)");
    });

    it("marks development builds and leaves out personal details", () => {
        const report = buildSupportReport({
            ...baseInput,
            user: { id: 7, role: "user", fullName: "Jane Doe", email: "jane@example.com" } as SupportReportInput["user"],
            client: { ...baseInput.client, build: undefined },
        });

        expect(report).toContain("(development)");
        expect(report).not.toContain("Jane Doe");
        expect(report).not.toContain("jane@example.com");
    });
});

describe("SupportPage", () => {
    beforeEach(() => {
        healthQuery.mockReturnValue({ data: healthy, isLoading: false, isFetching: false, refetch: vi.fn() });
        Object.assign(navigator, { clipboard: { writeText: vi.fn().mockResolvedValue(undefined) } });
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    const renderPage = () =>
        render(
            <AuthContext.Provider value={{ user: { id: 7, role: "administrator" } }}>
                <SupportPage />
            </AuthContext.Provider>,
        );

    it("shows the report", () => {
        renderPage();

        expect(screen.getByLabelText("Support report").textContent).toContain("Reconmap support report");
    });

    it("says Copied for a few seconds after copying", async () => {
        vi.useFakeTimers();
        renderPage();

        await act(async () => {
            fireEvent.click(screen.getByText("Copy to clipboard"));
        });

        expect(navigator.clipboard.writeText).toHaveBeenCalledWith(expect.stringContaining("Reconmap support report"));
        expect(screen.getByText("Copied")).toBeTruthy();

        act(() => {
            vi.advanceTimersByTime(2000);
        });

        expect(screen.getByText("Copy to clipboard")).toBeTruthy();
    });
});
