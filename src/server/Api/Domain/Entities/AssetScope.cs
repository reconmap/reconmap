namespace Reconmap.Api.Domain.Entities;

/// <summary>Whether an asset may be tested.</summary>
public static class AssetScope
{
    public const string InScope = "in_scope";
    public const string OutOfScope = "out_of_scope";

    /// <summary>Nobody decided yet. The asset follows its closest ancestor that has a decision, if any.</summary>
    public const string PendingReview = "pending_review";

    public static readonly string[] All = [InScope, OutOfScope, PendingReview];
}
