import { useScanRunQuery } from "api/scans";
import { isScanRunActive } from "api/requests/scans";
import ScanRunWorkflow from "components/scans/ScanRunWorkflow";
import ScanStatusTag from "components/scans/ScanStatusTag";
import RelativeDateFormatter from "components/ui/RelativeDateFormatter";
import Skeleton from "components/ui/Skeleton";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";
import { ScansUrls } from "AppUrls";

const ScanRunDetailsPage = () => {
    const { t } = useTranslation();
    const { runId } = useParams();
    const { data: run, isLoading, isError } = useScanRunQuery(runId!);

    if (isLoading) {
        return (
            <div>
                <PageTitleHeader title={t("Scan")} />
                <Skeleton height="8rem" />
            </div>
        );
    }

    if (isError || !run) {
        return (
            <div>
                <PageTitleHeader title={t("Scan")} />
                <div className="notification is-danger is-light">{t("The scan could not be loaded.")}</div>
            </div>
        );
    }

    const toolsDone = run.tasks.filter((task) => task.status === "succeeded" || task.status === "failed").length;
    const toolsFailed = run.tasks.filter((task) => task.status === "failed").length;

    return (
        <div>
            <PageTitleHeader title={run.target} subHeader={t("Scan")} />

            <div className="is-flex is-flex-wrap-wrap is-align-items-center mb-4" style={{ gap: "0.75rem" }}>
                <ScanStatusTag status={run.status} />
                <span>{run.objective}</span>
                {run.createdAt && (
                    <span className="has-text-grey">
                        <RelativeDateFormatter date={run.createdAt} />
                    </span>
                )}
            </div>

            <nav className="level box">
                <div className="level-item has-text-centered">
                    <div>
                        <p className="heading">{t("Tools finished")}</p>
                        <p className="title is-5">
                            {toolsDone} / {run.tasks.length}
                        </p>
                    </div>
                </div>
                <div className="level-item has-text-centered">
                    <div>
                        <p className="heading">{t("Tools failed")}</p>
                        <p className={`title is-5 ${toolsFailed > 0 ? "has-text-danger" : ""}`}>{toolsFailed}</p>
                    </div>
                </div>
                <div className="level-item has-text-centered">
                    <div>
                        <p className="heading">{t("New assets")}</p>
                        <p className="title is-5">{run.assetsFound ?? "–"}</p>
                    </div>
                </div>
                <div className="level-item has-text-centered">
                    <div>
                        <p className="heading">{t("New findings")}</p>
                        <p className="title is-5">{run.findingsFound ?? "–"}</p>
                    </div>
                </div>
            </nav>

            {isScanRunActive(run) && (
                <p className="has-text-grey mb-3">{t("This scan keeps running if you leave this page. Come back any time from Scan history.")}</p>
            )}

            <ScanRunWorkflow run={run} />

            {run.strategy && (
                <div className="notification is-info is-light mt-5">
                    <strong>{t("Strategy")}: </strong>
                    {run.strategy}
                </div>
            )}

            <p className="mt-4">
                <Link to={ScansUrls.Runs}>{t("Back to scan history")}</Link>
            </p>
        </div>
    );
};

export default ScanRunDetailsPage;
