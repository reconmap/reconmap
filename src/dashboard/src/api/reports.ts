import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { requestEntityPost } from "utilities/requests";
import { requestReportDelete, requestReportPost, requestReports, requestReportsTemplates } from "./requests/reports";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useReportsQuery = (params: any) => {
    return useQuery({
        queryKey: ["reports", params],
        queryFn: ({ signal }) => requestReports(params, { signal }).then((res) => res.json()),
    });
};

const useReportsTemplatesQuery = (params: any) => {
    return useQuery({
        queryKey: ["reports", "templates", params],
        queryFn: ({ signal }) => requestReportsTemplates(params, { signal }).then((res) => res.json()),
    });
};

const useDeleteReportMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (reportId: string) => requestReportDelete(reportId),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["reports"] });
        },
    });
};

const useCreateReportMutation = () =>
    useInvalidatingMutation([["reports"]], (report: Record<string, any>) => requestReportPost(report));

/** Takes FormData because a template is uploaded as a file. */
const useCreateReportTemplateMutation = () =>
    useInvalidatingMutation([["reports"]], (template: FormData) => requestEntityPost(`/reports/templates`, template));

const useSendReportMutation = () =>
    useInvalidatingMutation([], ({ reportId, delivery }: { reportId: string; delivery: Record<string, any> }) =>
        requestEntityPost(`/reports/${reportId}/send`, delivery),
    );

export {
    useCreateReportMutation,
    useCreateReportTemplateMutation,
    useDeleteReportMutation,
    useReportsQuery,
    useReportsTemplatesQuery,
    useSendReportMutation,
};
