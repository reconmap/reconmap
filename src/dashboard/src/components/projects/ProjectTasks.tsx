import RestrictedComponent from "components/logic/RestrictedComponent";
import TaskTableModel from "components/tasks/TaskTableModel";
import { useTasksQuery } from "api/tasks";
import { useState, type MouseEvent } from "react";
import { useNavigate } from "react-router";
import { tableQueryParams } from "utilities/tableQueryParams";
import TasksTable from "../tasks/TasksTable";
import TaskProgress from "./TaskProgress";
import CreateButton from "../ui/buttons/CreateButton";
import TabToolbar from "../ui/TabToolbar";

const ProjectTasks = ({ project }: any) => {
    const navigate = useNavigate();
    const isTemplate = project.isTemplate === true;

    const [tableModel] = useState(new TaskTableModel(false, false));
    const { data: tasks, refetch } = useTasksQuery(
        tableQueryParams(tableModel.sortBy, tableModel.filters, { projectId: project.id, isTemplate }),
    );

    const onAddTaskClick = (event: MouseEvent<HTMLElement>) => {
        event.preventDefault();
        navigate(`/tasks/create?projectId=${project.id}&forTemplate=${project.isTemplate}`);
    };

    return (
        <section>
            <TabToolbar
                start={
                    !isTemplate &&
                    tasks &&
                    tasks.length > 0 && (
                        <TaskProgress
                            completed={tasks.filter((task) => task.status === "done").length}
                            total={tasks.length}
                        />
                    )
                }
                end={
                    !project.archived && (
                        <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                            <CreateButton onClick={onAddTaskClick}>New task</CreateButton>
                        </RestrictedComponent>
                    )
                }
            />

            <TasksTable
                tableModel={{ ...tableModel, tasks: tasks ?? null }}
                showProjectColumn={false}
                reloadCallback={() => refetch()}
            />
        </section>
    );
};

export default ProjectTasks;
