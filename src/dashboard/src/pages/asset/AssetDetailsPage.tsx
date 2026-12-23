import { useConfirm } from "components/ui/useConfirm";
import { useAssetQuery, useAssetsQuery, useDeleteAssetMutation } from "api/assets";
import { useFindingsQuery } from "api/findings";
import { useProjectQuery } from "api/projects";
import AssetBadge from "components/asset/AssetBadge";
import AssetScopeBadge from "components/asset/AssetScopeBadge";
import AssetScopeDialog from "components/asset/AssetScopeDialog";
import NativeButton from "components/forms/NativeButton";
import { assetPath } from "models/assetTree";
import RestrictedComponent from "components/logic/RestrictedComponent";
import TimestampsSection from "components/ui/TimestampsSection";
import FindingTableModel from "components/findings/FindingTableModel";
import { useMemo, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { tableQueryParams } from "utilities/tableQueryParams";
import Badge from "components/badges/Badge";
import PageSkeleton from "components/ui/PageSkeleton";
import Breadcrumb from "components/ui/Breadcrumb";
import DeleteButton from "components/ui/buttons/DeleteButton";
import PageTitleHeader from "components/ui/PageTitleHeader";
import FindingsTable from "components/findings/FindingsTable";
import { useTranslation } from "react-i18next";

const AssetDetailsPage = () => {
    const [t] = useTranslation();
    const { confirm, confirmDialog } = useConfirm();
    const [isScopeDialogOpen, setScopeDialogOpen] = useState(false);
    const navigate = useNavigate();
    const { assetId } = useParams() as any;
    const { data: asset } = useAssetQuery(assetId);
    const deleteAssetMutation = useDeleteAssetMutation();
    const { data: projectAssets } = useAssetsQuery({ projectId: asset?.projectId });
    const allAssets: any[] = Array.isArray(projectAssets?.data) ? projectAssets.data : [];
    const ancestors = asset ? assetPath(allAssets, asset.id).slice(0, -1) : [];
    const children = asset ? allAssets.filter((candidate) => candidate.parentId === asset.id) : [];

    const attributes = useMemo(() => {
        try {
            return asset?.attributes ? Object.entries(JSON.parse(asset.attributes)) : [];
        } catch {
            return [];
        }
    }, [asset]);

    const { data: savedProject } = useProjectQuery(asset?.projectId);

    const [tableModel, setTableModel] = useState(new FindingTableModel());
    const { data: findings, refetch: refetchFindings } = useFindingsQuery(
        tableQueryParams(tableModel.sortBy, tableModel.filters, { assetId, isTemplate: false }),
    );

    const handleDelete = async () => {
        if (!(await confirm(t("Are you sure you want to delete this asset?")))) return;
        deleteAssetMutation
            .mutateAsync(assetId)
            .then((success) => {
                if (success) navigate("/projects");
            })
            .catch((err) => console.error(err));
    };

    if (!asset) return <PageSkeleton />;

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/projects">Projects</Link>
                    {savedProject && <Link to={`/projects/${savedProject.id}`}>{savedProject.name}</Link>}
                    {ancestors.map((ancestor) => (
                        <Link key={ancestor.id} to={`/assets/${ancestor.id}`}>
                            {ancestor.name}
                        </Link>
                    ))}
                    <span>{asset.name}</span>
                </Breadcrumb>
                <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                    {savedProject && !savedProject.archived && (
                        <NativeButton type="button" onClick={() => setScopeDialogOpen(true)}>
                            Change scope
                        </NativeButton>
                    )}
                    <DeleteButton onClick={handleDelete} />
                </RestrictedComponent>
            </div>
            <article>
                <div className="content">
                    <PageTitleHeader title={asset.name} subHeader={t("Asset")} />

                    <div className="grid grid-two">
                        <div>
                            <h4>Type</h4>
                            <Badge color={asset.type === "hostname" ? "green" : "blue"}>{asset.type ?? "-"}</Badge>
                            <h4>Scope</h4>
                            <AssetScopeBadge path={[...ancestors, asset]} />
                            {asset.scopeNote && <p>{asset.scopeNote}</p>}
                            {asset.source && (
                                <>
                                    <h4>Discovered by</h4>
                                    <p>{asset.source}</p>
                                </>
                            )}
                            <h4>Last seen</h4>
                            <p>{new Date(asset.lastSeenAt).toLocaleString()}</p>
                        </div>

                        <div>
                            <TimestampsSection entity={asset} />
                        </div>
                    </div>

                    {attributes.length > 0 && (
                        <>
                            <h4>Attributes</h4>
                            <dl>
                                {attributes.map(([key, value]) => (
                                    <div key={key}>
                                        <dt>{key}</dt>
                                        <dd>{typeof value === "string" ? value : JSON.stringify(value)}</dd>
                                    </div>
                                ))}
                            </dl>
                        </>
                    )}

                    {children.length > 0 && (
                        <>
                            <h4>Nested assets</h4>
                            <ul>
                                {children.map((child) => (
                                    <li key={child.id}>
                                        <Link to={`/assets/${child.id}`}>
                                            <AssetBadge name={child.name} type={child.type ?? null} />
                                        </Link>
                                    </li>
                                ))}
                            </ul>
                        </>
                    )}

                    <h4>Findings</h4>
                    <FindingsTable
                        tableModel={{ ...tableModel, findings: findings?.data ?? null }}
                        tableModelSetter={setTableModel}
                        reloadCallback={() => refetchFindings()}
                        showProjectColumn={false}
                        showSelection={false}
                    />
                </div>
            </article>
            {isScopeDialogOpen && <AssetScopeDialog asset={asset} onClose={() => setScopeDialogOpen(false)} />}
            {confirmDialog}
        </div>
    );
};

export default AssetDetailsPage;
