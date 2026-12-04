import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
    requestWebhook,
    requestWebhookDelete,
    requestWebhookPost,
    requestWebhookPut,
    requestWebhooks,
} from "./requests/webhooks";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useWebhookQuery = (webhookId: number) => {
    return useQuery({
        queryKey: ["webhooks", webhookId],
        queryFn: ({ signal }) => requestWebhook(webhookId, { signal }).then((res) => res.json()),
    });
};

const useWebhooksQuery = () => {
    return useQuery({
        queryKey: ["webhooks"],
        queryFn: ({ signal }) => requestWebhooks({ signal }),
    });
};

const useDeleteWebhookMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (webhookId: number) => requestWebhookDelete(webhookId),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["webhooks"] });
        },
    });
};

const useCreateWebhookMutation = () =>
    useInvalidatingMutation([["webhooks"]], (webhook: Record<string, any>) => requestWebhookPost(webhook));

const useUpdateWebhookMutation = () =>
    useInvalidatingMutation([["webhooks"]], ({ webhookId, webhook }: { webhookId: number; webhook: any }) =>
        requestWebhookPut(webhookId, webhook),
    );

export {
    useCreateWebhookMutation,
    useDeleteWebhookMutation,
    useUpdateWebhookMutation,
    useWebhookQuery,
    useWebhooksQuery,
};
