---
title: AI providers
---

Choose the model that powers the [AI features](../../user-guide/ai-features.md) under **Settings > AI settings**. It can run on your own infrastructure or be a hosted service.

![AI settings](../../images/screenshots/ai-settings.png)

## Supported providers

- **Ollama** (default) — run any compatible model locally; no data leaves your infrastructure
- **OpenAI-compatible (custom endpoint)** — any server or service that speaks the OpenAI chat completions API, at a base URL you choose: local servers such as Ollama, LM Studio, llama.cpp and vLLM, gateways such as LiteLLM, or hosted APIs such as OpenAI and Anthropic. See [Using your own model server](#using-your-own-model-server).
- **Azure OpenAI** — use a cloud-hosted deployment
- **OpenRouter** — access hundreds of models via a single API key
- **AnonRouter** — an OpenAI-compatible router reached with a single API key; requires both an API key and a model identifier
- **Cheaper Inference** — an OpenAI-compatible LLM gateway reached with a single API key; the default model is `gpt-5.4-mini`
- **LLMTR** — a prepaid OpenAI-compatible LLM gateway reached with a single API key; the default model is `qwen/qwen3.8-flash`
- **Infer by Flow7** — an OpenAI-compatible API reached with a single API key that covers GPT, Claude, Gemini and Grok models, each with up to four routes (Low cost, Balanced, Stable, Official API) selected by a suffix on the model ID; the default model is `infer/claude-opus-5-5:low-cost`
- **Atlara** — a local-first, OpenAI-compatible AI API reached with a single API key that covers open models (DeepSeek, GLM, Qwen) plus Claude, GPT and Gemini; the default model is `DeepSeek-V4.1-Flash`
- **AI API (aiapi.network)** — a prepaid OpenAI-compatible API for models from several labs, reached with a single API key; the default model is `deepseek-v4.1-flash`
- **cheapaimodel** — an OpenAI-compatible LLM gateway reached with a single API key; the default model is `deepseek-v4-1-flash`

## Provider settings

- **Ollama**: Configure the Ollama base URL and Model name (e.g. `llama3.2`).
- **Azure OpenAI**: Configure the endpoint URL, API key, and model deployment name.
- **OpenRouter**: Configure the API key and preferred model name (e.g. `meta-llama/llama-3.1-70b-instruct`).
- **AnonRouter**: Configure the API key and model name. Both are required; there is no default model. Enter the model identifier exactly as the provider lists it — identifiers are case-sensitive and may contain a `provider/model` prefix.
- **Cheaper Inference**: Configure the API key and model name (e.g. `gpt-5.4-mini`). Model identifiers are bare, without a `provider/` prefix (e.g. `claude-sonnet-5`, `deepseek-v4-flash`).
- **LLMTR**: Configure the API key and model name (e.g. `qwen/qwen3.8-flash`). Model identifiers use the `vendor/model` form (e.g. `anthropic/claude-sonnet-5.5`, `deepseek/deepseek-v4-pro`); the list of models is public at `https://llmtr.com/v1/models`.
- **Infer by Flow7**: Configure the API key and model name (e.g. `infer/claude-opus-5-5:low-cost`). Model identifiers take the form `infer/<model>:<route>`, where the route is `low-cost`, `balanced`, `stable` or `official` (e.g. `infer/gpt-6.3-astra:low-cost`, `infer/claude-opus-5-5:stable`); the models and the price of each route are listed at `https://infer.flow7.org/models`.
- **Atlara**: Configure the API key and model name (e.g. `DeepSeek-V4.1-Flash`). Model identifiers are case-sensitive and are entered exactly as listed at `https://atlara.ai/models` (e.g. `GLM-5.3`, `qwen/qwen3.8-27b`, `claude-haiku-5.5`).
- **AI API (aiapi.network)**: Configure the API key (created at `https://aiapi.network/keys`) and model name (e.g. `deepseek-v4.1-flash`). Model identifiers are bare, without a `provider/` prefix (e.g. `glm-5.3-flash`, `gpt-6.1-terra`), and are listed at `https://aiapi.network/models`.
- **cheapaimodel**: Configure the API key and model name (e.g. `deepseek-v4-1-flash`). Model identifiers are bare, without a `provider/` prefix (e.g. `glm-5.3`, `kimi-k3`).

You can also set **Max output tokens**, which limits the length of each response.

API keys are encrypted before storage and are never returned to the browser. When you edit the settings, leave a key field blank to keep the stored value.

## Recommended: Ollama with a security-focused model

For the best results with pentesting workflows, use a model fine-tuned for cybersecurity tasks. Pull one via Ollama and set it as the model in AI Settings:

```bash
ollama pull hf.co/BugTraceAI/BugTraceAI-CORE-Fast
```

Then in **Settings > AI settings**, set:

- **Provider**: `Ollama`
- **Base URL**: `http://host.docker.internal:11434/` when Reconmap runs with Docker Compose and Ollama runs on the host (or your Ollama host)
- **Model**: `hf.co/BugTraceAI/BugTraceAI-CORE-Fast`

Any Ollama-compatible model works — this is just a recommended starting point for security-focused workloads.

## Using your own model server

Choose **OpenAI-compatible (custom endpoint)** as the provider to use any model
server or service with an OpenAI-compatible API. It has three settings:

- **Base URL**: the API root, usually ending in `/v1`.
- **API key**: optional. Leave it empty for local servers that do not check
  it; hosted services such as OpenAI and Anthropic require one. The key is
  encrypted at rest.
- **Model**: the model name the server expects.

The **Preset** list fills in the base URL and model for common setups. Pick one,
then change the model to one your server actually has, and enter an API key if
the service needs it. A preset never sets the API key.

| Preset | Base URL | Model |
|---|---|---|
| Ollama (local) | `http://host.docker.internal:11434/v1` | `llama3.2` |
| LM Studio (local) | `http://host.docker.internal:1234/v1` | `qwen2.5-7b-instruct` |
| llama.cpp server (local) | `http://host.docker.internal:8080/v1` | `default` (llama-server ignores it) |
| vLLM (self-hosted) | `http://host.docker.internal:8000/v1` | `meta-llama/Llama-3.1-8B-Instruct` |
| LiteLLM proxy (self-hosted) | `http://host.docker.internal:4000/v1` | `gpt-5.4-mini` (use one of your proxy's model aliases) |
| OpenAI | `https://api.openai.com/v1` | `gpt-5.4-mini` |
| Anthropic | `https://api.anthropic.com/v1` | `claude-opus-5-5` |

The local presets use `host.docker.internal`, which is how the API container
reaches a server running on the Docker host. The Docker Compose file maps that
name to the host for the API service, so it also works on Linux. Make sure the
server listens on an address the container can reach (for Ollama, set
`OLLAMA_HOST=0.0.0.0`). On Kubernetes or a bare-metal install, replace it with
the server's actual host name, for example `http://ollama.ai.svc:11434/v1`.

Local Ollama works with either the **Ollama** provider or the custom endpoint
preset. The **Ollama** provider uses Ollama's native API; its base URL is the
server root (`http://host.docker.internal:11434/`), without `/v1`.

## Adding an OpenAI-compatible provider

Most deployments do not need to change the catalog: use the
[custom endpoint](#using-your-own-model-server) instead. Deployment maintainers
can still add another OpenAI-compatible model router without
changing the database, API DTOs, or dashboard. Add its definition to
`src/server/Api/ai-providers.json` with a unique ID, display name, the
`openai-compatible` adapter, an absolute API endpoint, and its form fields.
For example:

```json
{
  "Id": "ExampleRouter",
  "Name": "Example Router",
  "Adapter": "openai-compatible",
  "Endpoint": "https://router.example/api/v1",
  "Fields": [
    {
      "Key": "apiKey",
      "Label": "API key",
      "Type": "secret",
      "Required": true
    },
    {
      "Key": "model",
      "Label": "Model",
      "Type": "text",
      "Required": true
    }
  ]
}
```

Leave out `Endpoint` and add a `baseUrl` field (type `url`) to let users choose
the endpoint, as the built-in custom endpoint provider does. In that case the
`apiKey` field is only required when it is marked `Required`. A provider can
also list `Presets`, each with a `Name`, an optional `Description` and the
`Values` it fills in; presets cannot set secret fields:

```json
"Presets": [
  {
    "Name": "Ollama (local)",
    "Description": "Ollama's OpenAI-compatible API on the Docker host.",
    "Values": { "baseUrl": "http://host.docker.internal:11434/v1", "model": "llama3.2" }
  }
]
```

Supported field types are `text`, `url`, and `secret`. Secret fields are
write-only in the settings API and encrypted at rest. Provider and field IDs
must remain stable because they identify stored settings. Providers requiring
a protocol other than Ollama, Azure OpenAI, or an OpenAI-compatible API need a
corresponding API adapter.

## Usage and cost tracking

Every AI call is recorded (provider, model, feature, project, user, token counts, latency and estimated cost) and summarised on **Help & Support > System usage**. To get a cost estimate, enter the provider's prices per one million input and output tokens in **Settings > AI settings**. Without prices, only token counts are shown. See [System monitoring](../operations/monitoring.md) for the full list of metrics.

Provider definitions in `ai-providers.json` can offer the same two price fields by including the `inputPricePerMTok` and `outputPricePerMTok` keys (text fields). The bundled providers already do.

## Privacy and data handling

- **Ollama on your own infrastructure:** all inference happens there and no data is sent to external services.
- **OpenAI-compatible (custom endpoint):** data goes to the base URL you configure, which can be your own server or a hosted service.
- **Azure OpenAI, OpenRouter, AnonRouter, Cheaper Inference, LLMTR, Infer by Flow7, Atlara and cheapaimodel:** tool output, finding descriptions and asset names are sent to that third-party provider for inference.
- **AI API (aiapi.network):** tool output, finding descriptions and asset names are sent to AI API, which sends them to independent AI providers. They run the models or pass requests on to other companies.

Before using a third-party provider, make sure this complies with your organisation's data handling policies and the scope of work agreed with your client.
