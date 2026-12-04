import useInvalidatingMutation from "./useInvalidatingMutation";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { requestEntityPost } from "utilities/requests";
import {
    requestTask,
    requestTaskDelete,
    requestTaskPatch,
    requestTaskPost,
    requestTasks,
    requestTasksDelete,
    requestTasksPatch,
} from "./requests/tasks";

const useTasksQuery = (params: any) => {
    return useQuery({
        queryKey: ["tasks", params],
        queryFn: ({ signal }) => requestTasks(params, { signal }).then((res) => res.json()),
        placeholderData: keepPreviousData,
    });
};

const useTaskQuery = (taskId: string) => {
    return useQuery({
        queryKey: ["tasks", taskId],
        queryFn: ({ signal }) => requestTask(taskId, { signal }).then((res) => res.json()),
    });
};


const useDeleteTaskMutation = () => useInvalidatingMutation([["tasks"]], (taskId: string) => requestTaskDelete(taskId));

const useCreateTaskMutation = () => useInvalidatingMutation([["tasks"]], (task: any) => requestTaskPost(task));

/** Replaces the whole task: the API's PUT endpoint validates required fields, so send the full task. */
const useUpdateTaskMutation = () =>
    useInvalidatingMutation([["tasks"]], ({ taskId, task }: { taskId: string; task: any }) => requestTaskPatch(taskId, task));

const useCloneTaskMutation = () =>
    useInvalidatingMutation<string, { taskId: string }>([["tasks"]], (taskId) => requestEntityPost(`/tasks/${taskId}/clone`));

const useBulkUpdateTasksMutation = () =>
    useInvalidatingMutation([["tasks"]], ({ ids, newStatus }: { ids: string[]; newStatus: string }) =>
        requestTasksPatch({ ids, newStatus }),
    );

const useBulkDeleteTasksMutation = () => useInvalidatingMutation([["tasks"]], (ids: string[]) => requestTasksDelete({ ids }));

export {
    useBulkDeleteTasksMutation,
    useBulkUpdateTasksMutation,
    useCloneTaskMutation,
    useCreateTaskMutation,
    useDeleteTaskMutation,
    useTaskQuery,
    useTasksQuery,
    useUpdateTaskMutation,
};
