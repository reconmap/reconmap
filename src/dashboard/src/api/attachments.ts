import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { jsonOrThrow } from "utilities/requests";
import { requestAttachment, requestAttachmentDelete, requestAttachmentPost, requestAttachments } from "./requests/attachments";

const useAttachmentsQuery = (params: any) => {
    return useQuery({
        queryKey: ["attachments", params],
        queryFn: ({ signal }) => requestAttachments(params, { signal }).then((res) => res.json()),
    });
};

const blobToDataUrl = (blob: Blob): Promise<string> =>
    new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(reader.result as string);
        reader.onerror = () => reject(reader.error);
        reader.readAsDataURL(blob);
    });

/**
 * Downloads a small attachment, such as a logo, and returns it as a data URL for an `<img src>`,
 * or null while there is none. A data URL, unlike an object URL, needs no cleanup.
 */
const useAttachmentDataUrl = (attachmentId: number | null | undefined): string | null => {
    const { data } = useQuery({
        queryKey: ["attachments", attachmentId, "content"],
        queryFn: ({ signal }) =>
            requestAttachment(attachmentId as number, { signal }).then(({ blob }) => blobToDataUrl(blob)),
        enabled: Boolean(attachmentId),
    });
    return attachmentId ? (data ?? null) : null;
};

const useAttachmentDeleteMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (attachmentId: number) => requestAttachmentDelete(attachmentId).then((res) => jsonOrThrow(res)),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["attachments"] });
        },
    });
};

/** Uploads files. Pass `signal` to let the user cancel a long upload. */
const useAttachmentUploadMutation = (
    uploadFn: (formData: FormData, init?: RequestInit) => Promise<Response> = requestAttachmentPost,
) => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: ({ formData, signal }: { formData: FormData; signal?: AbortSignal }) =>
            uploadFn(formData, { signal }).then((res) => jsonOrThrow(res)),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["attachments"] });
        },
    });
};

export { useAttachmentDataUrl, useAttachmentDeleteMutation, useAttachmentsQuery, useAttachmentUploadMutation };
