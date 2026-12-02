namespace Reconmap.Api.Infrastructure.Security;

/// <summary>
/// A request body that names the project it acts on, so <see cref="OpaActionFilter"/> can check membership
/// for routes that carry no project id.
/// </summary>
public interface IProjectScopedRequest
{
    Guid ProjectId { get; }
}
