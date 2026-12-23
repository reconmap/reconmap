import { useState, type FormEvent } from "react";
import { useUpdateAssetMutation } from "api/assets";
import Form from "components/forms/Form";
import NativeButton from "components/forms/NativeButton";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import ModalDialog from "components/ui/ModalDialog";
import { toast } from "components/ui/toast";
import AssetScopeFields from "./AssetScopeFields";

/** Mount it when it opens, so that it starts from the asset's current scope. */
const AssetScopeDialog = ({ asset, onClose }: { asset: any; onClose: () => void }) => {
    const [values, setValues] = useState({ scope: asset.scope, scopeNote: asset.scopeNote ?? "" });
    const updateAssetMutation = useUpdateAssetMutation();

    const onSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        const { id, name, type, parentId, attributes, tags } = asset;
        updateAssetMutation.mutate(
            // The API replaces the whole asset, so the other fields are sent back as they are.
            { id, name, type, parentId, attributes, tags, ...values },
            {
                onSuccess: () => {
                    toast.success(`The scope of "${name}" has been updated.`);
                    onClose();
                },
                onError: (err) => toast.error(err?.message || "The scope could not be updated."),
            },
        );
    };

    return (
        <ModalDialog
            visible
            onModalClose={onClose}
            title={`Scope of ${asset.name}`}
            footer={
                <>
                    <NativeButton onClick={onClose}>Cancel</NativeButton>
                    <PrimaryButton type="submit" form="asset-scope-form" disabled={updateAssetMutation.isPending}>
                        Save
                    </PrimaryButton>
                </>
            }
        >
            <Form layout="vertical" id="asset-scope-form" onSubmit={onSubmit}>
                <AssetScopeFields
                    {...values}
                    onChange={({ target }) => setValues((current) => ({ ...current, [target.name]: target.value }))}
                />
                <p>
                    <small>
                        Scans skip assets that are out of scope. Nested assets that are pending review follow this one.
                    </small>
                </p>
            </Form>
        </ModalDialog>
    );
};

export default AssetScopeDialog;
