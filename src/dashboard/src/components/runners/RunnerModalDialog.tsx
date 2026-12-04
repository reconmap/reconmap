import { useCreateRunnerMutation } from "api/runners";
import Form from "components/forms/Form";
import FormField from "components/forms/FormField";
import NativeButton from "components/forms/NativeButton";
import NativeInput from "components/forms/NativeInput";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import ModalDialog from "components/ui/ModalDialog";
import { toast } from "components/ui/toast";
import { useState, type FormEvent } from "react";

const RunnerModalDialog = ({ isOpen, onClose }: any) => {
    const createRunnerMutation = useCreateRunnerMutation();
    const [runnerCredentials, setRunnerCredentials] = useState<any>(null);

    const close = () => {
        setRunnerCredentials(null);
        onClose();
    };

    const onSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        const form = event.currentTarget;
        const data = Object.fromEntries(new FormData(form).entries());
        createRunnerMutation.mutate(data, {
            onSuccess: (credentials) => {
                form.reset();
                setRunnerCredentials(credentials);
                toast.success("The runner was added.");
            },
            onError: () => toast.error("Failed to add runner"),
        });
    };

    return (
        <ModalDialog
            visible={isOpen}
            onModalClose={close}
            title="New runner"
            footer={
                runnerCredentials ? (
                    <NativeButton onClick={close}>Close</NativeButton>
                ) : (
                    <>
                        <NativeButton onClick={close}>Cancel</NativeButton>
                        <PrimaryButton type="submit" form="runner-form">Save</PrimaryButton>
                    </>
                )
            }
        >
            {runnerCredentials ? (
                <div>
                    <div>
                        The runner credentials are (please copy them as they are only displayed once):
                        <pre>{JSON.stringify(runnerCredentials, null, 2)}</pre>
                    </div>
                </div>
            ) : (
                <div>
                    <Form id="runner-form" layout="vertical" onSubmit={onSubmit}>
                        <FormField label="Name" control={<NativeInput type="text" name="name" placeholder="Name" required autoFocus />} />

                        <FormField label="Hostname" control={<NativeInput type="text" name="hostname" placeholder="Hostname" required />} />

                        <FormField label="Listen Address" control={<NativeInput type="text" name="listenAddr" placeholder="Listen Address" required />} />
                    </Form>
                </div>
            )}
        </ModalDialog>
    );
};

export default RunnerModalDialog;
