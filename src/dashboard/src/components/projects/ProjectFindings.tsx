import RestrictedComponent from "components/logic/RestrictedComponent";
import CreateButton from "components/ui/buttons/CreateButton";
import FindingFilters from "components/findings/FindingFilters";
import FindingTableModel from "components/findings/FindingTableModel";
import TabToolbar from "components/ui/TabToolbar";
import { useFindingsQuery } from "api/findings";
import { useState } from "react";
import { useNavigate } from "react-router";
import { tableQueryParams } from "utilities/tableQueryParams";
import FindingsTable from "../findings/FindingsTable";

const ProjectFindings = ({ project }: any) => {
    const [tableModel, setTableModel] = useState(new FindingTableModel());
    const { data: findings, refetch } = useFindingsQuery(
        tableQueryParams(tableModel.sortBy, tableModel.filters, { projectId: project.id, isTemplate: false }),
    );

    const navigate = useNavigate();

    const handleCreateFinding = () => {
        navigate(`/findings/create?projectId=${project.id}`);
    };

    return (
        <section>
            <TabToolbar
                end={
                    !project.archived && (
                        <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                            <CreateButton onClick={handleCreateFinding}>New finding</CreateButton>
                        </RestrictedComponent>
                    )
                }
            />
            <FindingFilters
                tableModel={tableModel}
                tableModelSetter={setTableModel}
                showProjectFilter={false}
            />
            <FindingsTable
                tableModel={{ ...tableModel, findings: findings?.data ?? null }}
                tableModelSetter={setTableModel}
                reloadCallback={() => refetch()}
                showProjectColumn={false}
                showSelection={false}
            />
        </section>
    );
};

export default ProjectFindings;
