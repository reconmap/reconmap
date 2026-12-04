import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { startRepositoryScan } from "services/scans/repository";
import { ensureUrlAsset } from "services/scans/url";
import { jsonOrThrow } from "utilities/requests";
import { isScanRunActive, requestScanRun, requestScanRunPost, requestScanRuns, type ScanRun } from "./requests/scans";

const POLL_INTERVAL_MS = 3000;

const useScanRunsQuery = (params: { projectId?: string; limit?: number } = {}) => {
    return useQuery({
        queryKey: ["scans", params],
        queryFn: ({ signal }) => requestScanRuns(params, { signal }),
        // Keep refreshing while anything is still in flight so progress shows without a reload.
        refetchInterval: (query) => (query.state.data?.some((run) => isScanRunActive(run)) ? POLL_INTERVAL_MS : false),
    });
};

const useScanRunQuery = (id: number | string) => {
    return useQuery({
        queryKey: ["scans", id],
        queryFn: ({ signal }) => requestScanRun(id, { signal }),
        refetchInterval: (query) => (isScanRunActive(query.state.data) ? POLL_INTERVAL_MS : false),
    });
};

interface ScanRequest {
    projectId: string;
    target: string;
    targetType: string;
    objective: string;
}

/**
 * Starts a scan of a target. A repository is first attached to the project so the runner can clone it,
 * and a URL is first recorded as an asset of the project.
 */
const useStartScanMutation = () => {
    const queryClient = useQueryClient();
    return useMutation<ScanRun, Error, ScanRequest>({
        mutationFn: async (scan) => {
            if (scan.targetType === "code_repo") {
                return startRepositoryScan(scan.projectId, scan.target, scan.objective);
            }
            if (scan.targetType === "url") {
                await ensureUrlAsset(scan.projectId, scan.target);
            }
            return requestScanRunPost(scan).then((res) => jsonOrThrow<ScanRun>(res));
        },
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["scans"] });
            queryClient.invalidateQueries({ queryKey: ["repositories"] });
            queryClient.invalidateQueries({ queryKey: ["assets"] });
        },
    });
};

export { useScanRunQuery, useScanRunsQuery, useStartScanMutation };
