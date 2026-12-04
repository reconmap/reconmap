import { useMutation, useQueryClient, type QueryKey } from "@tanstack/react-query";
import { jsonOrThrow } from "utilities/requests";

/**
 * A write to the API: runs `request`, rejects when the response is not 2xx (so `onError` runs),
 * resolves with the parsed JSON body, and once settled refreshes every query under each of `queryKeys`.
 */
const useInvalidatingMutation = <TVariables = void, TData = any>(
    queryKeys: QueryKey[],
    request: (variables: TVariables) => Promise<Response>,
) => {
    const queryClient = useQueryClient();
    return useMutation<TData, Error, TVariables>({
        mutationFn: (variables) => request(variables).then((res) => jsonOrThrow<TData>(res)),
        // Not awaited: callers that navigate away (after a delete, say) should not wait for the refetch.
        onSettled: () => {
            queryKeys.forEach((queryKey) => queryClient.invalidateQueries({ queryKey }));
        },
    });
};

export default useInvalidatingMutation;
