import { useQuery } from "@tanstack/react-query";
import { requestCommandOutputPost, requestCommands, requestCommandScheduleDelete, requestSchedules } from "./requests/commands";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useCommandsQuery = () => {
    return useQuery({
        queryKey: ["commands", "catalog"],
        queryFn: ({ signal }) => requestCommands({ signal }).then((res) => res.json()),
    });
};

const useSchedulesQuery = () => {
    return useQuery({
        queryKey: ["commands", "schedules"],
        queryFn: ({ signal }) => requestSchedules({ signal }).then((res) => res.json()),
    });
};

const useDeleteScheduleMutation = () =>
    useInvalidatingMutation([["commands", "schedules"]], ({ commandId, scheduleId }: { commandId: number | string; scheduleId: number }) =>
        requestCommandScheduleDelete(commandId, scheduleId),
    );

export {
    useCommandsQuery,
    useDeleteScheduleMutation,
    useSchedulesQuery,
    requestCommandOutputPost
};

