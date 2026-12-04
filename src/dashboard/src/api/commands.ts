import { useQuery } from "@tanstack/react-query";
import { requestCommandScheduleDelete, requestSchedules, requestCommandOutputPost } from "./requests/commands";
import useInvalidatingMutation from "./useInvalidatingMutation";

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
    useDeleteScheduleMutation,
    useSchedulesQuery,
    requestCommandOutputPost
};

