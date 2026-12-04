import FormActions from "components/forms/FormActions";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import NativeInput from "components/forms/NativeInput";
import NativeSelect from "components/forms/NativeSelect";
import { toast } from "components/ui/toast";
import Vault from "models/Vault";
import { useState, type ChangeEvent, type FormEvent } from "react";
import { useParams } from "react-router";
import { useDecryptSecretMutation, useUpdateSecretMutation } from "api/vault";
import CssIcon from "components/ui/CssIcon";
import PasswordGeneratorModal from "components/projects/vault/PasswordGeneratorModal";

const VaultItemEditPage = () => {
    const { vaultItemId } = useParams() as any;

    const [item, setVaultItem] = useState({ ...Vault });
    const [password, setPassword] = useState<any>(null);
    const [isGeneratorOpen, setIsGeneratorOpen] = useState(false);
    const updateSecretMutation = useUpdateSecretMutation();
    const decryptSecretMutation = useDecryptSecretMutation();

    const onVaultItemFormChange = (event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
        const value = event.target instanceof HTMLInputElement && event.target.type === "checkbox" ? event.target.checked : event.target.value;
        setVaultItem({ ...item, [event.target.name]: value });
    };

    const onFormSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        const payload = { ...item, password };

        updateSecretMutation.mutate(
            { secretId: vaultItemId, secret: payload },
            {
                onSuccess: () => {
                    setVaultItem({ ...Vault });
                    setPassword(null);
                    toast.success(`The vault item has been modified.`);
                },
                onError: () =>
                    toast.error(
                        "The vault item could not be saved. Review the form data or check the application logs.",
                    ),
            },
        );
    };

    const onPasswordProvided = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        decryptSecretMutation.mutate(
            { secretId: vaultItemId, password },
            {
                onSuccess: (json) => {
                    const newItem = { ...Vault };
                    newItem.name = json["name"];
                    newItem.note = json["note"];
                    newItem.value = json["value"];
                    newItem.type = json["type"];
                    setVaultItem(newItem);
                    toast.success(`The vault item "${newItem.name}" has been loaded.`);
                },
                onError: (err) => {
                    toast.error(err);
                    setPassword(null);
                },
            },
        );
    };

    const onPasswordFormChanged = (event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
        setPassword(event.target.value);
    };

    return (
        <div>
            {item.name !== "" && (
                <>
                    <form onSubmit={onFormSubmit}>
                        <h3>Vault item</h3>
                        <table>
                            <thead>
                                <tr>
                                    <th>Type</th>
                                    <th>Name</th>
                                    <th>Value</th>
                                    <th>Notes</th>
                                    <th>&nbsp;</th>
                                </tr>
                            </thead>
                            <tbody>
                                <tr>
                                    <td>
                                        <NativeSelect
                                            name="type"
                                            aria-label="Type"
                                            onChange={onVaultItemFormChange}
                                            value={item.type || ""}
                                            required
                                        >
                                            <option value="password">Password</option>
                                            <option value="note">Note</option>
                                            <option value="token">Token</option>
                                            <option value="key">Key</option>
                                        </NativeSelect>
                                    </td>
                                    <td>
                                        <NativeInput
                                            type="text"
                                            name="name"
                                            aria-label="Name"
                                            onChange={onVaultItemFormChange}
                                            value={item.name || ""}
                                            required
                                        />
                                    </td>
                                    <td aria-label="Value">
                                        <div className="field has-addons" style={{ marginBottom: 0 }}>
                                            <div className="control is-expanded">
                                                <NativeInput
                                                    type="text"
                                                    name="value"
                                                    aria-label="Value"
                                                    onChange={onVaultItemFormChange}
                                                    value={item.value || ""}
                                                    required
                                                />
                                            </div>
                                            <div className="control">
                                                <button
                                                    type="button"
                                                    className="button is-info"
                                                    onClick={() => setIsGeneratorOpen(true)}
                                                    title="Generate Password…"
                                                    aria-label="Generate Password…"
                                                >
                                                    <CssIcon name="key" />
                                                </button>
                                            </div>
                                        </div>
                                    </td>
                                    <td>
                                        <NativeInput
                                            type="text"
                                            name="note"
                                            onChange={onVaultItemFormChange}
                                            value={item.note || ""}
                                        />
                                    </td>
                                    <td>
                                        <PrimaryButton type="submit">Save</PrimaryButton>
                                    </td>
                                </tr>
                            </tbody>
                        </table>
                    </form>
                    {isGeneratorOpen && (
                        <PasswordGeneratorModal
                            onClose={() => setIsGeneratorOpen(false)}
                            onSelectPassword={(pwd) => {
                                setVaultItem({ ...item, value: pwd });
                            }}
                        />
                    )}
                </>
            )}
            {(item.name === "" || item.name === undefined) && (
                <>
                    <h3>Please provide password</h3>
                    <form onSubmit={onPasswordProvided}>
                        <NativeInput
                            type="password"
                            name="password"
                            onChange={onPasswordFormChanged}
                            value={password || ""}
                            autoComplete="off"
                            required
                        />
                        <FormActions>
                            <PrimaryButton type="submit">Unprotect</PrimaryButton>
                        </FormActions>
                    </form>
                </>
            )}
        </div>
    );
};

export default VaultItemEditPage;
