using Reconmap.Api.Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace tests.Application.Services;

public class AiProviderCatalogTests
{
    [Fact]
    public void Constructor_RejectsDuplicateProviderIds()
    {
        var options = Options.Create(new AiProviderCatalogOptions
        {
            DefaultProvider = "one",
            Providers =
            [
                new AiProviderDefinition { Id = "one", Name = "One", Adapter = "ollama" },
                new AiProviderDefinition { Id = "ONE", Name = "Duplicate", Adapter = "ollama" }
            ]
        });

        var exception = Assert.Throws<InvalidOperationException>(() => new AiProviderCatalog(options));

        Assert.Contains("duplicated", exception.Message);
    }

    [Theory]
    [InlineData("unknown", null)]
    [InlineData("openai-compatible", "relative")]
    public void Constructor_RejectsInvalidAdapterConfiguration(string adapter, string? endpoint)
    {
        var options = Options.Create(new AiProviderCatalogOptions
        {
            DefaultProvider = "provider",
            Providers =
            [
                new AiProviderDefinition
                {
                    Id = "provider", Name = "Provider", Adapter = adapter, Endpoint = endpoint
                }
            ]
        });

        Assert.Throws<InvalidOperationException>(() => new AiProviderCatalog(options));
    }

    [Fact]
    public void Constructor_AcceptsOpenAiCompatibleProviderWithUserSetBaseUrl()
    {
        var catalog = new AiProviderCatalog(Options.Create(new AiProviderCatalogOptions
        {
            DefaultProvider = "custom",
            Providers = [CreateCustomProvider()]
        }));

        Assert.Equal("Local", catalog.GetProvider("custom").Presets.Single().Name);
    }

    [Fact]
    public void Constructor_RejectsOpenAiCompatibleProviderWithoutEndpointOrBaseUrl()
    {
        var provider = CreateCustomProvider();
        provider.Fields.RemoveAll(field => field.Key == "baseUrl");
        provider.Presets.Clear();

        var exception = Assert.Throws<InvalidOperationException>(() => new AiProviderCatalog(Options.Create(
            new AiProviderCatalogOptions { DefaultProvider = "custom", Providers = [provider] })));

        Assert.Contains("baseUrl", exception.Message);
    }

    [Theory]
    [InlineData("unknown", "value", "unknown field")]
    [InlineData("apiKey", "value", "secret field")]
    [InlineData("baseUrl", "relative", "invalid URL")]
    public void Constructor_RejectsInvalidPresets(string key, string value, string expectedMessage)
    {
        var provider = CreateCustomProvider();
        provider.Presets.Add(new AiProviderPresetDefinition
        {
            Name = "Broken",
            Values = new Dictionary<string, string> { [key] = value }
        });

        var exception = Assert.Throws<InvalidOperationException>(() => new AiProviderCatalog(Options.Create(
            new AiProviderCatalogOptions { DefaultProvider = "custom", Providers = [provider] })));

        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void ShippedCatalog_IsValidAndOffersPresetsForTheCustomEndpoint()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Api", "ai-providers.json")))
            directory = directory.Parent;
        Assert.NotNull(directory);

        var options = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(directory.FullName, "Api", "ai-providers.json"))
            .Build()
            .GetSection("AiProviders")
            .Get<AiProviderCatalogOptions>()!;

        var catalog = new AiProviderCatalog(Options.Create(options));

        var custom = catalog.GetProvider("OpenAICompatible");
        Assert.Null(custom.Endpoint);
        Assert.False(custom.Fields.Single(field => field.Key == "apiKey").Required);
        Assert.Contains(custom.Presets, preset => preset.Name == "Ollama (local)");
    }

    private static AiProviderDefinition CreateCustomProvider() => new()
    {
        Id = "custom",
        Name = "Custom",
        Adapter = "openai-compatible",
        Fields =
        [
            new AiProviderFieldDefinition { Key = "baseUrl", Label = "Base URL", Type = "url", Required = true },
            new AiProviderFieldDefinition { Key = "apiKey", Label = "API key", Type = "secret" },
            new AiProviderFieldDefinition { Key = "model", Label = "Model", Required = true }
        ],
        Presets =
        [
            new AiProviderPresetDefinition
            {
                Name = "Local",
                Values = new Dictionary<string, string>
                {
                    ["baseUrl"] = "http://localhost:11434/v1",
                    ["model"] = "llama3.2"
                }
            }
        ]
    };
}
