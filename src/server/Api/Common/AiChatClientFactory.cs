using Reconmap.Api.Application.Services;
using Azure.AI.OpenAI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

namespace Reconmap.Api.Common;

public sealed record AiChatClientContext(IChatClient Client, int MaxOutputTokens);

public interface IAiChatClientFactory
{
    Task<AiChatClientContext> CreateAsync(AiUsageContext? usage = null, CancellationToken cancellationToken = default);
}

public sealed class AiChatClientFactory(IAiSettingsService settingsService, IAiUsageRecorder? usageRecorder = null)
    : IAiChatClientFactory
{
    public async Task<AiChatClientContext> CreateAsync(
        AiUsageContext? usage = null,
        CancellationToken cancellationToken = default)
    {
        var settings = await settingsService.GetRuntimeSettingsAsync(cancellationToken);
        var provider = settings.Provider;
        IChatClient client = provider.Adapter.ToLowerInvariant() switch
        {
            "ollama" => new OllamaApiClient(
                new Uri(GetRequired(settings, "baseUrl")),
                GetRequired(settings, "model")),
            "azure-openai" => new AzureOpenAIClient(
                    new Uri(GetRequired(settings, "endpoint")),
                    new System.ClientModel.ApiKeyCredential(GetRequired(settings, "apiKey")))
                .GetChatClient(GetRequired(settings, "deployment"))
                .AsIChatClient(),
            "openai-compatible" => CreateOpenAiCompatibleClient(settings),
            _ => throw new InvalidOperationException(
                $"AI provider '{provider.Id}' uses unsupported adapter '{provider.Adapter}'.")
        };

        if (usageRecorder != null)
        {
            var target = new AiUsageTarget(
                provider.Id,
                GetModelName(settings),
                GetPrice(settings, "inputPricePerMTok"),
                GetPrice(settings, "outputPricePerMTok"));
            client = new UsageRecordingChatClient(
                client,
                usageRecorder,
                target,
                usage ?? new AiUsageContext(AiFeatures.Other));
        }

        return new AiChatClientContext(client, settings.MaxOutputTokens);
    }

    // Local servers (Ollama, LM Studio, llama.cpp, vLLM) usually ignore the key, but the
    // OpenAI client requires a non-empty one.
    private const string UnusedApiKey = "not-needed";

    private static IChatClient CreateOpenAiCompatibleClient(AiRuntimeSettings settings)
    {
        var provider = settings.Provider;
        var endpoint = settings.Values.TryGetValue(AiProviderFieldKeys.BaseUrl, out var baseUrl) &&
                       !string.IsNullOrWhiteSpace(baseUrl)
            ? baseUrl
            : provider.Endpoint ??
              throw new InvalidOperationException($"{provider.Name} endpoint is not configured.");

        // Providers with a fixed endpoint are hosted services and always need a key.
        // Providers whose endpoint the user sets only need one when the field says so.
        var apiKeyField = provider.Fields.FirstOrDefault(f =>
            f.Key.Equals(AiProviderFieldKeys.ApiKey, StringComparison.OrdinalIgnoreCase));
        var apiKeyRequired = provider.Endpoint != null || apiKeyField is { Required: true };
        var apiKey = apiKeyRequired
            ? GetRequired(settings, AiProviderFieldKeys.ApiKey)
            : settings.Values.TryGetValue(AiProviderFieldKeys.ApiKey, out var key) && !string.IsNullOrWhiteSpace(key)
                ? key
                : UnusedApiKey;

        var model = GetRequired(settings, "model");
        var client = new OpenAIClient(
                new System.ClientModel.ApiKeyCredential(apiKey),
                new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
            .GetChatClient(model)
            .AsIChatClient();

        // These AI API models think by default and the thinking counts against the output limit,
        // which can cut off the JSON answer. Other models may refuse the value, so they are left alone.
        if (provider.Id == "AiApiNetwork" && model is ("deepseek-v4.1-flash" or "glm-5.3-flash" or "gpt-6.1-terra"))
            return client.AsBuilder()
                .ConfigureOptions(options => options.Reasoning ??= new ReasoningOptions { Effort = ReasoningEffort.None })
                .Build();

        return client;
    }

    private static string GetModelName(AiRuntimeSettings settings)
    {
        foreach (var key in new[] { "model", "deployment" })
        {
            if (settings.Values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value;
        }

        return "unknown";
    }

    private static decimal GetPrice(AiRuntimeSettings settings, string key) =>
        settings.Values.TryGetValue(key, out var value) &&
        decimal.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out var price) &&
        price >= 0
            ? price
            : 0m;

    private static string GetRequired(AiRuntimeSettings settings, string key)
    {
        if (settings.Values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;

        var field = settings.Provider.Fields.FirstOrDefault(f =>
            f.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        throw new InvalidOperationException(
            $"{settings.Provider.Name} {field?.Label ?? key} is not configured.");
    }
}
