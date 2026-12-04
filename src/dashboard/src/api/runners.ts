import { useQuery } from "@tanstack/react-query";
import { requestRunner, requestRunnerDelete, requestRunnerPost, requestRunners } from "./requests/runners";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useRunnersQuery = () => {
    return useQuery({
        queryKey: ["runners"],
        queryFn: ({ signal }) => requestRunners({ signal }),
    });
};

export const useRunnerQuery = (runnerId: number) => {
    return useQuery({
        queryKey: ["runners", runnerId],
        queryFn: ({ signal }) => requestRunner(runnerId, { signal }),
    });
};

/** Resolves with the new runner's credentials, which the API shows only once. */
const useCreateRunnerMutation = () =>
    useInvalidatingMutation([["runners"]], (runner: Record<string, any>) => requestRunnerPost(runner));

const useDeleteRunnerMutation = () =>
    useInvalidatingMutation([["runners"]], (runnerId: number) => requestRunnerDelete(runnerId));

export { useCreateRunnerMutation, useDeleteRunnerMutation, useRunnersQuery };
