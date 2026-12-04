import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { renderHook, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const requestAttachment = vi.hoisted(() => vi.fn());

vi.mock("./requests/attachments", () => ({
    requestAttachment,
    requestAttachmentDelete: vi.fn(),
    requestAttachmentPost: vi.fn(),
    requestAttachments: vi.fn(),
}));

import { useAttachmentDataUrl } from "./attachments";

const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={new QueryClient()}>{children}</QueryClientProvider>
);

describe("useAttachmentDataUrl", () => {
    beforeEach(() => {
        requestAttachment.mockReset();
        requestAttachment.mockResolvedValue({
            blob: new Blob(["png"], { type: "image/png" }),
            filename: "logo.png",
            contentType: "image/png",
        });
    });

    it("returns the attachment as a data URL", async () => {
        const { result } = renderHook(() => useAttachmentDataUrl(5), { wrapper });

        await waitFor(() => expect(result.current).toBe("data:image/png;base64,cG5n"));
        expect(requestAttachment).toHaveBeenCalledWith(5, expect.objectContaining({ signal: expect.any(AbortSignal) }));
    });

    it("downloads nothing when there is no attachment", () => {
        const { result } = renderHook(() => useAttachmentDataUrl(null), { wrapper });

        expect(result.current).toBeNull();
        expect(requestAttachment).not.toHaveBeenCalled();
    });
});
