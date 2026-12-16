using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Reconmap.Api.Controllers;
using Reconmap.Api.Infrastructure.OpenApi;

namespace Api.Tests.Infrastructure.OpenApi;

public class OperationConventionsTransformerTests
{
    [Theory]
    [InlineData("Projects", "GetMany", "GET", "api/projects", "List projects")]
    [InlineData("Projects", "GetOne", "GET", "api/projects/{id}", "Get project")]
    [InlineData("Projects", "CreateOne", "POST", "api/projects", "Create project")]
    [InlineData("Projects", "UpdateOne", "PUT", "api/projects/{id}", "Update project")]
    [InlineData("Projects", "PatchOne", "PATCH", "api/projects/{id}", "Partially update project")]
    [InlineData("Projects", "DeleteOne", "DELETE", "api/projects/{id}", "Delete project")]
    [InlineData("Notifications", "DeleteMany", "DELETE", "api/notifications", "Delete multiple notifications")]
    [InlineData("Attachments", "GetMany", "GET", "api/attachments", "List attachments")]
    [InlineData("AuditLog", "GetMany", "GET", "api/auditlog", "List audit log entries")]
    [InlineData("JiraIntegrations", "GetOne", "GET", "api/integrations/jira/{id}", "Get Jira integration")]
    public void BuildSummary_UsesControllerNounsOnTheControllerRoute(string controller, string actionName,
        string method, string path, string expected)
    {
        Assert.Equal(expected, Summary(controller, actionName, method, path));
    }

    [Theory]
    [InlineData("GetAll", "GET", "api/system/custom-fields", "List custom fields")]
    [InlineData("Create", "POST", "api/system/custom-fields", "Create custom field")]
    // The action is misnamed "Create" but is a DELETE: the HTTP method wins.
    [InlineData("Create", "DELETE", "api/system/custom-fields/{id}", "Delete custom field")]
    [InlineData("GetMailSettings", "GET", "api/system/mail-settings", "Get mail settings")]
    public void BuildSummary_UsesThePathOnSubResources(string actionName, string method, string path,
        string expected)
    {
        Assert.Equal(expected, Summary("System", actionName, method, path));
    }

    [Fact]
    public void BuildSummary_PrefersOverrides()
    {
        Assert.Equal("Open a session (log in)", Summary("Sessions", "GetSessions", "POST", "api/sessions"));
    }

    [Theory]
    [InlineData("GetCloneCredentials", "get clone credentials")]
    [InlineData("custom-fields", "custom fields")]
    [InlineData("GetAiSettings", "get ai settings")]
    public void Humanize_SplitsWords(string input, string expected)
    {
        Assert.Equal(expected, OperationConventionsTransformer.Humanize(input));
    }

    [Theory]
    [InlineData("categories", "category")]
    [InlineData("custom fields", "custom field")]
    [InlineData("access", "access")]
    [InlineData("data", "data")]
    public void Singularize_HandlesCommonEndings(string input, string expected)
    {
        Assert.Equal(expected, OperationConventionsTransformer.Singularize(input));
    }

    [Fact]
    public void EveryControllerHasATagWithADescription()
    {
        var controllers = typeof(ProjectsController).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(ControllerBase)) &&
                           type.Name.EndsWith("Controller"))
            .Select(type => type.Name[..^"Controller".Length])
            .Distinct()
            .ToList();

        Assert.NotEmpty(controllers);
        Assert.All(controllers, controller =>
        {
            var tag = ApiTagCatalog.Resolve(controller).Tag;
            Assert.True(ApiTagCatalog.TagDescriptions.ContainsKey(tag),
                $"Controller '{controller}' maps to tag '{tag}', which has no description in ApiTagCatalog.");
        });
    }

    private static string Summary(string controller, string actionName, string method, string path)
    {
        var controllerType = typeof(ProjectsController).Assembly.GetType($"Reconmap.Api.Controllers.{controller}Controller")
                             ?? throw new InvalidOperationException($"No controller named {controller}");
        var action = new ControllerActionDescriptor
        {
            ControllerName = controller,
            ActionName = actionName,
            ControllerTypeInfo = controllerType.GetTypeInfo()
        };
        return OperationConventionsTransformer.BuildSummary(action, ApiTagCatalog.Resolve(controller), method, path);
    }
}
