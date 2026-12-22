import { fireEvent, render, screen } from "@testing-library/react";
import { useJobsQuery } from "api/jobs";
import { MemoryRouter } from "react-router";
import { beforeEach, expect, it, vi } from "vitest";
import JobsTable from "./JobsTable";

const { cancel, retry } = vi.hoisted(() => ({ cancel: vi.fn(), retry: vi.fn() }));

vi.mock("react-i18next", () => ({ useTranslation: () => ({ t: (key) => key }) }));
vi.mock("api/jobs", () => ({
    useJobsQuery: vi.fn(),
    useCancelJobMutation: () => ({ mutate: cancel, isPending: false }),
    useRetryJobMutation: () => ({ mutate: retry, isPending: false }),
}));

const renderTable = (result: object) => {
    (vi.mocked(useJobsQuery) as any).mockReturnValue(result);
    render(
        <MemoryRouter>
            <JobsTable runnerId={3} emptyMessage="Nothing here" />
        </MemoryRouter>,
    );
};

beforeEach(() => vi.clearAllMocks());

it("shows jobs with their scan, duration and error", () => {
    renderTable({
        data: [
            {
                id: 1,
                status: "failed",
                commandName: "Nmap",
                commandLine: "nmap example.com",
                projectName: "Acme",
                scanRunId: 9,
                error: "exec: nmap not found",
                startedAt: "2026-01-01T10:00:00Z",
                finishedAt: "2026-01-01T10:01:05Z",
                canRetry: false,
            },
        ],
    });

    expect(useJobsQuery).toHaveBeenCalledWith({ runnerId: 3, status: undefined });
    for (const text of ["Failed", "Nmap", "nmap example.com", "Acme", "exec: nmap not found", "1m 5s"]) {
        expect(screen.getByText(text)).toBeInTheDocument();
    }
    expect(screen.getByRole("link", { name: "#9" })).toHaveAttribute("href", "/scans/runs/9");
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
});

it("offers to cancel queued jobs and retry failed ones", () => {
    renderTable({
        data: [
            { id: 1, status: "queued", canRetry: false },
            { id: 2, status: "failed", canRetry: true },
            { id: 3, status: "running", canRetry: false },
        ],
    });

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(cancel).toHaveBeenCalledWith(1, expect.anything());
    expect(retry).toHaveBeenCalledWith(2, expect.anything());
});

it("tells an empty list from one that could not be loaded", () => {
    renderTable({ data: [] });
    expect(screen.getByText(/Nothing here/)).toBeInTheDocument();

    renderTable({ data: undefined, isError: true });
    expect(screen.getByText("The jobs could not be loaded.")).toBeInTheDocument();
});
