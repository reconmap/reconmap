import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { applyPreset, buildSettingsPayload, findMatchingPreset } from "./SystemAiSettingsPage";

const { aiSettingsData } = vi.hoisted(() => ({
    aiSettingsData: {
        provider: "ConfiguredProvider",
        maxOutputTokens: 4000,
        providers: [
            {
                id: "ConfiguredProvider",
                name: "Configured provider",
                fields: [
                    {
                        key: "customModel",
                        label: "Custom model",
                        type: "text",
                        required: true,
                        placeholder: "model/from-config",
                        defaultValue: null,
                        hasValue: false,
                    },
                ],
                presets: [],
            },
            {
                id: "Custom",
                name: "Custom endpoint",
                fields: [
                    { key: "baseUrl", label: "Base URL", type: "url", required: true, defaultValue: null, hasValue: false },
                    { key: "apiKey", label: "API key", type: "secret", required: false, defaultValue: null, hasValue: false },
                    { key: "model", label: "Model", type: "text", required: true, defaultValue: null, hasValue: false },
                ],
                presets: [
                    {
                        name: "Local server",
                        description: "A model server on this machine.",
                        values: { baseUrl: "http://localhost:11434/v1", model: "llama3.2" },
                    },
                ],
            },
        ],
        values: { ConfiguredProvider: { customModel: "" }, Custom: { baseUrl: "", model: "" } },
    },
}));

vi.mock("api/system.js", () => ({
    useSystemAiSettingsQuery: () => ({
        isLoading: false,
        data: aiSettingsData,
    }),
    useSystemAiSettingsUpdateMutation: () => ({ mutateAsync: vi.fn() }),
}));

import SystemAiSettingsPage from "./SystemAiSettingsPage";

it("renders providers and fields supplied by the API", async () => {
    render(
        <MemoryRouter>
            <SystemAiSettingsPage />
        </MemoryRouter>,
    );

    expect(screen.getByRole("option", { name: "Configured provider" })).toBeInTheDocument();
    expect(screen.getByPlaceholderText("model/from-config")).toBeInTheDocument();
});

it("builds generic settings while preserving blank secrets unless explicitly cleared", () => {
    const provider = {
        fields: [
            { key: "apiKey", type: "secret" },
            { key: "model", type: "text" },
        ],
    };

    expect(buildSettingsPayload(provider, { apiKey: "", model: "vendor/model" }, {})).toEqual({
        model: "vendor/model",
    });
    expect(buildSettingsPayload(provider, { apiKey: "", model: "vendor/model" }, { apiKey: true })).toEqual({
        apiKey: null,
        model: "vendor/model",
    });
});

it("fills the base URL and model when a preset is chosen", () => {
    const { container } = render(
        <MemoryRouter>
            <SystemAiSettingsPage />
        </MemoryRouter>,
    );

    fireEvent.change(container.querySelector('select[name="provider"]')!, { target: { value: "Custom" } });
    fireEvent.change(screen.getByLabelText("Preset"), { target: { value: "Local server" } });

    expect(screen.getByDisplayValue("http://localhost:11434/v1")).toBeInTheDocument();
    expect(screen.getByDisplayValue("llama3.2")).toBeInTheDocument();
    expect(screen.getByText("A model server on this machine.")).toBeInTheDocument();
});

it("applies presets to plain fields only and recognises the matching preset", () => {
    const provider = {
        fields: [
            { key: "baseUrl", type: "url" },
            { key: "apiKey", type: "secret" },
            { key: "model", type: "text" },
        ],
        presets: [{ name: "Local", values: { baseUrl: "http://localhost:1234/v1", model: "m", apiKey: "ignored" } }],
    };
    const preset = provider.presets[0];

    expect(applyPreset(provider, { baseUrl: "", apiKey: "typed", model: "" }, preset)).toEqual({
        baseUrl: "http://localhost:1234/v1",
        apiKey: "typed",
        model: "m",
    });

    const local = { name: "Local", values: { baseUrl: "http://localhost:1234/v1", model: "m" } };
    expect(findMatchingPreset({ presets: [local] }, { baseUrl: "http://localhost:1234/v1", model: "m" })).toBe(local);
    expect(findMatchingPreset({ presets: [local] }, { baseUrl: "http://localhost:1234/v1", model: "other" })).toBeUndefined();
});
