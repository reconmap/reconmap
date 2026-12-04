import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
    requestRepositories,
    requestRepositoryDelete,
    requestRepositoryPost,
    requestRepositoryScan,
    requestRepositoryUpdate,
    type ProjectRepository,
    type RepositoryInput,
} from "./requests/repositories";

const useRepositoriesQuery = (projectId?: string) =>
    useQuery({
        queryKey: ["repositories", projectId],
        queryFn: ({ signal }) => requestRepositories(projectId!, { signal }),
        enabled: Boolean(projectId),
    });

const useDeleteRepositoryMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (repositoryId: string) => requestRepositoryDelete(repositoryId),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["repositories"] });
            queryClient.invalidateQueries({ queryKey: ["assets"] });
        },
    });
};

/**
 * Adds a repository, or updates it when `repositoryId` is given. Resolves with the saved repository.
 * The API keeps an asset for each repository, so assets are refreshed too.
 */
const useSaveRepositoryMutation = () => {
    const queryClient = useQueryClient();
    return useMutation<ProjectRepository, Error, { repositoryId?: string; repository: RepositoryInput }>({
        mutationFn: ({ repositoryId, repository }) =>
            repositoryId ? requestRepositoryUpdate(repositoryId, repository) : requestRepositoryPost(repository),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["repositories"] });
            queryClient.invalidateQueries({ queryKey: ["assets"] });
        },
    });
};

/** Queues a scan of a repository. Resolves with the new scan run. */
const useScanRepositoryMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (repositoryId: string) => requestRepositoryScan(repositoryId),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["scans"] });
        },
    });
};

export { useDeleteRepositoryMutation, useRepositoriesQuery, useSaveRepositoryMutation, useScanRepositoryMutation };
