import { useSystemAiSettingsQuery, useSystemAiSettingsUpdateMutation } from "api/system";
import Form from "components/forms/Form";
import FormActions from "components/forms/FormActions";
import FormField from "components/forms/FormField";
import NativeCheckbox from "components/forms/NativeCheckbox";
import NativeInput from "components/forms/NativeInput";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import { useMemo, useState, type FormEvent, type ChangeEvent } from "react";
import PageSkeleton from "components/ui/PageSkeleton";
import Breadcrumb from "components/ui/Breadcrumb";
import NativeSelect from "components/forms/NativeSelect";
import { useTranslation } from "react-i18next";

export const buildSettingsPayload = (provider, providerValues, clearedSecrets) => {
    const settings = {};

    for (const field of provider.fields) {
        const value = providerValues?.[field.key] ?? "";
        if (field.type === "secret") {
            if (clearedSecrets[field.key]) {
                settings[field.key] = null;
            } else if (value.trim() !== "") {
                settings[field.key] = value;
            }
        } else {
            settings[field.key] = value.trim() === "" ? null : value;
        }
    }

    return settings;
};

// A preset only fills plain fields: secrets such as API keys are always typed by the user.
export const applyPreset = (provider, providerValues, preset) => {
    const values = { ...providerValues };
    for (const field of provider.fields) {
        if (field.type !== "secret" && preset.values?.[field.key] !== undefined) {
            values[field.key] = preset.values[field.key];
        }
    }
    return values;
};

export const findMatchingPreset = (provider, providerValues) =>
    (provider.presets ?? []).find((preset) =>
        Object.entries(preset.values ?? {}).every(([key, value]) => (providerValues?.[key] ?? "") === value),
    );

const buildAiForm = (data) => {
    const values = {};
    for (const provider of data?.providers ?? []) {
        values[provider.id] = { ...(data.values?.[provider.id] ?? {}) };
        for (const field of provider.fields) {
            values[provider.id][field.key] ??= field.defaultValue ?? "";
            if (field.type === "secret") values[provider.id][field.key] = "";
        }
    }

    return {
        providerId: data?.provider ?? "",
        maxOutputTokens: String(data?.maxOutputTokens ?? 4000),
        values,
        clearedSecrets: {},
    };
};

const SystemAiSettingsPage = () => {
    const [t] = useTranslation();
    const { data, isLoading } = useSystemAiSettingsQuery();
    const updateMutation = useSystemAiSettingsUpdateMutation();
    const [edits, setEdits] = useState<any>(null);

    // Until the user edits the form, it shows the saved settings.
    const { providerId, maxOutputTokens, values, clearedSecrets } = edits ?? buildAiForm(data);
    const updateForm = (update) => setEdits((current) => update(current ?? buildAiForm(data)));

    const provider = useMemo(
        () => data?.providers.find((candidate) => candidate.id === providerId),
        [data, providerId],
    );

    const updateSetting = (key, value) => {
        updateForm((form) => ({
            ...form,
            values: {
                ...form.values,
                [providerId]: {
                    ...form.values[providerId],
                    [key]: value,
                },
            },
        }));
    };

    const selectPreset = (presetName) => {
        const preset = provider?.presets?.find((candidate) => candidate.name === presetName);
        if (!preset) return;
        updateForm((form) => ({
            ...form,
            values: {
                ...form.values,
                [providerId]: applyPreset(provider, form.values[providerId], preset),
            },
        }));
    };

    const toggleClearSecret = (key, checked) => {
        updateForm((form) => ({ ...form, clearedSecrets: { ...form.clearedSecrets, [key]: checked } }));
        if (checked) updateSetting(key, "");
    };

    const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        if (!provider) return;

        const payload = {
            provider: provider.id,
            maxOutputTokens: maxOutputTokens === "" ? null : Number(maxOutputTokens),
            settings: buildSettingsPayload(provider, values[provider.id], clearedSecrets),
        };

        try {
            await updateMutation.mutateAsync(payload);
            toast.success("AI settings saved");
            updateForm((form) => ({
                ...form,
                values: {
                    ...form.values,
                    [provider.id]: {
                        ...form.values[provider.id],
                        ...Object.fromEntries(
                            provider.fields.filter((field) => field.type === "secret").map((field) => [field.key, ""]),
                        ),
                    },
                },
                clearedSecrets: {},
            }));
        } catch (error) {
            toast.error((error as any).message ?? "Unable to save AI settings");
        }
    };

    if (isLoading || !data || !provider) return <PageSkeleton />;

    const presets = provider.presets ?? [];
    const matchingPreset = findMatchingPreset(provider, values[provider.id]);

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <div>System</div>
                </Breadcrumb>
            </div>

            <PageTitleHeader title={t("AI settings")} />

            <Form layout="horizontal" onSubmit={handleSubmit}>
                <FormField
                    label="Provider"
                    control={
                        <NativeSelect
                            name="provider"
                            value={providerId}
                            onChange={(event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
                                updateForm((form) => ({ ...form, providerId: event.target.value, clearedSecrets: {} }));
                            }}
                        >
                            {data.providers.map((item) => (
                                <option key={item.id} value={item.id}>
                                    {item.name}
                                </option>
                            ))}
                        </NativeSelect>
                    }
                />

                <FormField
                    label="Max output tokens"
                    control={
                        <NativeInput
                            type="number"
                            min="1"
                            required
                            name="maxOutputTokens"
                            value={maxOutputTokens}
                            onChange={(event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => updateForm((form) => ({ ...form, maxOutputTokens: event.target.value }))}
                        />
                    }
                />

                <hr />
                <h2 className="title is-5">{provider.name}</h2>

                {presets.length > 0 && (
                    <FormField
                        label="Preset"
                        htmlFor="aiPreset"
                        control={
                            <>
                                <NativeSelect
                                    id="aiPreset"
                                    name="preset"
                                    value={matchingPreset?.name ?? ""}
                                    onChange={(event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => selectPreset(event.target.value)}
                                >
                                    <option value="">Custom</option>
                                    {presets.map((preset) => (
                                        <option key={preset.name} value={preset.name}>
                                            {preset.name}
                                        </option>
                                    ))}
                                </NativeSelect>
                                <p className="help">
                                    {matchingPreset?.description ??
                                        "Choose a preset to fill in the base URL and model, then adjust them if needed."}
                                </p>
                            </>
                        }
                    />
                )}

                {provider.fields.map((field) => {
                    const isSecret = field.type === "secret";
                    const isCleared = clearedSecrets[field.key] ?? false;
                    return (
                        <div key={field.key}>
                            <FormField
                                label={field.label}
                                control={
                                    <NativeInput
                                        type={isSecret ? "password" : field.type}
                                        name={field.key}
                                        value={values[provider.id]?.[field.key] ?? ""}
                                        onChange={(event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => updateSetting(field.key, event.target.value)}
                                        placeholder={
                                            isSecret && field.hasValue
                                                ? "Leave blank to keep the stored value"
                                                : field.placeholder
                                        }
                                        required={field.required && (!isSecret || (!field.hasValue && !isCleared))}
                                        disabled={isCleared}
                                    />
                                }
                            />

                            {isSecret && field.hasValue && (
                                <FormField
                                    control={
                                        <NativeCheckbox
                                            checked={isCleared}
                                            onChange={(event: any) => toggleClearSecret(field.key, event.target.checked)}
                                        >
                                            Clear stored {field.label.toLowerCase()}
                                        </NativeCheckbox>
                                    }
                                />
                            )}
                        </div>
                    );
                })}

                <FormActions>
                    <PrimaryButton type="submit">Save</PrimaryButton>
                </FormActions>
            </Form>
        </div>
    );
};

export default SystemAiSettingsPage;
