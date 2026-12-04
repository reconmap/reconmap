import { useProjectsQuery } from "api/projects";
import ProjectsTable from "components/projects/ProjectsTable";
import useReportEmptyResults from "./useReportEmptyResults";

const ProjectsSearchResults = ({ keywords, emptyResultsSetter: setEmptyResults }: any) => {
    const { data } = useProjectsQuery({ isTemplate: "false", keywords });
    const projects: any[] | undefined = data?.data;

    useReportEmptyResults("projects", projects, setEmptyResults);

    if (!projects || projects.length === 0) return <></>;

    return (
        <>
            <h3>{projects.length} matching projects</h3>
            <ProjectsTable projects={projects} />
        </>
    );
};

export default ProjectsSearchResults;
