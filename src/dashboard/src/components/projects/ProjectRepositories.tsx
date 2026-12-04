import { useState, type MouseEvent } from "react";
import { useNavigate } from "react-router";
import { useDeleteRepositoryMutation, useRepositoriesQuery, useScanRepositoryMutation } from "api/repositories";
import { type ProjectRepository } from "api/requests/repositories";
import { ScansUrls } from "AppUrls";
import NativeButton from "components/forms/NativeButton";
import RestrictedComponent from "components/logic/RestrictedComponent";
import RepositoryModalDialog from "components/repositories/RepositoryModalDialog";
import TabToolbar from "components/ui/TabToolbar";
import CreateButton from "components/ui/buttons/CreateButton";
import DeleteButton from "components/ui/buttons/DeleteButton";
import NativeTable from "components/ui/tables/NativeTable";
import { toast } from "components/ui/toast";
import { useConfirm } from "components/ui/useConfirm";

const authLabels: Record<string, string> = {
    none: "Public",
    token: "Token",
    runner: "Runner credentials",
};

type DialogState = { open: false } | { open: true; repository: ProjectRepository | null };

const ProjectRepositories = ({ project }: any) => {
    const { data: repositories, isLoading } = useRepositoriesQuery(project.id);
    const deleteRepositoryMutation = useDeleteRepositoryMutation();
    const scanRepositoryMutation = useScanRepositoryMutation();
    const scanningId = scanRepositoryMutation.isPending ? scanRepositoryMutation.variables : null;
    const { confirm, confirmDialog } = useConfirm();
    const [dialog, setDialog] = useState<DialogState>({ open: false });
    const navigate = useNavigate();
    const canEdit = !project.archived;

    const onDelete = async (event: MouseEvent<HTMLElement>, repository: ProjectRepository) => {
        event.preventDefault();
        if (!(await confirm(`Remove "${repository.name}" from this project? Its asset and findings are kept.`))) return;
        try {
            await deleteRepositoryMutation.mutateAsync(repository.id);
            toast.success(`The repository "${repository.name}" has been removed.`);
        } catch (err: any) {
            toast.error(err?.message || "The repository could not be removed.");
        }
    };

    const onScan = (repository: ProjectRepository) => {
        scanRepositoryMutation.mutate(repository.id, {
            onSuccess: (run) => navigate(`${ScansUrls.Runs}/${run.id}`),
            onError: (err) => toast.error(err?.message || "The scan could not be started."),
        });
    };

    // The save itself refreshes the repositories and assets.
    const onSaved = () => {
        setDialog({ open: false });
    };

    const columns = [
        {
            header: "Name",
            cell: (repository: ProjectRepository) => (
                <>
                    <strong>{repository.name}</strong>
                    <br />
                    <small>
                        <code>{repository.url}</code>
                    </small>
                </>
            ),
        },
        { header: "Branch", cell: (repository: ProjectRepository) => <>{repository.defaultBranch || "(default)"}</> },
        { header: "Access", cell: (repository: ProjectRepository) => <>{authLabels[repository.authType] ?? repository.authType}</> },
        {
            header: "Last scanned",
            cell: (repository: ProjectRepository) =>
                repository.lastScannedAt ? (
                    <>
                        {new Date(repository.lastScannedAt).toLocaleString()}
                        {repository.lastScannedCommit && (
                            <>
                                {" "}
                                <code title={repository.lastScannedCommit}>{repository.lastScannedCommit.slice(0, 8)}</code>
                            </>
                        )}
                    </>
                ) : (
                    <>never</>
                ),
        },
        {
            header: "",
            cell: (repository: ProjectRepository) => (
                <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                    <div className="buttons is-justify-content-flex-end">
                        {canEdit && (
                            <NativeButton
                                type="button"
                                className={`button is-primary is-small${scanningId === repository.id ? " is-loading" : ""}`}
                                disabled={scanningId !== null}
                                onClick={() => onScan(repository)}
                            >
                                Scan
                            </NativeButton>
                        )}
                        {canEdit && (
                            <NativeButton type="button" className="button is-small" onClick={() => setDialog({ open: true, repository })}>
                                Edit
                            </NativeButton>
                        )}
                        <DeleteButton display="icon" className="is-small" onClick={(event) => onDelete(event, repository)} />
                    </div>
                </RestrictedComponent>
            ),
        },
    ];

    return (
        <section>
            <TabToolbar
                start={<small>Code scans run on a runner against a fresh clone of the repository.</small>}
                end={
                    canEdit && (
                        <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                            <CreateButton onClick={() => setDialog({ open: true, repository: null })}>New repository&hellip;</CreateButton>
                        </RestrictedComponent>
                    )
                }
            />
            {dialog.open && (
                <RepositoryModalDialog
                    key={dialog.repository?.id ?? "new"}
                    projectId={project.id}
                    repository={dialog.repository}
                    isOpen
                    onSubmit={onSaved}
                    onCancel={() => setDialog({ open: false })}
                />
            )}
            <NativeTable rows={isLoading ? null : (repositories ?? [])} rowId={(repository: ProjectRepository) => repository.id} columns={columns} />
            {confirmDialog}
        </section>
    );
};

export default ProjectRepositories;
