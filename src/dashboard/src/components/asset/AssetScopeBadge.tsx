import { AssetScopes, scopeDecider } from "models/assetScopes";

/** Shows the scope that applies to the last asset of `path`, which lists its ancestors from the root down. */
const AssetScopeBadge = ({ path }: { path: any[] }) => {
    const asset = path.at(-1);
    const decider = scopeDecider(path);
    const scope = AssetScopes.find(({ value }) => value === (decider?.scope ?? "pending_review"))!;
    const inherited = decider !== undefined && decider.id !== asset?.id;

    return (
        <span title={(decider ?? asset)?.scopeNote || undefined}>
            <span className={`tag ${scope.className}`}>{scope.label}</span>
            {inherited && <small> (from {decider.name})</small>}
        </span>
    );
};

export default AssetScopeBadge;
