import useInvalidatingMutation from "./useInvalidatingMutation";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { requestEntityPost } from "utilities/requests";
import {
    requestProject,
    requestProjectCategories,
    requestProjectDelete,
    requestProjectMemberPost,
    requestProjectPatch,
    requestProjectPost,
    requestProjectPut,
    requestProjects,
    requestProjectUserDelete,
    requestProjectUsers,
    requestProjectVault,
} from "./requests/projects";

/** Disabled until a project id is known, so it can wait for the entity that references the project. */
const useProjectQuery = (projectId: string | null | undefined) => {
    return useQuery({
        queryKey: ["projects", projectId],
        queryFn: ({ signal }) => requestProject(projectId as string, { signal }).then((res) => res.json()),
        enabled: Boolean(projectId),
    });
};

const useProjectsQuery = (params: Record<string, any>) => {
    return useQuery({
        queryKey: ["projects", params],
        queryFn: ({ signal }) => requestProjects(params, { signal }),
        placeholderData: keepPreviousData,
    });
};

const useProjectUsersQuery = (projectId: string) => {
    return useQuery({
        queryKey: ["projects", projectId, "users"],
        queryFn: ({ signal }) => requestProjectUsers(projectId, { signal }).then((res) => res.json()),
    });
};
const useProjectVaultQuery = (projectId: string) => {
    return useQuery({
        queryKey: ["projects", projectId, "vault"],
        queryFn: ({ signal }) => requestProjectVault(projectId, { signal }).then((res) => res.json()),
    });
};

const useProjectCategoriesQuery = () => {
    return useQuery({
        queryKey: ["projects", "categories"],
        queryFn: ({ signal }) => requestProjectCategories({ signal }).then((res) => res.json()),
    });
};


const useDeleteProjectMutation = () => useInvalidatingMutation([["projects"]], (projectId: string) => requestProjectDelete(projectId));

const useCreateProjectMutation = () =>
    useInvalidatingMutation<Record<string, any>, { projectId: string }>([["projects"]], (project) => requestProjectPost(project));

const useUpdateProjectMutation = () =>
    useInvalidatingMutation([["projects"]], ({ projectId, project }: { projectId: string; project: any }) =>
        requestProjectPut(projectId, project),
    );

const usePatchProjectMutation = () =>
    useInvalidatingMutation([["projects"]], ({ projectId, data }: { projectId: string; data: any }) => requestProjectPatch(projectId, data));

const useCloneProjectMutation = () =>
    useInvalidatingMutation<string, { projectId: string }>([["projects"]], (projectId) =>
        requestEntityPost(`/projects/${projectId}/clone`),
    );

const useAddProjectMemberMutation = () =>
    useInvalidatingMutation([["projects"]], ({ projectId, userId }: { projectId: string; userId: number }) =>
        requestProjectMemberPost(projectId, userId),
    );

const useRemoveProjectMemberMutation = () =>
    useInvalidatingMutation([["projects"]], ({ projectId, userId }: { projectId: string; userId: number }) =>
        requestProjectUserDelete(projectId, userId),
    );

export {
    useAddProjectMemberMutation,
    useCloneProjectMutation,
    useCreateProjectMutation,
    useDeleteProjectMutation,
    usePatchProjectMutation,
    useProjectCategoriesQuery,
    useProjectQuery,
    useProjectsQuery,
    useProjectUsersQuery,
    useProjectVaultQuery,
    useRemoveProjectMemberMutation,
    useUpdateProjectMutation,
};
