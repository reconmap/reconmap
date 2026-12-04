import { useConfirm } from "components/ui/useConfirm";
import {
    useEnableMfaMutation,
    useResetPasswordMutation,
    useUserActivity,
    useUserDeleteMutation,
    useUserQuery,
} from "api/users";
import AuditLogsTable from "components/auditlog/AuditLogsTable";
import UserRoleBadge from "components/badges/UserRoleBadge";
import NativeButton from "components/forms/NativeButton";
import NativeButtonGroup from "components/forms/NativeButtonGroup";
import NativeTabs from "components/forms/NativeTabs";
import RestrictedComponent from "components/logic/RestrictedComponent";
import BooleanText from "components/ui/BooleanText";
import PageSkeleton from "components/ui/PageSkeleton";
import Breadcrumb from "components/ui/Breadcrumb";
import EmptyField from "components/ui/EmptyField";
import TabToolbar from "components/ui/TabToolbar";
import TimestampsSection from "components/ui/TimestampsSection";
import PageTitleHeader from "components/ui/PageTitleHeader";
import DeleteButton from "components/ui/buttons/DeleteButton";
import LinkButton from "components/ui/buttons/LinkButton";
import { toast } from "components/ui/toast";
import { LastLogin } from "components/users/LastLogin";
import { useState, type MouseEvent } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useTranslation } from "react-i18next";

const UserProfilePage = () => {
    const [t] = useTranslation();
    const { confirm, confirmDialog } = useConfirm();
    const navigate = useNavigate();

    const { userId } = useParams() as any;
    const { data: user, isLoading, isError, error } = useUserQuery(userId);
    const { data: auditLog } = useUserActivity(userId) as any;
    const userDeleteMutation = useUserDeleteMutation();
    const enableMfaMutation = useEnableMfaMutation();
    const resetPasswordMutation = useResetPasswordMutation();

    const [tabIndex, tabIndexSetter] = useState(0);

    const onDeleteButtonClick = async (event: MouseEvent<HTMLElement>) => {
        event.preventDefault();

        if (!(await confirm(t("Are you sure you want to delete this user?")))) return;

        userDeleteMutation.mutateAsync(userId).then(() => {
            navigate("/users");
        });
    };

    const enableMfa = () => {
        enableMfaMutation.mutate(userId, {
            onSuccess: () => toast.success("The user will be asked to set up 2FA at their next login"),
            onError: (err) => toast.error(`MFA could not be enabled: ${err.message}`),
        });
    };

    const onResetPasswordClick = () => {
        resetPasswordMutation.mutate(userId, {
            onSuccess: () => toast.success("Password reset"),
            onError: (err) => toast.error(err),
        });
    };

    if (isError) {
        return <>{error.message}</>;
    }

    if (isLoading) return <PageSkeleton />;

    return (
        <>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/users">Users</Link>
                    <Link to="#">{user.fullName}</Link>
                </Breadcrumb>
                <NativeButtonGroup>
                    <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                        <LinkButton href={`/users/${user.id}/edit`}>Edit</LinkButton>
                        {!user.mfaEnabled && <NativeButton onClick={enableMfa}>Enable MFA</NativeButton>}
                        <NativeButton onClick={onResetPasswordClick}>Reset password</NativeButton>
                        <DeleteButton onClick={onDeleteButtonClick} />
                    </RestrictedComponent>
                </NativeButtonGroup>
            </div>
            <div>
                <PageTitleHeader title={user.fullName} subHeader={t("User profile")} />

                <NativeTabs labels={["Details", "Activity"]} tabIndex={tabIndex} tabIndexSetter={tabIndexSetter} />

                <div>
                    {0 === tabIndex && (
                        <div>
                            <div className="grid grid-two content">
                                <div>
                                    <h4>Properties</h4>
                                    <dl>
                                        <dt>Short bio</dt>
                                        <dd>{user.shortBio ? user.shortBio : <EmptyField />}</dd>

                                        <dt>Role</dt>
                                        <dd>
                                            <UserRoleBadge role={user.role} />
                                            <br />
                                        </dd>

                                        <dt>Active?</dt>
                                        <dd>
                                            <BooleanText value={user.active} />
                                        </dd>

                                        <dt>2FA enabled?</dt>
                                        <dd>
                                            <BooleanText value={user.mfaEnabled} />
                                        </dd>
                                    </dl>
                                </div>

                                <div>
                                    <TimestampsSection entity={user} />
                                    <dl>
                                        <dt>Last login</dt>
                                        <dd>
                                            <LastLogin user={user} />
                                        </dd>
                                    </dl>
                                </div>
                            </div>
                        </div>
                    )}
                    {1 === tabIndex && (
                        <div>
                            <TabToolbar end={<Link to="/auditlog">view full audit log</Link>} />
                            <AuditLogsTable auditLog={auditLog ?? null} hideUserColumns="true" />
                        </div>
                    )}
                </div>
            </div>
            {confirmDialog}
        </>
    );
};

export default UserProfilePage;
