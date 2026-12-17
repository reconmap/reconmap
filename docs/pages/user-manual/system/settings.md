---
title: System settings
parent: System
grand_parent: User manual
---

The **system settings** view allows administrators to configure the Reconmap application.

## Mail Settings

The **mail settings** view allows you to configure the SMTP server used for sending emails (notifications, reports, etc.).

![Mail settings](/images/screenshots/mail-settings.png)

You can specify:

- SMTP server address and port.
- Authentication credentials (username and password).
- Encryption type (SSL/TLS).
- Sender name and email.

## AI Settings

The **AI settings** view allows you to configure the AI features in Reconmap, such as finding summary and remediation advice generation.

![AI settings](/images/screenshots/ai-settings.png)

You can specify:

- **AI Provider**: Select between Ollama (for self-hosted local models), Azure OpenAI, OpenRouter, AnonRouter, Cheaper Inference, LLMTR, Atlara, Hopscotch, or cheapaimodel.
- **Provider Settings**:
  - **Ollama**: Configure the Ollama base URL and Model name (e.g. `llama3.2`).
  - **Azure OpenAI**: Configure the endpoint URL, API key, and model deployment name.
  - **OpenRouter**: Configure the API key and preferred model name (e.g. `meta-llama/llama-3.1-70b-instruct`).
  - **AnonRouter**: Configure the API key and model name. Both are required; there is no default model. Enter the model identifier exactly as the provider lists it — identifiers are case-sensitive and may contain a `provider/model` prefix.
  - **Cheaper Inference**: Configure the API key and model name (e.g. `gpt-5.4-mini`). Model identifiers are bare, without a `provider/` prefix (e.g. `claude-sonnet-5`, `deepseek-v4-flash`).
  - **LLMTR**: Configure the API key and model name (e.g. `qwen/qwen3.8-flash`). Model identifiers use the `vendor/model` form (e.g. `anthropic/claude-sonnet-5.5`, `deepseek/deepseek-v4-pro`); the list of models is public at `https://llmtr.com/v1/models`.
  - **Infer by Flow7**: Configure the API key and model name (e.g. `infer/claude-opus-5-5:low-cost`). Model identifiers take the form `infer/<model>:<route>`, where the route is `low-cost`, `balanced`, `stable` or `official` (e.g. `infer/gpt-6.3-astra:low-cost`, `infer/claude-opus-5-5:stable`); the models and the price of each route are listed at `https://infer.flow7.org/models`.
  - **Atlara**: Configure the API key and model name (e.g. `DeepSeek-V4.1-Flash`). Model identifiers are case-sensitive and are entered exactly as listed at `https://atlara.ai/models` (e.g. `GLM-5.3`, `qwen/qwen3.8-27b`, `claude-haiku-5.5`).
  - **Hopscotch**: Configure the API key and model name (e.g. `z-ai/glm-5.3`). Model identifiers use the `provider/model` form and name the provider that serves the model (e.g. `google-aistudio/gemini-4-neon`, `moonshot-kimi/kimi-k3.1-pro`); a bare identifier such as `glm-5.3` is rejected. Create a key at `https://platform.hopscotchlabs.ai/keys`; the list of models is at `https://api.hopscotchlabs.ai/v1/models` and needs the key.
  - **cheapaimodel**: Configure the API key and model name (e.g. `deepseek-v4-1-flash`). Model identifiers are bare, without a `provider/` prefix (e.g. `glm-5.3`, `kimi-k3`).
- **Max output tokens**: Control the maximum response length.

The provider selector and its fields are generated from the API's
`ai-providers.json` catalog. API keys are encrypted before storage and are
never returned to the browser; leaving a populated key field blank preserves
the stored value.

These AI features help you speed up the reporting process by automatically generating descriptions and advice for reported findings.
