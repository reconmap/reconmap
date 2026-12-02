using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Reconmap.Api.Application.CommandParsers;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Xunit;

namespace tests.Application.CommandParsers;

public class SarifParserTests
{
    private class FakeAttachmentStorage : IAttachmentStorage
    {
        private readonly string _content;

        public FakeAttachmentStorage(string content)
        {
            _content = content;
        }

        public Task<Stream> GetFileStreamAsync(string fileName)
        {
            var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(_content));
            return Task.FromResult<Stream>(stream);
        }

        public Task SaveFileAsync(string fileName, Stream stream) => Task.CompletedTask;
        public Task DeleteFileAsync(string fileName) => Task.CompletedTask;
        public Task<string> GetFileHashAsync(string fileName) => Task.FromResult(string.Empty);
    }

    [Fact]
    public void Parse_InvalidJson_ReturnsEmptyResult()
    {
        var fakeStorage = new FakeAttachmentStorage("{ malformed json }");
        var parser = new SarifParser(fakeStorage);
        var job = new CommandProcessorJob { FilePath = "test.sarif" };

        var result = parser.Parse(job);

        Assert.Empty(result.findings);
        Assert.Empty(result.assets);
    }

    [Fact]
    public void Parse_ValidSarifWithOneFinding_ParsesCorrectly()
    {
        var sarifContent = @"{
          ""$schema"": ""https://schemastore.azurewebsites.net/schemas/json/sarif-2.1.0-rtm.5.json"",
          ""version"": ""2.1.0"",
          ""runs"": [
            {
              ""tool"": {
                ""driver"": {
                  ""name"": ""gosec"",
                  ""rules"": [
                    {
                      ""id"": ""G104"",
                      ""name"": ""AuditErrors"",
                      ""shortDescription"": {
                        ""text"": ""Errors unhandled""
                      },
                      ""fullDescription"": {
                        ""text"": ""Audit unhandled errors in Go code.""
                      },
                      ""helpUri"": ""https://securego.io/rule-details.html#G104""
                    }
                  ]
                }
              },
              ""results"": [
                {
                  ""ruleId"": ""G104"",
                  ""ruleIndex"": 0,
                  ""level"": ""error"",
                  ""message"": {
                    ""text"": ""Unhandled error detected.""
                  },
                  ""locations"": [
                    {
                      ""physicalLocation"": {
                        ""artifactLocation"": {
                          ""uri"": ""main.go""
                        },
                        ""region"": {
                          ""startLine"": 42
                        }
                      }
                    }
                  ]
                }
              ]
            }
          ]
        }";

        var fakeStorage = new FakeAttachmentStorage(sarifContent);
        var parser = new SarifParser(fakeStorage);
        var job = new CommandProcessorJob { FilePath = "test.sarif" };

        var result = parser.Parse(job);

        Assert.Single(result.findings);
        var finding = result.findings.First();
        Assert.Equal("Errors unhandled", finding.Summary);
        Assert.Equal("Audit unhandled errors in Go code.", finding.Description);
        Assert.Equal("https://securego.io/rule-details.html#G104", finding.ExternalRefs);
        Assert.Equal("Locations:\nmain.go:42", finding.ProofOfConcept);
        Assert.Equal("high", finding.Risk);
    }

    [Fact]
    public void Parse_SarifLevelMapping_MapsCorrectly()
    {
        var sarifContent = @"{
          ""version"": ""2.1.0"",
          ""runs"": [
            {
              ""tool"": {
                ""driver"": {
                  ""name"": ""test-tool""
                }
              },
              ""results"": [
                {
                  ""ruleId"": ""R1"",
                  ""level"": ""warning"",
                  ""message"": { ""text"": ""Warning message"" }
                },
                {
                  ""ruleId"": ""R2"",
                  ""level"": ""note"",
                  ""message"": { ""text"": ""Note message"" }
                },
                {
                  ""ruleId"": ""R3"",
                  ""level"": ""none"",
                  ""message"": { ""text"": ""None message"" }
                }
              ]
            }
          ]
        }";

        var fakeStorage = new FakeAttachmentStorage(sarifContent);
        var parser = new SarifParser(fakeStorage);
        var job = new CommandProcessorJob { FilePath = "test.sarif" };

        var result = parser.Parse(job);

        Assert.Equal(3, result.findings.Count);
        
        var r1 = result.findings.First(f => f.Summary == "Warning message");
        Assert.Equal("medium", r1.Risk);

        var r2 = result.findings.First(f => f.Summary == "Note message");
        Assert.Equal("low", r2.Risk);

        var r3 = result.findings.First(f => f.Summary == "None message");
        Assert.Equal("none", r3.Risk);
    }

    private const string GitleaksSarif = @"{
      ""$schema"": ""https://json.schemastore.org/sarif-2.1.0.json"",
      ""version"": ""2.1.0"",
      ""runs"": [{
        ""tool"": { ""driver"": {
          ""name"": ""gitleaks"",
          ""semanticVersion"": ""v8.21.0"",
          ""informationUri"": ""https://github.com/gitleaks/gitleaks"",
          ""rules"": [{ ""id"": ""aws-access-token"", ""shortDescription"": { ""text"": ""Identified a pattern that may indicate AWS credentials."" } }]
        } },
        ""results"": [{
          ""message"": { ""text"": ""aws-access-token has detected secret for file config/prod.env."" },
          ""ruleId"": ""aws-access-token"",
          ""locations"": [{ ""physicalLocation"": {
            ""artifactLocation"": { ""uri"": ""config/prod.env"" },
            ""region"": { ""startLine"": 3, ""startColumn"": 1, ""endLine"": 3, ""endColumn"": 30, ""snippet"": { ""text"": ""REDACTED"" } }
          } }],
          ""partialFingerprints"": { ""commitSha"": """", ""email"": """", ""author"": """", ""date"": """", ""commitMessage"": """" }
        }]
      }]
    }";

    [Fact]
    public void Parse_GitleaksReport_ProducesFindingWithLocation()
    {
        var parser = new SarifParser(new FakeAttachmentStorage(GitleaksSarif));

        var result = parser.Parse(new CommandProcessorJob { FilePath = "results.sarif" });

        var finding = Assert.Single(result.findings);
        Assert.Equal("Identified a pattern that may indicate AWS credentials.", finding.Summary);
        Assert.Equal("Locations:\nconfig/prod.env:3", finding.ProofOfConcept);
    }

    [Fact]
    public void Parse_RepositoryScan_LinksLocationsToTheScannedCommit()
    {
        var parser = new SarifParser(new FakeAttachmentStorage(GitleaksSarif));

        var result = parser.Parse(new CommandProcessorJob
        {
            FilePath = "results.sarif",
            RepositoryUrl = "https://github.com/acme/app.git",
            RepositoryProvider = "github",
            CommitSha = "abc1234"
        });

        var finding = Assert.Single(result.findings);
        Assert.Equal("Locations:\nconfig/prod.env:3 (https://github.com/acme/app/blob/abc1234/config/prod.env#L3)",
            finding.ProofOfConcept);
    }
}
