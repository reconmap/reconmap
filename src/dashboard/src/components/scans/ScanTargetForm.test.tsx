import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { vi, describe, it, expect, beforeEach } from "vitest";
import ScanTargetForm from "./ScanTargetForm";
import { ensureUrlAsset } from "services/scans/url";
import { startRepositoryScan } from "services/scans/repository";
import { requestScanRunPost } from "api/requests/scans";
import { useProjectsQuery } from "api/projects";
import { toast } from "components/ui/toast";

const navigate = vi.fn();
vi.mock("react-router", () => ({
    useNavigate: () => navigate,
}));

vi.mock("react-i18next", () => ({
    useTranslation: () => ({
        t: (key) => key
    }),
}));

vi.mock("api/projects.js", () => ({
    useProjectsQuery: vi.fn(),
}));

vi.mock("api/requests/scans.js", () => ({
    requestScanRunPost: vi.fn(),
}));

vi.mock("services/scans/url", () => ({
    ensureUrlAsset: vi.fn(),
}));

vi.mock("services/scans/repository", () => ({
    startRepositoryScan: vi.fn(),
}));

vi.mock("components/ui/toast", () => ({
    toast: { success: vi.fn(), error: vi.fn() },
}));

const renderForm = () =>
    render(
        <QueryClientProvider client={new QueryClient()}>
            <ScanTargetForm />
        </QueryClientProvider>,
    );

const jsonResponse = (body: unknown, status: number) => new Response(JSON.stringify(body), { status });

const PLACEHOLDER = "e.g. https://example.com, 192.168.1.1, example.com";

describe("ScanTargetForm", () => {
    const mockProjects = {
        data: [
            { id: "018f0000-0000-7000-8000-000000000001", name: "Project Alpha" },
            { id: "018f0000-0000-7000-8000-000000000002", name: "Project Beta" },
        ],
    };

    const fillAndSubmit = (projectId: string, target: string, objective?: string) => {
        const comboboxes = screen.getAllByRole("combobox");
        fireEvent.change(comboboxes[0], { target: { value: projectId } });
        if (objective) fireEvent.change(comboboxes[1], { target: { value: objective } });
        fireEvent.change(screen.getByPlaceholderText(PLACEHOLDER), { target: { value: target } });
        fireEvent.click(screen.getByRole("button", { name: "Start scan" }));
    };

    beforeEach(() => {
        vi.clearAllMocks();
        (vi.mocked(useProjectsQuery) as any).mockReturnValue({
            data: mockProjects,
            isLoading: false,
        });
        (vi.mocked(requestScanRunPost) as any).mockImplementation(() =>
            Promise.resolve(jsonResponse({ id: 99 }, 201)),
        );
    });

    it("renders form elements correctly", () => {
        renderForm();
        expect(screen.getByText("Project")).toBeInTheDocument();
        expect(screen.getByText("Target")).toBeInTheDocument();
        expect(screen.getByText("Objective")).toBeInTheDocument();
        expect(screen.getByRole("button", { name: "Start scan" })).toBeInTheDocument();
    });

    it("creates a scan run with the chosen objective, registers URL assets and opens the run page", async () => {
        vi.mocked(ensureUrlAsset).mockResolvedValue({} as any);

        renderForm();
        fillAndSubmit("018f0000-0000-7000-8000-000000000001", "https://target-url.com", "Web scan");

        await waitFor(() => {
            expect(ensureUrlAsset).toHaveBeenCalledWith("018f0000-0000-7000-8000-000000000001", "https://target-url.com");
            expect(requestScanRunPost).toHaveBeenCalledWith({
                target: "https://target-url.com",
                targetType: "url",
                objective: "Web scan",
                projectId: "018f0000-0000-7000-8000-000000000001",
            });
            expect(navigate).toHaveBeenCalledWith("/scans/runs/99");
        });
    });

    it("does NOT call ensureUrlAsset if target is not a URL", async () => {
        renderForm();
        fillAndSubmit("018f0000-0000-7000-8000-000000000002", "192.168.1.1");

        await waitFor(() => {
            expect(ensureUrlAsset).not.toHaveBeenCalled();
            expect(requestScanRunPost).toHaveBeenCalledWith({
                target: "192.168.1.1",
                targetType: "ip",
                objective: "Full reconnaissance",
                projectId: "018f0000-0000-7000-8000-000000000002",
            });
        });
    });

    it("shows the server message and stays on the page when the scan cannot be started", async () => {
        (vi.mocked(requestScanRunPost) as any).mockImplementation(() =>
            Promise.resolve(jsonResponse({ message: "No tool supports this objective" }, 400)),
        );

        renderForm();
        fillAndSubmit("018f0000-0000-7000-8000-000000000001", "192.168.1.1", "Code audit");

        await waitFor(() => expect(toast.error).toHaveBeenCalledWith("No tool supports this objective"));
        expect(navigate).not.toHaveBeenCalled();
    });

    it("scans git repositories through the project's repositories", async () => {
        vi.mocked(startRepositoryScan).mockResolvedValue({ id: 123 } as any);

        renderForm();
        fillAndSubmit("018f0000-0000-7000-8000-000000000001", "git@github.com:acme/app.git", "Code audit");

        await waitFor(() => {
            expect(startRepositoryScan).toHaveBeenCalledWith("018f0000-0000-7000-8000-000000000001", "git@github.com:acme/app.git", "Code audit");
            expect(navigate).toHaveBeenCalledWith("/scans/runs/123");
        });
        expect(requestScanRunPost).not.toHaveBeenCalled();
        expect(ensureUrlAsset).not.toHaveBeenCalled();
    });
});
