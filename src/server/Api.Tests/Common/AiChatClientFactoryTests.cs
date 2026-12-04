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
