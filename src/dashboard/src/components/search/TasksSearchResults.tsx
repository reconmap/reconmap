import { useTasksQuery } from "api/tasks";
import TaskTableModel from "components/tasks/TaskTableModel";
import { useState } from "react";
import TasksTable from "../tasks/TasksTable";
import useReportEmptyResults from "./useReportEmptyResults";

const TasksSearchResults = ({ keywords, emptyResultsSetter: setEmptyResults }: any) => {
    const [tableModel] = useState(new TaskTableModel());
    const { data: tasks } = useTasksQuery({ keywords });

    useReportEmptyResults("tasks", tasks, setEmptyResults);

    if (!tasks || tasks.length === 0) return <></>;

    return (
        <>
            <h3>{tasks.length} matching tasks</h3>
            <TasksTable tableModel={{ ...tableModel, tasks }} />
        </>
    );
};

export default TasksSearchResults;
