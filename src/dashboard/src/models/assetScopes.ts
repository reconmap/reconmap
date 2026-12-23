export type AssetScope = "in_scope" | "out_of_scope" | "pending_review";

export const AssetScopes: { value: AssetScope; label: string; className: string }[] = [
    { value: "pending_review", label: "Pending review", className: "is-warning" },
    { value: "in_scope", label: "In scope", className: "is-success" },
    { value: "out_of_scope", label: "Out of scope", className: "is-danger" },
];

type ScopedAsset = { id: string; name: string; scope?: AssetScope; scopeNote?: string | null };

/**
 * The asset that decides the scope of the last asset of `path` (from the root down): itself,
 * or its closest ancestor with a decision when it is pending review.
 */
export const scopeDecider = <T extends ScopedAsset>(path: T[]): T | undefined =>
    path.findLast((asset) => asset.scope === "in_scope" || asset.scope === "out_of_scope");
