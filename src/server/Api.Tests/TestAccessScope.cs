using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Security;

/// <summary>An <see cref="IRequestAccessScope"/> for controller tests: the caller is a member of the given projects only.</summary>
public sealed class TestAccessScope(int userId = 1, bool isPrivileged = false, params Guid[] memberProjectIds) : IRequestAccessScope
{
    public bool IsPrivileged => isPrivileged;
    public bool CanAccessVault => isPrivileged;
    public int UserId => userId;

    public Task<IReadOnlyList<Guid>> MemberProjectIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(memberProjectIds);

    public Task<bool> CanAccessProjectAsync(Guid? projectId, CancellationToken cancellationToken = default) =>
        Task.FromResult(isPrivileged || (projectId.HasValue && memberProjectIds.Contains(projectId.Value)));

    public Task<bool> CanAccessSecretAsync(Secret secret, CancellationToken cancellationToken = default) =>
        Task.FromResult(isPrivileged);

    public Task<bool> CanAccessParentAsync(string parentType, Guid parentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(isPrivileged);
}
