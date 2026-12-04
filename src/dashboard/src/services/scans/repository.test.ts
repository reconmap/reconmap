import { beforeEach, describe, expect, it, vi } from "vitest";
import { requestRepositories, requestRepositoryPost, requestRepositoryScan } from "api/requests/repositories";
import { startRepositoryScan } from "./repository";

vi.mock("api/requests/repositories", () => ({
    requestRepositories: vi.fn(),
    requestRepositoryPost: vi.fn(),
    requestRepositoryScan: vi.fn(),
}));

describe("startRepositoryScan", () => {
    beforeEach(() => {
        vi.clearAllMocks();
        vi.mocked(requestRepositoryScan).mockResolvedValue({ id: 7 } as any);
    });

    it("reuses a repository already attached to the project", async () => {
        vi.mocked(requestRepositories).mockResolvedValue([{ id: "r1", url: "git@github.com:acme/app.git" }] as any);

        const run = await startRepositoryScan("p1", " git@github.com:acme/app.git ", "Code audit");

        expect(requestRepositoryPost).not.toHaveBeenCalled();
        expect(requestRepositoryScan).toHaveBeenCalledWith("r1", "Code audit");
        expect(run).toEqual({ id: 7 });
    });

    it("attaches a new repository before scanning it", async () => {
        vi.mocked(requestRepositories).mockResolvedValue([]);
        vi.mocked(requestRepositoryPost).mockResolvedValue({ id: "r2" } as any);

        await startRepositoryScan("p1", "https://gitlab.com/acme/api.git", "Code audit");

        expect(requestRepositoryPost).toHaveBeenCalledWith({ projectId: "p1", url: "https://gitlab.com/acme/api.git" });
        expect(requestRepositoryScan).toHaveBeenCalledWith("r2", "Code audit");
    });

    it("refuses an empty URL", async () => {
        await expect(startRepositoryScan("p1", "  ", "Code audit")).rejects.toThrow("Repository URL is required");
    });
});
