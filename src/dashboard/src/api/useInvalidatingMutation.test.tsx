import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, renderHook } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";
import useInvalidatingMutation from "./useInvalidatingMutation";

const setup = (request: (variables: string) => Promise<Response>) => {
    const queryClient = new QueryClient({ defaultOptions: { mutations: { retry: false } } });
    const invalidateQueries = vi.spyOn(queryClient, "invalidateQueries");
    const wrapper = ({ children }: { children: ReactNode }) => (
        <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
    );
    const { result } = renderHook(() => useInvalidatingMutation([["tasks"], ["projects"]], request), { wrapper });
    return { result, invalidateQueries };
};

describe("useInvalidatingMutation", () => {
    it("resolves with the response body and refreshes every given query key", async () => {
        const request = vi.fn(() => Promise.resolve(new Response(JSON.stringify({ taskId: "t1" }), { status: 201 })));
        const { result, invalidateQueries } = setup(request);

        let data;
        await act(async () => {
            data = await result.current.mutateAsync("t0");
        });

        expect(request).toHaveBeenCalledWith("t0");
        expect(data).toEqual({ taskId: "t1" });
        expect(invalidateQueries).toHaveBeenCalledWith({ queryKey: ["tasks"] });
        expect(invalidateQueries).toHaveBeenCalledWith({ queryKey: ["projects"] });
    });

    it("rejects when the API refuses the request, and still refreshes", async () => {
        const request = () => Promise.resolve(new Response(JSON.stringify({ message: "Not allowed" }), { status: 403 }));
        const { result, invalidateQueries } = setup(request);

        await act(async () => {
            await expect(result.current.mutateAsync("t0")).rejects.toThrow("Not allowed");
        });

        expect(invalidateQueries).toHaveBeenCalledWith({ queryKey: ["tasks"] });
    });
});
