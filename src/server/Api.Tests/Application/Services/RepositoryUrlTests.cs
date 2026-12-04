using Reconmap.Api.Application.Services;

namespace tests.Application.Services;

public class RepositoryUrlTests
{
    [Theory]
    [InlineData("https://github.com/acme/app.git")]
    [InlineData("https://gitlab.example.com/group/sub/app")]
    [InlineData("git@github.com:acme/app.git")]
    [InlineData("ssh://git@bitbucket.org/acme/app.git")]
    public void Validate_AcceptsCloneUrls(string url) => Assert.Null(RepositoryUrl.Validate(url));

    [Theory]
    [InlineData("https://token@github.com/acme/app.git")]
    [InlineData("file:///etc")]
    [InlineData("ext::sh -c touch% /tmp/pwned")]
    [InlineData("--upload-pack=touch /tmp/x")]
    [InlineData("/srv/git/app.git")]
    public void Validate_RejectsUnsafeOrUnsupportedUrls(string url) => Assert.NotNull(RepositoryUrl.Validate(url));

    [Theory]
    [InlineData("https://github.com/acme/app.git", "github")]
    [InlineData("git@gitlab.com:acme/app.git", "gitlab")]
    [InlineData("https://bitbucket.org/acme/app.git", "bitbucket")]
    [InlineData("https://dev.azure.com/acme/p/_git/app", "azure")]
    [InlineData("https://git.example.com/app.git", "generic")]
    public void InferProvider_UsesTheHost(string url, string provider) => Assert.Equal(provider, RepositoryUrl.InferProvider(url));

    [Theory]
    [InlineData("git@github.com:acme/app.git", "github", "src/a.py", 4, "https://github.com/acme/app/blob/c0ffee1/src/a.py#L4")]
    [InlineData("https://gitlab.com/g/app.git", "gitlab", "./a.py", null, "https://gitlab.com/g/app/-/blob/c0ffee1/a.py")]
    [InlineData("https://github.com/acme/app", "github", ".github/workflows/ci.yml", 1, "https://github.com/acme/app/blob/c0ffee1/.github/workflows/ci.yml#L1")]
    public void FileLink_BuildsProviderLinks(string url, string provider, string file, int? line, string expected) =>
        Assert.Equal(expected, RepositoryUrl.FileLink(url, provider, "c0ffee1", file, line));

    [Theory]
    [InlineData("file:///tmp/reconmap-repo-1/a.py")]
    [InlineData("/tmp/reconmap-repo-1/a.py")]
    [InlineData("../outside.py")]
    public void FileLink_IgnoresPathsOutsideTheRepository(string file) =>
        Assert.Null(RepositoryUrl.FileLink("https://github.com/acme/app", "github", "c0ffee1", file, 1));

    [Fact]
    public void FileLink_NeedsACommitAndAKnownProvider()
    {
        Assert.Null(RepositoryUrl.FileLink("https://github.com/acme/app", "github", null, "a.py", 1));
        Assert.Null(RepositoryUrl.FileLink("https://git.example.com/app", "generic", "c0ffee1", "a.py", 1));
    }
}
