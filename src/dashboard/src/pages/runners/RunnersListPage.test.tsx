vi.mock("react-i18next", () => ({
    useTranslation: () => Object.assign([(key) => key], { t: (key) => key }),
}));

vi.mock("api/runners.js", () => ({
    useRunnersQuery: vi.fn(),
    useCreateRunnerMutation: () => ({ mutate: vi.fn() }),
    useDeleteRunnerMutation: () => ({ mutate: vi.fn() }),
}));

vi.mock("api/jobs", () => ({
    useJobsQuery: vi.fn(() => ({ data: [] })),
    useRetryJobMutation: () => ({ mutate: vi.fn() }),
    useCancelJobMutation: () => ({ mutate: vi.fn() }),
}));

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen } from "@testing-library/react";
import { useJobsQuery } from "api/jobs";
import { useRunnersQuery } from "api/runners";
import { MemoryRouter } from "react-router";
import RunnersListPage from "./RunnersListPage";

beforeAll(() => {
    HTMLDialogElement.prototype.showModal = vi.fn();
    HTMLDialogElement.prototype.close = vi.fn();
});

const renderPage = () =>
    render(
        <MemoryRouter initialEntries={["/runners"]}>
            <QueryClientProvider client={new QueryClient()}>
                <RunnersListPage />
            </QueryClientProvider>
        </MemoryRouter>,
    );

it("renders the header, breadcrumbs and actions", () => {
    (useRunnersQuery as any).mockReturnValue({ data: [], isLoading: false, isFetching: false, refetch: vi.fn() });

    const { container } = renderPage();

    expect(container.querySelector("nav.breadcrumb")).not.toBeNull();
    expect(screen.getByRole("heading", { level: 1, name: "Runners" })).not.toBeNull();
    expect(screen.getByRole("button", { name: "Refresh" })).not.toBeNull();
    expect(screen.getByRole("button", { name: "New runner…" })).not.toBeNull();
});

it("refetches the runners when Refresh is clicked", () => {
    const refetch = vi.fn();
    (useRunnersQuery as any).mockReturnValue({ data: [], isLoading: false, isFetching: false, refetch });

    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Refresh" }));

    expect(refetch).toHaveBeenCalledTimes(1);
});

it("opens the new runner dialog when New runner is clicked", () => {
    (useRunnersQuery as any).mockReturnValue({ data: [], isLoading: false, isFetching: false, refetch: vi.fn() });

    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "New runner…" }));

    expect(HTMLDialogElement.prototype.showModal).toHaveBeenCalled();
});

it("shows what each runner is running", () => {
    (useRunnersQuery as any).mockReturnValue({
        data: [{ id: 1, name: "busy" }, { id: 2, name: "idle" }],
        isLoading: false,
        isFetching: false,
        refetch: vi.fn(),
    });
    (useJobsQuery as any).mockImplementation(({ status }) => ({
        data: status === "running" ? [{ id: 7, status: "running", runnerId: 1, commandName: "Nmap" }] : [],
    }));

    renderPage();

    expect(screen.getByRole("link", { name: "busy" }).closest("tr")).toHaveTextContent("Nmap");
    expect(screen.getByRole("link", { name: "idle" }).closest("tr")).not.toHaveTextContent("Nmap");
});
