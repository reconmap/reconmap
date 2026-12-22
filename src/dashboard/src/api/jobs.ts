import { useQuery } from "@tanstack/react-query";
import { jsonOrThrow } from "utilities/requests";
import { type Job, requestJobCancel, requestJobRetry, requestJobs } from "./requests/jobs";
import useInvalidatingMutation from "./useInvalidatingMutation";

const POLL_INTERVAL_MS = 5000;

/** Jobs start without any action in the dashboard, so the list always keeps refreshing. */
export const useJobsQuery = (params: { runnerId?: number | string; status?: Job["status"]; limit?: number } = {}) => {
    const query = Object.fromEntries(
        Object.entries(params)
            .filter(([, value]) => value !== undefined)
            .map(([key, value]) => [key, String(value)]),
    );
    return useQuery({
        queryKey: ["jobs", query],
        queryFn: ({ signal }) => requestJobs(query, { signal }).then((res) => jsonOrThrow<Job[]>(res)),
        refetchInterval: POLL_INTERVAL_MS,
    });
};

export const useRetryJobMutation = () => useInvalidatingMutation([["jobs"], ["scans"]], (jobId: number) => requestJobRetry(jobId));

export const useCancelJobMutation = () => useInvalidatingMutation([["jobs"], ["scans"]], (jobId: number) => requestJobCancel(jobId));
