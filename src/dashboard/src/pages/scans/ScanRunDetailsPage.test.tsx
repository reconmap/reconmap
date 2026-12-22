import { fireEvent, render, screen } from "@testing-library/react";
import { vi, describe, it, expect } from "vitest";
import ScanRunDetailsPage from "./ScanRunDetailsPage";
import { useScanRunQuery } from "api/scans";

vi.mock("react-i18next", () => ({
    useTranslation: () => ({ t: (key) => key }),
}));

vi.mock("react-router", () => ({
    useParams: () => ({ runId: "7" }),
    Link: ({ children, to }) => <a href={to}>{children}</a>,
}));

vi.mock("api/scans", () => ({
    useScanRunQuery: vi.fn(),
}));

const retry = vi.hoisted(() => vi.fn());
vi.mock("api/jobs", () => ({
    useRetryJobMutation: () => ({ mutate: retry, isPending: false }),
}));

vi.mock("components/ui/RelativeDateFormatter", () => ({
    default: () => <span>some time ago</span>,
}));

vi.mock("components/ui/PageTitle", () => ({
    default: () => null,
}));

const run = (overrides = {}) => ({
    id: 7,
    target: "example.com",
    objective: "Web scan",
    strategy: "Check TLS then ports",
    status: "running",
    createdAt: "2026-10-19T10:00:00Z",
    tasks: [
        { id: 1, position: 1, commandName: "testssl", executablePath: "testssl", arguments: "example.com", rationale: "Certificate checks", status: "succeeded" },
        { id: 2, position: 2, commandName: "Nmap", executablePath: "nmap", arguments: "-oX - example.com", status: "failed", error: "exec: nmap not found" },
    ],
    ...overrides,
});

describe("ScanRunDetailsPage", () => {
    it("shows strategy, resolved commands, per-tool status and errors", () => {
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({ data: run(), isLoading: false, isError: false });

        const { container } = render(<ScanRunDetailsPage />);

        expect(screen.getByText("Check TLS then ports")).toBeInTheDocument();
        expect(screen.getByText("nmap -oX - example.com")).toBeInTheDocument();
        expect(screen.getByText("exec: nmap not found")).toBeInTheDocument();
        expect(container.querySelector('[data-node-id="tool-1"]')).toHaveAttribute("data-status", "succeeded");
        expect(container.querySelector('[data-node-id="tool-2"]')).toHaveAttribute("data-status", "failed");
        expect(screen.getByText(/keeps running if you leave/)).toBeInTheDocument();
    });

    it("draws a parse node per tool, then aggregate and report nodes with their statuses", () => {
        const tasks = [
            { id: 1, position: 1, commandName: "testssl", status: "succeeded", parseStatus: "succeeded", assetsFound: 2, findingsFound: 5 },
            { id: 2, position: 2, commandName: "Nmap", status: "failed", parseStatus: "skipped" },
        ];
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({
            data: run({ status: "partial", tasks, aggregateStatus: "succeeded", assetsFound: 2, findingsFound: 5, reportStatus: "running" }),
            isLoading: false,
            isError: false,
        });

        const { container } = render(<ScanRunDetailsPage />);

        const status = (id: string) => container.querySelector(`[data-node-id="${id}"]`)?.getAttribute("data-status");
        expect(status("parse-1")).toBe("succeeded");
        expect(status("parse-2")).toBe("skipped");
        expect(status("aggregate")).toBe("succeeded");
        expect(status("report")).toBe("running");
        expect(screen.getByText("The tool failed.")).toBeInTheDocument();
        expect(screen.getByText("Working")).toBeInTheDocument();
        // Report still being generated: the run is not finished yet.
        expect(screen.getByText(/keeps running if you leave/)).toBeInTheDocument();
    });

    it("explains why the report was skipped", () => {
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({
            data: run({ status: "succeeded", aggregateStatus: "succeeded", reportStatus: "skipped", reportError: "No report template is available." }),
            isLoading: false,
            isError: false,
        });

        render(<ScanRunDetailsPage />);

        expect(screen.getByText("No report template is available.")).toBeInTheDocument();
        expect(screen.queryByText(/keeps running if you leave/)).not.toBeInTheDocument();
    });

    it("marks tasks whose arguments the AI adapted", () => {
        const tasks = [
            { id: 1, position: 1, commandName: "Nmap", executablePath: "nmap", arguments: "-p 22,443 -oX - example.com", argumentsAdapted: true, status: "queued" },
            { id: 2, position: 2, commandName: "testssl", executablePath: "testssl", arguments: "example.com", argumentsAdapted: false, status: "queued" },
        ];
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({ data: run({ tasks }), isLoading: false, isError: false });

        render(<ScanRunDetailsPage />);

        expect(screen.getAllByText("Adapted by AI")).toHaveLength(1);
    });

    it("does not show the keep-running hint once the scan has finished", () => {
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({ data: run({ status: "partial", reportStatus: "succeeded" }), isLoading: false, isError: false });

        render(<ScanRunDetailsPage />);

        expect(screen.queryByText(/keeps running if you leave/)).not.toBeInTheDocument();
    });

    it("names the runner of each tool and retries failed ones", () => {
        const tasks = [
            { id: 1, position: 1, commandName: "testssl", status: "running", jobId: 10, runnerName: "runner-a" },
            { id: 2, position: 2, commandName: "Nmap", status: "failed", jobId: 11, runnerName: "runner-b" },
        ];
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({ data: run({ tasks }), isLoading: false, isError: false });

        const { container } = render(<ScanRunDetailsPage />);

        expect(container.querySelector('[data-node-id="tool-1"]')).toHaveTextContent("runner-a");
        expect(container.querySelector('[data-node-id="tool-2"]')).toHaveTextContent("runner-b");
        fireEvent.click(screen.getByRole("button", { name: "Retry" }));
        expect(retry).toHaveBeenCalledWith(11, expect.anything());
    });

    it("shows an error when the scan cannot be loaded", () => {
        (vi.mocked(useScanRunQuery) as any).mockReturnValue({ data: undefined, isLoading: false, isError: true });

        render(<ScanRunDetailsPage />);

        expect(screen.getByText("The scan could not be loaded.")).toBeInTheDocument();
    });
});
