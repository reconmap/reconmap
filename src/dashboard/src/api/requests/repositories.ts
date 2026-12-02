import secureApiFetch from "services/api";
import type { ScanRun } from "api/requests/scans";

const API_BASE_URL = "/repositories";

type RepositoryAuthType = "none" | "token" | "runner";

export interface ProjectRepository {
    id: string;
    projectId: string;
    assetId: string;
    name: string;
    url: string;
    defaultBranch?: string | null;
    provider: string;
    authType: RepositoryAuthType;
    authUsername?: string | null;
    hasToken: boolean;
    lastScannedCommit?: string | null;
    lastScannedAt?: string | null;
}

export interface RepositoryInput {
    projectId?: string;
    url?: string;
    name?: string;
    defaultBranch?: string;
    authType?: RepositoryAuthType;
    authUsername?: string;
    /** Omit (or leave blank) to keep the stored token. */
    authToken?: string;
}

/** Throws with the API's message when a request is refused. */
const ensureOk = async (resp: Response) => {
    if (resp.ok) return resp;
    const text = await resp.text().catch(() => "");
    let message = text;
    try {
        const body = JSON.parse(text);
        message = typeof body === "string" ? body : body?.message || body?.title || text;
    } catch {
        // Plain-text error body.
    }
    throw new Error(message || `Request failed (${resp.status})`);
};

const jsonInit = (method: string, data: unknown): RequestInit => ({
    method,
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(data),
});

export const requestRepositories = (projectId: string, init?: RequestInit): Promise<ProjectRepository[]> =>
    secureApiFetch(`${API_BASE_URL}?` + new URLSearchParams({ projectId }), { ...init, method: "GET" })
        .then(ensureOk)
        .then((res) => res.json());

export const requestRepositoryPost = (data: RepositoryInput): Promise<ProjectRepository> =>
    secureApiFetch(API_BASE_URL, jsonInit("POST", data))
        .then(ensureOk)
        .then((res) => res.json());

export const requestRepositoryUpdate = (id: string, data: RepositoryInput): Promise<ProjectRepository> =>
    secureApiFetch(`${API_BASE_URL}/${id}`, jsonInit("PUT", data))
        .then(ensureOk)
        .then((res) => res.json());

export const requestRepositoryDelete = (id: string) =>
    secureApiFetch(`${API_BASE_URL}/${id}`, { method: "DELETE" }).then(ensureOk);

export const requestRepositoryScan = (id: string, objective?: string): Promise<ScanRun> =>
    secureApiFetch(`${API_BASE_URL}/${id}/scans`, jsonInit("POST", objective ? { objective } : {}))
        .then(ensureOk)
        .then((res) => res.json());
