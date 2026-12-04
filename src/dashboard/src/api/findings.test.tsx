import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, renderHook } from "@testing-library/react";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const secureApiFetch = vi.hoisted(() => vi.fn());

vi.mock("services/api", () => ({
    default: secureApiFetch,
}));

import { useDeleteFindingsMutation } from "./findings";

const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={new QueryClient({ defaultOptions: { mutations: { retry: false } } })}>
        {children}
    </QueryClientProvider>
);

describe("useDeleteFindingsMutation", () => {
    beforeEach(() => {
        secureApiFetch.mockReset();
        secureApiFetch.mockImplementation(() => Promise.resolve(new Response(null, { status: 204 })));
    });

    it("deletes each selected finding with its own request", async () => {
        const { result } = renderHook(() => useDeleteFindingsMutation(), { wrapper });

        await act(async () => {
            await result.current.mutateAsync(["f1", "f2"]);
        });

        expect(secureApiFetch).toHaveBeenCalledTimes(2);
        expect(secureApiFetch).toHaveBeenCalledWith("/findings/f1", { method: "DELETE" });
        expect(secureApiFetch).toHaveBeenCalledWith("/findings/f2", { method: "DELETE" });
    });

    it("rejects when one of the deletions is refused", async () => {
        secureApiFetch.mockImplementation((url: string) =>
            Promise.resolve(new Response(null, { status: url.endsWith("f2") ? 404 : 204 })),
        );
        const { result } = renderHook(() => useDeleteFindingsMutation(), { wrapper });

        await act(async () => {
            await expect(result.current.mutateAsync(["f1", "f2"])).rejects.toThrow("404");
        });
    });
});
