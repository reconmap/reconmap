import { beforeEach, describe, expect, it, vi } from "vitest";

const secureApiFetch = vi.hoisted(() => vi.fn());

vi.mock("services/api", () => ({
    default: secureApiFetch,
}));

import { ApiError, jsonOrThrow, requestEntities, requestEntity, requestEntityPost } from "./requests";

describe("requests", () => {
    const signal = new AbortController().signal;

    beforeEach(() => {
        secureApiFetch.mockReset();
        secureApiFetch.mockResolvedValue(new Response(null, { status: 204 }));
    });

    it("forwards the signal of a GET request", async () => {
        await requestEntity("/tasks/1", { signal });

        expect(secureApiFetch).toHaveBeenCalledWith("/tasks/1", { signal, method: "GET" });
    });

    it("forwards the signal of a GET request with params", async () => {
        await requestEntities("/tasks", { keywords: "xss" }, { signal });

        expect(secureApiFetch).toHaveBeenCalledWith("/tasks?keywords=xss", { signal, method: "GET" });
    });

    it("forwards the signal of a POST request", async () => {
        const formData = new FormData();

        await requestEntityPost("/system/data", formData, { signal });

        expect(secureApiFetch).toHaveBeenCalledWith("/system/data", { signal, method: "POST", body: formData });
    });

    it("does not change requests made without init", async () => {
        await requestEntity("/tasks/1");

        expect(secureApiFetch).toHaveBeenCalledWith("/tasks/1", { method: "GET" });
    });
});

describe("jsonOrThrow", () => {
    it("resolves with the parsed body of a successful response", async () => {
        const resp = new Response(JSON.stringify({ taskId: "abc" }), { status: 201 });

        await expect(jsonOrThrow(resp)).resolves.toEqual({ taskId: "abc" });
    });

    it("resolves with null when a successful response has no body", async () => {
        await expect(jsonOrThrow(new Response(null, { status: 204 }))).resolves.toBeNull();
        await expect(jsonOrThrow(new Response(null, { status: 202 }))).resolves.toBeNull();
    });

    it("rejects with the server's message when the request is refused", async () => {
        const resp = new Response(JSON.stringify({ message: "Name is required" }), { status: 400 });

        const error = await jsonOrThrow(resp).catch((err) => err);

        expect(error).toBeInstanceOf(ApiError);
        expect(error.status).toBe(400);
        expect(error.message).toBe("Name is required");
    });

    it("uses the title of a problem details response", async () => {
        const resp = new Response(JSON.stringify({ title: "Not Found", status: 404 }), { status: 404 });

        await expect(jsonOrThrow(resp)).rejects.toThrow("Not Found");
    });

    it("uses a plain-text error body", async () => {
        await expect(jsonOrThrow(new Response("Forbidden here", { status: 403 }))).rejects.toThrow("Forbidden here");
    });

    it("falls back to the status when the error has no body", async () => {
        await expect(jsonOrThrow(new Response(null, { status: 500 }))).rejects.toThrow(
            "The request failed with status 500.",
        );
    });
});
