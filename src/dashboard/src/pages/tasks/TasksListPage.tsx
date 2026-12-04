import { useConfirm } from "components/ui/useConfirm";
import { useBulkDeleteTasksMutation, useBulkUpdateTasksMutation, useTasksQuery } from "api/tasks";
import NativeSelect from "components/forms/NativeSelect";
import RestrictedComponent from "components/logic/RestrictedComponent";
import DeleteButton from "components/ui/buttons/DeleteButton";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import { useState, type ChangeEvent } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router";
import { tableQueryParams } from "utilities/tableQueryParams";
import TaskStatuses from "models/TaskStatuses";
import Breadcrumb from "components/ui/Breadcrumb";
import CreateButton from "components/ui/buttons/CreateButton";
import TaskFilters from "components/tasks/TaskFilters";
import TasksTable from "components/tasks/TasksTable";
import TaskTableModel from "components/tasks/TaskTableModel";

const TasksListPage = () => {
    const [t] = useTranslation();
    const { confirm, confirmDialog } = useConfirm();

    const navigate = useNavigate();

    const [tableModel, setTableModel] = useState(new TaskTableModel(true, true));
    const { data: tasks, refetch } = useTasksQuery(tableQueryParams(tableModel.sortBy, tableModel.filters));
    const bulkUpdateTasksMutation = useBulkUpdateTasksMutation();
    const bulkDeleteTasksMutation = useBulkDeleteTasksMutation();

    const handleCreateTask = () => {
        navigate(`/tasks/create`);
    };

    const onStatusSelectChange = (event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
        const select = event.target;
        const newStatus = select.value;

        bulkUpdateTasksMutation.mutate(
            { ids: tableModel.selection, newStatus },
            {
                onSuccess: () => {
                    toast.success(`All selected tasks have been transitioned to "${newStatus}".`);
                    select.value = "";
                },
                onError: (err) => toast.error(err),
            },
        );
    };

    const onDeleteButtonClick = async () => {
        if (!(await confirm(t("Are you sure you want to delete the selected tasks?")))) return;
        bulkDeleteTasksMutation.mutate(tableModel.selection, {
            onSuccess: () => {
                setTableModel((tableModel) => ({ ...tableModel, selection: [] }));
                toast.success("All selected tasks were deleted.");
            },
            onError: (err) => toast.error(err),
        });
    };

    return (
        <>
            <div className="heading">
                <Breadcrumb />
                <div className="field is-grouped">
                    <div className="control">
                        <NativeSelect disabled={!tableModel.selection.length} onChange={onStatusSelectChange}>
                            <option value="">(bulk status change)</option>
                            {TaskStatuses.map((status, index) => (
                                <option key={index} value={status.id}>
                                    {t("Status")} &rarr; {status.name}
                                </option>
                            ))}
                        </NativeSelect>
                    </div>
                    <RestrictedComponent roles={["administrator"]}>
                        <DeleteButton onClick={onDeleteButtonClick} disabled={!tableModel.selection.length}>
                            Delete selected
                        </DeleteButton>
                    </RestrictedComponent>
                    <div className="control"><CreateButton onClick={handleCreateTask}>New task</CreateButton></div>
                </div>
            </div>
            <PageTitleHeader title={t("Tasks")} />

            <div>
                <TaskFilters tableModel={tableModel} tableModelSetter={setTableModel} />
            </div>

            <TasksTable
                tableModel={{ ...tableModel, tasks: tasks ?? null }}
                tableModelSetter={setTableModel}
                reloadCallback={() => refetch()}
            />
            {confirmDialog}
        </>
    );
};

export default TasksListPage;
