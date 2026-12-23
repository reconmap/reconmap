import { type ChangeEvent } from "react";
import FormField from "components/forms/FormField";
import NativeSelect from "components/forms/NativeSelect";
import NativeTextArea from "components/forms/NativeTextArea";
import { AssetScopes, type AssetScope } from "models/assetScopes";

type Props = {
    scope: AssetScope;
    scopeNote: string;
    onChange: (event: ChangeEvent<HTMLSelectElement | HTMLTextAreaElement>) => void;
};

const AssetScopeFields = ({ scope, scopeNote, onChange }: Props) => (
    <>
        <FormField
            label="Scope"
            control={
                <NativeSelect name="scope" aria-label="Scope" value={scope} onChange={onChange}>
                    {AssetScopes.map(({ value, label }) => (
                        <option key={value} value={value}>
                            {label}
                        </option>
                    ))}
                </NativeSelect>
            }
        />
        <FormField
            label="Scope note"
            control={
                <NativeTextArea
                    name="scopeNote"
                    aria-label="Scope note"
                    rows={2}
                    value={scopeNote}
                    placeholder="e.g. Hosted by a third party"
                    onChange={onChange}
                />
            }
        />
    </>
);

export default AssetScopeFields;
