import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { requestRepositories, requestRepositoryDelete } from "./requests/repositories";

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

export { useDeleteRepositoryMutation, useRepositoriesQuery };
