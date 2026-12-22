import secureApiFetch from "services/api";
import { requestEntityPost } from "utilities/requests";

const API_BASE_URL = "/scans";

/** Status of a pipeline stage: tools, parse, aggregate and report. */
export type ScanStageStatus = "pending" | "queued" | "running" | "succeeded" | "failed" | "skipped";

export interface ScanRunTask {
    id: number;
    position: number;
    commandId: string;
    commandName: string;
    commandUsageId: string;
    executablePath?: string;
    arguments?: string;
    argumentsAdapted?: boolean;
    rationale?: string;
    status: "queued" | "running" | "succeeded" | "failed";
    error?: string;
    startedAt?: string;
    finishedAt?: string;
    parseStatus?: ScanStageStatus;
    parseError?: string;
    assetsFound?: number;
    findingsFound?: number;
    /** The latest job that ran this task, and the runner that claimed it. */
    jobId?: number;
    runnerName?: string;
}

export interface ScanRun {
    id: number;
    projectId: string;
    target: string;
    targetType: string;
    objective: string;
    strategy?: string;
    status: "queued" | "running" | "succeeded" | "failed" | "partial";
    createdAt?: string;
    aggregateStatus?: ScanStageStatus;
    assetsFound?: number;
    findingsFound?: number;
    reportStatus?: ScanStageStatus;
    reportId?: string;
    reportError?: string;
    tasks: ScanRunTask[];
}

const isStageFinished = (status?: ScanStageStatus) => status === undefined || status === "succeeded" || status === "failed" || status === "skipped";

/** True while the tools are running, or their output is still being parsed, aggregated or reported on. */
export const isScanRunActive = (run?: Pick<ScanRun, "status" | "reportStatus">) =>
    run?.status === "queued" || run?.status === "running" || (run !== undefined && !isStageFinished(run.reportStatus));

export const requestScanRuns = (params: { projectId?: string; limit?: number } = {}, init?: RequestInit): Promise<ScanRun[]> => {
    const query = new URLSearchParams();
    if (params.projectId) query.set("projectId", String(params.projectId));
    if (params.limit) query.set("limit", String(params.limit));
    return secureApiFetch(`${API_BASE_URL}?${query}`, { ...init, method: "GET" }).then((res) => res.json());
};

export const requestScanRun = (id: number | string, init?: RequestInit): Promise<ScanRun> =>
    secureApiFetch(`${API_BASE_URL}/${id}`, { ...init, method: "GET" }).then((res) => {
        if (!res.ok) throw new Error(`Scan ${id} could not be loaded`);
        return res.json();
    });

export const requestScanRunPost = (data: { projectId: string; target: string; targetType: string; objective: string }) =>
    requestEntityPost(API_BASE_URL, data);
