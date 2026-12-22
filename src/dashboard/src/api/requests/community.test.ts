import { afterEach, describe, expect, it, vi } from "vitest";
import { requestDiscussions, requestReleases } from "./community";

describe("GitHub community requests", () => {
    afterEach(() => {
        vi.unstubAllGlobals();
    });

    it.each([
        ["releases", requestReleases],
        ["discussions", requestDiscussions],
    ])("rejects when GitHub rate limits %s", async (_name, request) => {
        vi.stubGlobal(
            "fetch",
            vi.fn().mockResolvedValue(new Response('{"message":"API rate limit exceeded"}', { status: 403 })),
        );

        await expect(request()).rejects.toThrow("403");
    });

    it("returns successful responses", async () => {
        vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("[]", { status: 200 })));

        const resp = await requestReleases();

        expect(await resp.json()).toEqual([]);
    });
});
