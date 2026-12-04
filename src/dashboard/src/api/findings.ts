import useInvalidatingMutation from "./useInvalidatingMutation";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { jsonOrThrow, requestEntityPost, requestEntityPut } from "utilities/requests";
import {
    normalizeFindingForSave,
    requestFindings,
    requestFindingsStats,
    requestFinding,
    requestFindingCategories,
    requestFindingCategoryDelete,
    requestFindingDelete,
    requestFindingPatch,
    requestFindingPost,
    requestFindingTriage,
} from "./requests/findings";

const useFindingsQuery = (params: any) => {
    return useQuery({
        queryKey: ["findings", params],
        queryFn: ({ signal }) => requestFindings(params, { signal }),
        placeholderData: keepPreviousData,
    });
};

const useFindingCategoriesQuery = (params: any) => {
    return useQuery({
        queryKey: ["findings", "categories", params],
        queryFn: ({ signal }) => requestFindingCategories(params, { signal }).then((res) => res.json()),
    });
};

const useFindingsStatsQuery = (params: any) => {
    return useQuery({
        queryKey: ["findings", "stats", params],
        queryFn: ({ signal }) => requestFindingsStats(params, { signal }).then((res) => res.json()),
    });
};

const useFindingQuery = (findingId: string) => {
    return useQuery({
        queryKey: ["findings", findingId],
        queryFn: ({ signal }) => requestFinding(findingId, { signal }).then((res) => res.json()),
    });
};


const useDeleteFindingMutation = () => useInvalidatingMutation([["findings"]], (findingId: string) => requestFindingDelete(findingId));

/** The API deletes one finding per request, so a selection is deleted with one request per finding. */
const useDeleteFindingsMutation = () => {
    const queryClient = useQueryClient();
    return useMutation<void, Error, string[]>({
        mutationFn: async (findingIds) => {
            await Promise.all(findingIds.map((findingId) => requestFindingDelete(findingId).then(jsonOrThrow)));
        },
        onSettled: () => queryClient.invalidateQueries({ queryKey: ["findings"] }),
    });
};

const useCreateFindingMutation = () => useInvalidatingMutation([["findings"]], (finding: any) => requestFindingPost(finding));

const useUpdateFindingMutation = () =>
    useInvalidatingMutation([["findings"]], ({ findingId, finding }: { findingId: string; finding: any }) =>
        requestEntityPut(`/findings/${findingId}`, normalizeFindingForSave(finding)),
    );

const usePatchFindingMutation = () =>
    useInvalidatingMutation([["findings"]], ({ findingId, data }: { findingId: string; data: Record<string, unknown> }) =>
        requestFindingPatch(findingId, data),
    );

const useCloneFindingMutation = () =>
    useInvalidatingMutation<string, { findingId: string }>([["findings"]], (findingId) =>
        requestEntityPost(`/findings/${findingId}/clone`),
    );

const useFindingRemediationMutation = () =>
    useInvalidatingMutation([["findings"]], (findingId: string) => requestEntityPut(`/findings/${findingId}/remediation`, {}));

const useCreateFindingCategoryMutation = () =>
    useInvalidatingMutation([["findings"]], (category: any) => requestEntityPost(`/findings/categories`, category));

const useUpdateFindingCategoryMutation = () =>
    useInvalidatingMutation([["findings"]], ({ categoryId, category }: { categoryId: number; category: any }) =>
        requestEntityPut(`/findings/categories/${categoryId}`, category),
    );

const useDeleteFindingCategoryMutation = () =>
    useInvalidatingMutation([["findings"]], (findingCategoryId: number) => requestFindingCategoryDelete(findingCategoryId));

const useFindingTriageMutation = () => {
    return useMutation({
        mutationFn: (findingId: string) => requestFindingTriage(findingId).then((res) => res.json()),
    });
};

export {
    useCloneFindingMutation,
    useCreateFindingCategoryMutation,
    useCreateFindingMutation,
    useDeleteFindingCategoryMutation,
    useDeleteFindingMutation,
    useDeleteFindingsMutation,
    useFindingCategoriesQuery,
    useFindingQuery,
    useFindingRemediationMutation,
    useFindingsQuery,
    useFindingsStatsQuery,
    useFindingTriageMutation,
    usePatchFindingMutation,
    useUpdateFindingCategoryMutation,
    useUpdateFindingMutation,
};
