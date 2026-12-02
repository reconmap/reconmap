import { requestRepositories, requestRepositoryPost, requestRepositoryScan } from "api/requests/repositories";

/**
 * Scans a git repository: attaches it to the project (once) so the runner clones it, then queues the scan.
 * Private repositories need credentials, which are set on the project's Repositories tab.
 */
export const startRepositoryScan = async (projectId: string, url: string, objective: string) => {
    const normalizedUrl = url.trim();
    if (!normalizedUrl) {
        throw new Error("Repository URL is required");
    }

    const existing = (await requestRepositories(projectId)).find((repository) => repository.url === normalizedUrl);
    const repository = existing ?? (await requestRepositoryPost({ projectId, url: normalizedUrl }));

    return requestRepositoryScan(repository.id, objective);
};
