import { useConfirm } from "components/ui/useConfirm";
import {
    useAddProjectMemberMutation,
    useProjectQuery,
    useProjectUsersQuery,
    useRemoveProjectMemberMutation,
} from "api/projects";
import { useUsersQuery } from "api/users";
import UserRoleBadge from "components/badges/UserRoleBadge";
import NativeSelect from "components/forms/NativeSelect";
import DeleteButton from "components/ui/buttons/DeleteButton";
import NativeTable from "components/ui/tables/NativeTable";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { useMemo, type MouseEvent } from "react";
import { Link, useParams } from "react-router";
import UserAvatar from "components/badges/UserAvatar";
import Breadcrumb from "components/ui/Breadcrumb";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import UserLink from "components/users/UserLink";
import { useTranslation } from "react-i18next";

const ProjectMembershipPage = () => {
    const [t] = useTranslation();
    const { confirm, confirmDialog } = useConfirm();
    const { projectId } = useParams() as any;
    const { data: users } = useUsersQuery();
    const { data: members, isLoading } = useProjectUsersQuery(projectId);
    const { data: savedProject } = useProjectQuery(projectId);
    const addMemberMutation = useAddProjectMemberMutation();
    const removeMemberMutation = useRemoveProjectMemberMutation();

    const handleOnClick = (event: MouseEvent<HTMLElement>) => {
        event.preventDefault();

        const userId = (document.getElementById("userId") as HTMLInputElement).value;
        addMemberMutation.mutate({ projectId, userId: parseInt(userId) });
    };

    const onDeleteClick = async (member) => {
        if (!(await confirm(t("Are you sure you want to remove this member from the project?")))) return;
        removeMemberMutation.mutate({ projectId, userId: member.id });
    };

    const availableUsers = useMemo(() => {
        if (!members || !users || users.length === 0) return [];

        const memberIds = members.reduce((list, user) => [...list, user.userId], []);

        return users.filter((user) => !memberIds.includes(user.id));
    }, [members, users]);

    const columns = [
        {
            header: "",
            cell: () => (<UserAvatar />)
        },
        {
            header: "Name",
            cell: (member) => <UserLink userId={member.userId}>{member.fullName}</UserLink>
        },
        {
            header: "Role",
            cell: (member) => <UserRoleBadge role={member.role} />
        },
        {
            header: "",
            cell: (member) => <DeleteButton display="icon" onClick={() => onDeleteClick(member)} />
        }
    ];

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/projects">Projects</Link>
                    {savedProject && <Link to={`/projects/${savedProject.id}`}>{savedProject.name}</Link>}
                    <Link to={`/projects/${projectId}/membership`}>Membership</Link>
                </Breadcrumb>
            </div>

            <PageTitleHeader title={t("Project membership")} subHeader={t("Project")} />

            {availableUsers.length > 0 ? (
                <form>
                    <label>
                        <h4 className="title is-4">Select user</h4>
                        <NativeSelect id="userId">
                            {availableUsers &&
                                availableUsers.map((user, index) => (
                                    <option key={index} value={user.id}>
                                        {user.fullName}
                                    </option>
                                ))}
                        </NativeSelect>
                    </label>
                    <PrimaryButton onClick={handleOnClick}>Add as member</PrimaryButton>
                </form>
            ) : (
                <div>All users have been added to the project.</div>
            )}

            <NativeTable rows={isLoading ? null : members} rowId={member => member.id} columns={columns}>

            </NativeTable>
            {confirmDialog}
        </div>
    );
};

export default ProjectMembershipPage;
