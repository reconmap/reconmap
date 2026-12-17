# AI Features

Reconmap integrates an AI assistant to automate repetitive analyst tasks and make the platform more agentic — capable of taking initiative without requiring constant human input.

## Configuring the AI provider

AI features are powered by whichever model you configure under **System → AI Settings**. The platform supports:

- **Ollama** (default) — run any compatible model locally; no data leaves your infrastructure
- **OpenAI-compatible (custom endpoint)** — any server or service that speaks the OpenAI chat completions API, at a base URL you choose: local servers such as Ollama, LM Studio, llama.cpp and vLLM, gateways such as LiteLLM, or hosted APIs such as OpenAI and Anthropic. See [Using your own model server](#using-your-own-model-server).
- **Azure OpenAI** — use a cloud-hosted deployment
- **OpenRouter** — access hundreds of models via a single API key
- **AnonRouter** — an OpenAI-compatible router reached with a single API key; requires both an API key and a model identifier
- **Cheaper Inference** — an OpenAI-compatible LLM gateway reached with a single API key; the default model is `gpt-5.4-mini`
- **LLMTR** — a prepaid OpenAI-compatible LLM gateway reached with a single API key; the default model is `qwen/qwen3.8-flash`
- **Infer by Flow7** — an OpenAI-compatible API reached with a single API key that covers GPT, Claude, Gemini and Grok models, each with up to four routes (Low cost, Balanced, Stable, Official API) selected by a suffix on the model ID; the default model is `infer/claude-opus-5-5:low-cost`
- **Atlara** — a local-first, OpenAI-compatible AI API reached with a single API key that covers open models (DeepSeek, GLM, Qwen) plus Claude, GPT and Gemini; the default model is `DeepSeek-V4.1-Flash`
- **Hopscotch**: an OpenAI-compatible LLM router reached with a single API key; model identifiers use the `provider/model` form and the default model is `z-ai/glm-5.3`
- **cheapaimodel** — an OpenAI-compatible LLM gateway reached with a single API key; the default model is `deepseek-v4-1-flash`

### Recommended: Ollama with a security-focused model

For the best results with pentesting workflows, use a model fine-tuned for cybersecurity tasks. Pull one via Ollama and set it as the model in AI Settings:

```bash
ollama pull hf.co/BugTraceAI/BugTraceAI-CORE-Fast
```

Then in **System → AI Settings**, set:

- **Provider**: `Ollama`
- **Base URL**: `http://host.docker.internal:11434/` when Reconmap runs with Docker Compose and Ollama runs on the host (or your Ollama host)
- **Model**: `hf.co/BugTraceAI/BugTraceAI-CORE-Fast`

Any Ollama-compatible model works — this is just a recommended starting point for security-focused workloads.

### Using your own model server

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

### Adding an OpenAI-compatible provider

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

---

## Agentic capabilities

### AI Scan Planning & Tool Chaining

Reconmap automates scanning by analyzing target inputs (URL, domain, IP, hostname, code repository) and generating an optimal execution plan:

- **Target Analysis**: When entering a target on the **Run scan** page, the AI identifies the target type and scope.
- **Ordered Tool Recommendations**: The AI receives the usage examples from the [command catalog](../commands/catalog.md) that fit the target type and objective, and picks and orders the relevant ones (up to 12), along with a written strategy and rationale.
- **Adapted arguments**: The AI may adapt an example's arguments to the target, for example to scan fewer ports or pick other templates. Reconmap checks the result: the target must still be there, the output flags the parser needs must be kept, and there may be no shell syntax, denied flags or paths outside a cloned repository. Arguments that fail a check are replaced by the example's own. Accepted changes are marked **Adapted by AI** on the scan page. See [AI-adapted arguments](../commands/catalog.md#ai-adapted-arguments).
- **Validated plans**: Only examples from the command catalog that apply to the target type are accepted from the model, and intrusive examples (brute force, exploitation) are never scheduled. If the AI is unavailable or returns nothing usable, a rule-based plan with each tool's default example is used.
- **Tracked execution**: The plan becomes a scan whose tool-by-tool progress is kept on the server and listed under **Scan history**.

### Automatic finding triage (background)

When a scan completes and findings are discovered, Reconmap automatically runs a triage assessment for each new finding. This happens in the background as part of scan result processing — no user action required.

The triage report covers:

- **Severity assessment** — confirms or adjusts the detected risk level with justification
- **Exploitability** — how easily the finding could be exploited in the wild
- **Attack surface** — which systems or data are at risk
- **Immediate actions** — up to three specific next steps for the analyst
- **False positive check** — reasons the finding might not be a real issue

The result is stored with the finding and visible on the **Triage** tab of the finding details page.

### On-demand finding triage

You can also request a fresh triage for any existing finding from the **Triage** tab on the finding details page. This is useful after updating the summary or description, or when you want a second opinion from a different model.

### Remediation generation

On the **Remediation** tab of a finding, click **Generate remediation instructions with AI** to produce step-by-step fix guidance based on the finding summary.

### Asset enrichment / next-step suggestions

On any asset details page, click **Suggest commands** to get a tactical plan including:

- Recommended tools for the asset type
- Exact runnable commands with the asset name substituted in
- Key indicators of compromise to look for

### Automatic parser output analysis

When using the **Generic LLM** output parser for a command, Reconmap passes the raw tool output to the AI to extract structured assets and findings automatically. This allows any tool's output to be ingested without writing a custom parser.

---

## Usage and cost tracking

Every AI call is recorded (provider, model, feature, project, user, token counts, latency and estimated cost) and summarised on **System → Usage**. To get a cost estimate, enter the provider's prices per one million input and output tokens in **System → AI Settings**. Without prices, only token counts are shown. See [System monitoring](../../admin-manual/system-monitoring.md) for the full list of metrics.

Provider definitions in `ai-providers.json` can offer the same two price fields by including the `inputPricePerMTok` and `outputPricePerMTok` keys (text fields). The bundled providers already do.

---

## Privacy and data handling

When using Infer by Flow7, tool output, finding descriptions, and asset names are sent to Infer, a third-party provider, for inference. As with the other third-party providers below, ensure this complies with your organisation's data handling policies and the scope of work agreed with your client.

When using Ollama, all inference happens on your own infrastructure — no data is sent to external services.

When using Azure OpenAI, OpenRouter, AnonRouter, Cheaper Inference, LLMTR, Atlara, Hopscotch or cheapaimodel, tool output, finding descriptions, and asset names are sent to the configured third-party provider for inference. Ensure this complies with your organisation's data handling policies and the scope of work agreed with your client.
