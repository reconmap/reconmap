import { useCreateProjectMutation } from "api/projects";
import { toast } from "components/ui/toast";
import Project from "models/Project";
import { useState, type FormEvent } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import Breadcrumb from "components/ui/Breadcrumb";
import PageTitleHeader from "components/ui/PageTitleHeader";
import ProjectForm from "components/projects/ProjectForm";
import { useTranslation } from "react-i18next";

const ProjectCreatePage = () => {
    const [t] = useTranslation();
    const navigate = useNavigate();
    const [query] = useSearchParams();
    const isTemplate = "true" === query.get("isTemplate");
    const [newProject, setNewProject] = useState({ ...Project, isTemplate: isTemplate });
    const createProjectMutation = useCreateProjectMutation();

    const handleCreate = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        createProjectMutation.mutate(newProject, {
            onSuccess: () => {
                toast.success(`The project '${newProject.name}' has been created`);
                navigate("/projects");
            },
            onError: () =>
                toast.error("There was a problem creating the project. Please check the form and try again"),
        });
    };

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/projects">Projects</Link>
                </Breadcrumb>
            </div>
            <PageTitleHeader title={t("New project")} />

            <ProjectForm project={newProject} projectSetter={setNewProject} onFormSubmit={handleCreate} />
        </div>
    );
};

export default ProjectCreatePage;
