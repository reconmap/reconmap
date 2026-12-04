import secureApiFetch from "services/api";

const requestEntity = (url: string, init?: RequestInit) => {
    return secureApiFetch(url, { ...init, method: "GET" });
};

const requestEntities = (url: string, params?: Record<string, string>, init?: RequestInit) => {
    const fullUrl = url + (params ? "?" + new URLSearchParams(params).toString() : "");
    return secureApiFetch(fullUrl, { ...init, method: "GET" });
};

const requestEntityPost = (url: string, data?: FormData | Record<string, string | number>, init?: RequestInit) => {
    const params: RequestInit = {
        ...init,
        method: "POST",
    };
    if (data) {
        const isFormData = data instanceof FormData;
        if (isFormData) {
            params.body = data;
        } else {
            params.body = JSON.stringify(data);
            params.headers = {
                "Content-Type": "application/json",
            };
        }
    }
    return secureApiFetch(url, params);
};

const requestEntityPut = (url: string, data: Record<string, string>) => {
    return secureApiFetch(url, {
        method: "PUT",
        body: JSON.stringify(data),
        headers: {
            "Content-Type": "application/json",
        },
    });
};

const requestEntityPatch = (url: string, data: Record<string, string>) => {
    return secureApiFetch(url, {
        method: "PATCH",
        body: JSON.stringify(data),
        headers: {
            "Content-Type": "application/json",
        },
    });
};

const requestEntityDelete = (url: string) => {
    return secureApiFetch(url, {
        method: "DELETE",
    });
};

const requestEntitiesDelete = (url: string, data: any) => {
    return secureApiFetch(url, {
        method: "DELETE",
        body: JSON.stringify(data),
        headers: {
            "Content-Type": "application/json",
        },
    });
};

export { requestEntities, requestEntity, requestEntityDelete, requestEntitiesDelete, requestEntityPatch, requestEntityPost, requestEntityPut };

/** A failed API response: `status` is the HTTP status, `message` the server's explanation when it gave one. */
class ApiError extends Error {
    readonly status: number;

    constructor(status: number, message: string) {
        super(message);
        this.name = "ApiError";
        this.status = status;
    }
}

const readBody = async (resp: Response): Promise<unknown> => {
    const text = await resp.text().catch(() => "");
    if (text === "") return null;
    try {
        return JSON.parse(text);
    } catch {
        return text;
    }
};

const errorMessage = (body: unknown, status: number): string => {
    if (typeof body === "string" && body.trim() !== "") return body;
    if (body && typeof body === "object") {
        const { message, detail, title } = body as Record<string, unknown>;
        for (const candidate of [message, detail, title]) {
            if (typeof candidate === "string" && candidate !== "") return candidate;
        }
    }
    return `The request failed with status ${status}.`;
};

/**
 * Resolves with the parsed JSON body of a successful response (null when it has no body),
 * and rejects with an ApiError when the status is not 2xx. Use it in every `mutationFn`
 * so that `onError` runs when the server refuses the request.
 */
const jsonOrThrow = async <T = any>(resp: Response): Promise<T> => {
    const body = await readBody(resp);
    if (!resp.ok) {
        throw new ApiError(resp.status, errorMessage(body, resp.status));
    }
    return body as T;
};

export { ApiError, jsonOrThrow };
