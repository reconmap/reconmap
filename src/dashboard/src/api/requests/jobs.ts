import { requestEntities, requestEntityPost } from "utilities/requests";

const API_BASE_URL = "/jobs";

/** One execution of a command on a runner. */
export interface Job {
    id: number;
    status: "queued" | "running" | "succeeded" | "failed" | "cancelled";
    commandId?: string;
    commandName?: string;
    commandLine?: string;
    projectId?: string;
    projectName?: string;
    runnerId?: number;
    runnerName?: string;
    scanRunId?: number;
    error?: string;
    createdAt?: string;
    startedAt?: string;
    finishedAt?: string;
    canRetry: boolean;
}

export const requestJobs = (params: Record<string, string>, init?: RequestInit) => requestEntities(API_BASE_URL, params, init);

export const requestJobRetry = (jobId: number) => requestEntityPost(`${API_BASE_URL}/${jobId}/retry`);

export const requestJobCancel = (jobId: number) => requestEntityPost(`${API_BASE_URL}/${jobId}/cancel`);
