import { type MouseEvent } from "react";
import { useConfirm } from "components/ui/useConfirm";
import { useDeleteScheduleMutation, useSchedulesQuery } from "api/commands";
import DeleteButton from "components/ui/buttons/DeleteButton";
import NativeTable from "components/ui/tables/NativeTable";
import { toast } from "components/ui/toast";
import { toString as CronExpressionToString } from "cronstrue";

const ScheduledRuns = () => {
    const { confirm, confirmDialog } = useConfirm();
    const { data: scheduledCommands } = useSchedulesQuery();
    const deleteScheduleMutation = useDeleteScheduleMutation();

    const deleteScheduledCommand = async (event: MouseEvent<HTMLElement>, commandSchedule) => {
        if (!(await confirm("Are you sure you want to delete this scheduled command?"))) return;
        deleteScheduleMutation.mutate(
            { commandId: commandSchedule.commandId, scheduleId: commandSchedule.id },
            {
                onSuccess: () => toast.success("The scheduled command has been deleted."),
                onError: (err) => toast.error(err),
            },
        );
    };

    const columns = [
        {
            header: "Command",
            cell: (scheduledCommand) => scheduledCommand.command?.name || scheduledCommand.commandId
        },
        {
            header: "Project",
            cell: (scheduledCommand) => scheduledCommand.project?.name || scheduledCommand.projectId || "None"
        },
        { header: "Cron Expression", property: "cronExpression" },
        {
            header: "Description",
            cell: (scheduledCommand) =>
                CronExpressionToString(scheduledCommand.cronExpression, {
                    throwExceptionOnParseError: false,
                }),
        },
        { header: "Argument values", property: "argumentValues" },
        { header: "", cell: (scheduledCommand) => <DeleteButton display="icon" onClick={(event) => deleteScheduledCommand(event, scheduledCommand)} /> },
    ]

    return (
        <>
            <NativeTable rows={scheduledCommands} rowId={(scheduledCommand) => scheduledCommand.id} columns={columns} emptyRowsMessage="No scheduled commands available.">
            </NativeTable>
            {confirmDialog}
        </>
    );
};

export default ScheduledRuns;
