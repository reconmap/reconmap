import { requestRepositoryPost, requestRepositoryUpdate, type ProjectRepository, type RepositoryInput } from "api/requests/repositories";
import Form from "components/forms/Form";
import FormField from "components/forms/FormField";
import NativeButton from "components/forms/NativeButton";
import NativeInput from "components/forms/NativeInput";
import NativeSelect from "components/forms/NativeSelect";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import ModalDialog from "components/ui/ModalDialog";
import { toast } from "components/ui/toast";
import { useState, type ChangeEvent, type FormEvent } from "react";

interface RepositoryModalDialogProps {
    projectId: string;
    /** The repository to edit; omit to add a new one. */
    repository?: ProjectRepository | null;
    isOpen: boolean;
    onSubmit: (repository: ProjectRepository) => void;
    onCancel: () => void;
}

const toInput = (repository?: ProjectRepository | null): RepositoryInput => ({
    url: repository?.url ?? "",
    name: repository?.name ?? "",
    defaultBranch: repository?.defaultBranch ?? "",
    authType: repository?.authType ?? "none",
    authUsername: repository?.authUsername ?? "",
    authToken: "",
});

const RepositoryModalDialog = ({ projectId, repository, isOpen, onSubmit, onCancel }: RepositoryModalDialogProps) => {
    // Mounted fresh for each opening (see ProjectRepositories), so the initial state is always current.
    const [input, setInput] = useState<RepositoryInput>(() => toInput(repository));
    const [saving, setSaving] = useState(false);

    const onChange = (event: ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
        setInput({ ...input, [event.target.name]: event.target.value });

    const onFormSubmit = async (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        setSaving(true);
        // A blank token on edit means "keep the stored one".
        const payload: RepositoryInput = { ...input, authToken: input.authToken?.trim() || undefined };
        try {
            const saved = repository
                ? await requestRepositoryUpdate(repository.id, payload)
                : await requestRepositoryPost({ ...payload, projectId });
            toast.success(repository ? `The repository "${saved.name}" has been updated.` : `The repository "${saved.name}" has been added.`);
            onSubmit(saved);
        } catch (err: any) {
            toast.error(err?.message || "The repository could not be saved.");
        } finally {
            setSaving(false);
        }
    };

    const usesToken = input.authType === "token";

    return (
        <ModalDialog
            visible={isOpen}
            onModalClose={onCancel}
            title={repository ? "Edit repository" : "New repository"}
            footer={
                <>
                    <NativeButton onClick={onCancel}>Cancel</NativeButton>
                    <PrimaryButton type="submit" form="repository-form" disabled={saving}>
                        Save
                    </PrimaryButton>
                </>
            }
        >
            <Form layout="vertical" id="repository-form" onSubmit={onFormSubmit}>
                <FormField
                    label="Clone URL"
                    control={
                        <NativeInput
                            name="url"
                            value={input.url}
                            placeholder="https://github.com/acme/webapp.git or git@github.com:acme/webapp.git"
                            onChange={onChange}
                            required
                            autoFocus
                        />
                    }
                />
                <FormField
                    label="Name"
                    control={<NativeInput name="name" value={input.name} placeholder="Defaults to the repository name" onChange={onChange} />}
                />
                <FormField
                    label="Branch"
                    control={<NativeInput name="defaultBranch" value={input.defaultBranch} placeholder="Defaults to the remote's default branch" onChange={onChange} />}
                />
                <FormField
                    label="Authentication"
                    control={
                        <NativeSelect name="authType" value={input.authType} onChange={onChange}>
                            <option value="none">None (public repository)</option>
                            <option value="token">Access token (stored encrypted on the server)</option>
                            <option value="runner">Runner's own git credentials (SSH keys, credential helper)</option>
                        </NativeSelect>
                    }
                />
                {usesToken && (
                    <>
                        <FormField
                            label="Token username"
                            control={
                                <NativeInput
                                    name="authUsername"
                                    value={input.authUsername}
                                    placeholder="x-access-token (GitHub), oauth2 (GitLab), x-token-auth (Bitbucket)"
                                    onChange={onChange}
                                />
                            }
                        />
                        <FormField
                            label="Token"
                            control={
                                <NativeInput
                                    name="authToken"
                                    type="password"
                                    autoComplete="new-password"
                                    value={input.authToken}
                                    placeholder={repository?.hasToken ? "Token stored; leave blank to keep it" : "Read-only access token"}
                                    onChange={onChange}
                                    required={!repository?.hasToken}
                                />
                            }
                        />
                    </>
                )}
            </Form>
        </ModalDialog>
    );
};

export default RepositoryModalDialog;
