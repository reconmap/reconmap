import { useProjectsQuery } from "api/projects";
import ProjectsTable from "components/projects/ProjectsTable";
import useReportEmptyResults from "./useReportEmptyResults";

const ProjectTemplatesSearchResults = ({ keywords, emptyResultsSetter: setEmptyResults }: any) => {
    const { data } = useProjectsQuery({ isTemplate: "true", keywords });
    const projects: any[] | undefined = data?.data;

    useReportEmptyResults("project_templates", projects, setEmptyResults);

    if (!projects || projects.length === 0) return <></>;

    return (
        <>
            <h3>{projects.length} matching project templates</h3>
            <ProjectsTable projects={projects} />
        </>
    );
};

export default ProjectTemplatesSearchResults;
