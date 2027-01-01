using System.Net;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common;

namespace Api.Tests.Common;

public class AiChatClientFactoryTests
{
    [Theory]
    [InlineData("ollama")]
    [InlineData("azure-openai")]
    [InlineData("openai-compatible")]
    public async Task CreateAsync_BuildsClientsForEveryAdapter(string adapter)
    {
        var provider = new AiProviderDefinition
        {
            Id = "Test",
            Name = "Test provider",
            Adapter = adapter,
            Endpoint = adapter == "openai-compatible" ? "https://example.com/v1" : null
        };
        var values = adapter switch
        {
            "ollama" => new Dictionary<string, string>
            {
                ["baseUrl"] = "http://localhost:11434/",
                ["model"] = "test-model"
            },
            "azure-openai" => new Dictionary<string, string>
            {
                ["endpoint"] = "https://example.openai.azure.com/",
                ["apiKey"] = "secret",
                ["deployment"] = "test-deployment"
            },
            _ => new Dictionary<string, string>
            {
                ["apiKey"] = "secret",
                ["model"] = "test/model"
            }
        };
        var factory = new AiChatClientFactory(new FakeSettingsService(
            new AiRuntimeSettings(provider, 1234, values)));

        var result = await factory.CreateAsync();

        Assert.NotNull(result.Client);
        Assert.Equal(1234, result.MaxOutputTokens);
    }

    [Fact]
    public async Task CreateAsync_WithMissingRequiredValue_ThrowsHelpfulError()
    {
        var provider = new AiProviderDefinition
        {
            Id = "Router",
            Name = "Router",
            Adapter = "openai-compatible",
            Endpoint = "https://example.com/v1",
            Fields = [new AiProviderFieldDefinition { Key = "apiKey", Label = "API key", Type = "secret" }]
        };
        var factory = new AiChatClientFactory(new FakeSettingsService(
            new AiRuntimeSettings(provider, 4000, new Dictionary<string, string>())));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => factory.CreateAsync());

        Assert.Equal("Router API key is not configured.", exception.Message);
    }

    [Fact]
    public async Task CreateAsync_WithUserSetBaseUrl_DoesNotRequireAnApiKey()
    {
        var provider = new AiProviderDefinition
        {
            Id = "Custom",
            Name = "Custom",
            Adapter = "openai-compatible",
            Fields =
            [
                new AiProviderFieldDefinition { Key = "baseUrl", Label = "Base URL", Type = "url", Required = true },
                new AiProviderFieldDefinition { Key = "apiKey", Label = "API key", Type = "secret" },
                new AiProviderFieldDefinition { Key = "model", Label = "Model", Required = true }
            ]
        };
        var factory = new AiChatClientFactory(new FakeSettingsService(new AiRuntimeSettings(
            provider,
            4000,
            new Dictionary<string, string>
            {
                ["baseUrl"] = "http://localhost:11434/v1",
                ["model"] = "llama3.2"
            })));

        var result = await factory.CreateAsync();

        Assert.NotNull(result.Client);
    }

    [Fact]
    public async Task CreateAsync_WithCustomEndpointButNoBaseUrl_ThrowsHelpfulError()
    {
        var provider = new AiProviderDefinition
        {
            Id = "Custom",
            Name = "Custom",
            Adapter = "openai-compatible",
            Fields = [new AiProviderFieldDefinition { Key = "baseUrl", Label = "Base URL", Type = "url" }]
        };
        var factory = new AiChatClientFactory(new FakeSettingsService(new AiRuntimeSettings(
            provider,
            4000,
            new Dictionary<string, string> { ["model"] = "llama3.2" })));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => factory.CreateAsync());

        Assert.Equal("Custom endpoint is not configured.", exception.Message);
    }

    [Theory]
    [InlineData("AiApiNetwork", "deepseek-v4.1-flash", "none")]
    [InlineData("AiApiNetwork", "glm-5.3-flash", "none")]
    [InlineData("AiApiNetwork", "gpt-6.1-terra", "none")]
    [InlineData("AiApiNetwork", "another-model", null)]
    [InlineData("Atlara", "deepseek-v4.1-flash", null)]
    public async Task CreateAsync_TurnsThinkingOffOnlyForKnownAiApiModels(string id, string model, string? expected)
    {
        using var listener = new HttpListener();
        var port = Random.Shared.Next(20000, 60000);
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var provider = new AiProviderDefinition
        {
            Id = id,
            Name = id,
            Adapter = "openai-compatible",
            Endpoint = $"http://127.0.0.1:{port}/v1"
        };
        var factory = new AiChatClientFactory(new FakeSettingsService(new AiRuntimeSettings(
            provider,
            4000,
            new Dictionary<string, string> { ["apiKey"] = "secret", ["model"] = model })));
        var context = await factory.CreateAsync();

        var reply = context.Client.GetResponseAsync(
            "hello", new ChatOptions { MaxOutputTokens = context.MaxOutputTokens });
        var http = await listener.GetContextAsync();
        using var body = await JsonDocument.ParseAsync(http.Request.InputStream);
        http.Response.ContentType = "application/json";
        await http.Response.OutputStream.WriteAsync(
            """{"id":"1","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}]}"""u8.ToArray());
        http.Response.Close();

        Assert.Equal("ok", (await reply).Text);
        var effort = body.RootElement.TryGetProperty("reasoning_effort", out var value) ? value.GetString() : null;
        Assert.Equal(expected, effort);
    }

    private sealed class FakeSettingsService(AiRuntimeSettings settings) : IAiSettingsService
    {
        public Task<AiRuntimeSettings> GetRuntimeSettingsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(settings);

        public Task<AiSettingsResponse> GetAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AiSettingsResponse> UpdateAsync(
            AiSettingsUpdateRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
