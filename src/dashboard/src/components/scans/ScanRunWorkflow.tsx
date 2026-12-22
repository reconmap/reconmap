import type { ScanRun, ScanRunTask, ScanStageStatus } from "api/requests/scans";
import { ReportsUrls } from "AppUrls";
import RetryJobButton from "components/jobs/RetryJobButton";
import { Fragment, type ReactNode, useCallback, useLayoutEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { formatDuration } from "utilities/duration";
import styles from "./ScanRunWorkflow.module.css";

type NodeStatus = ScanStageStatus;

interface Edge {
    from: string;
    to: string;
    status: "waiting" | "flowing" | "done" | "dead";
}

interface EdgePath extends Edge {
    d: string;
}

const STATUS_ICONS: Record<NodeStatus, string> = {
    pending: "fa-regular fa-circle",
    queued: "fa-regular fa-clock",
    running: "fa-solid fa-circle-notch fa-spin",
    succeeded: "fa-solid fa-circle-check",
    failed: "fa-solid fa-circle-xmark",
    skipped: "fa-solid fa-circle-minus",
};

const isDone = (status: NodeStatus) => status === "succeeded" || status === "failed" || status === "skipped";

/** Tool statuses never include "pending" or "skipped", so they map directly onto stage statuses. */
const toolStatus = (task: ScanRunTask): NodeStatus => task.status;

const edgeStatus = (from: NodeStatus, to: NodeStatus): Edge["status"] => {
    if (from === "failed" || from === "skipped" || to === "skipped") return "dead";
    if (isDone(to)) return "done";
    if (from === "succeeded" && (to === "running" || to === "queued")) return "flowing";
    return "waiting";
};

const StatusBadge = ({ status }: { status: NodeStatus }) => {
    const { t } = useTranslation();
    const labels: Record<NodeStatus, string> = {
        pending: t("Waiting"),
        queued: t("Queued"),
        running: t("Working"),
        succeeded: t("Done"),
        failed: t("Failed"),
        skipped: t("Skipped"),
    };

    return (
        <span className={`${styles.badge} ${styles[status]}`}>
            <i className={STATUS_ICONS[status]} aria-hidden="true" /> {labels[status]}
        </span>
    );
};

interface NodeProps {
    id: string;
    status: NodeStatus;
    icon: string;
    title: string;
    children?: ReactNode;
    className?: string;
}

const WorkflowNode = ({ id, status, icon, title, children, className = "" }: NodeProps) => (
    <div className={`${styles.node} ${styles[status]} ${className}`} data-node-id={id} data-status={status}>
        <div className={styles.nodeHeader}>
            <span className={styles.nodeIcon}>
                <i className={icon} aria-hidden="true" />
            </span>
            <strong className={styles.nodeTitle} title={title}>
                {title}
            </strong>
            <StatusBadge status={status} />
        </div>
        {children && <div className={styles.nodeBody}>{children}</div>}
    </div>
);

const Counts = ({ assets, findings }: { assets?: number; findings?: number }) => {
    const { t } = useTranslation();
    return (
        <div className={styles.counts}>
            <span>
                <strong>{assets ?? 0}</strong> {t("new assets")}
            </span>
            <span>
                <strong>{findings ?? 0}</strong> {t("new findings")}
            </span>
        </div>
    );
};

/** Draws a smooth curve from the right edge of one node to the left edge of another. */
const curve = (from: DOMRect, to: DOMRect, origin: DOMRect): string => {
    const x1 = from.right - origin.left;
    const y1 = from.top + from.height / 2 - origin.top;
    const x2 = to.left - origin.left;
    const y2 = to.top + to.height / 2 - origin.top;
    const dx = Math.max(24, (x2 - x1) / 2);
    return `M ${x1} ${y1} C ${x1 + dx} ${y1}, ${x2 - dx} ${y2}, ${x2} ${y2}`;
};

const useEdgePaths = (edges: Edge[]) => {
    const containerRef = useRef<HTMLDivElement>(null);
    const [paths, setPaths] = useState<EdgePath[]>([]);
    const edgesKey = JSON.stringify(edges);

    const measure = useCallback(() => {
        const container = containerRef.current;
        if (!container) return;
        const origin = container.getBoundingClientRect();
        const rectOf = (id: string) => container.querySelector(`[data-node-id="${id}"]`)?.getBoundingClientRect();

        const next: EdgePath[] = [];
        for (const edge of JSON.parse(edgesKey) as Edge[]) {
            const from = rectOf(edge.from);
            const to = rectOf(edge.to);
            // Stacked (narrow) layouts put nodes under each other: no edge can be drawn sideways.
            if (!from || !to || to.left < from.right) continue;
            next.push({ ...edge, d: curve(from, to, origin) });
        }
        setPaths(next);
    }, [edgesKey]);

    useLayoutEffect(() => {
        measure();
        const container = containerRef.current;
        if (!container || typeof ResizeObserver === "undefined") return;
        const observer = new ResizeObserver(measure);
        observer.observe(container);
        return () => observer.disconnect();
    }, [measure]);

    return { containerRef, paths };
};

const ScanRunWorkflow = ({ run }: { run: ScanRun }) => {
    const { t } = useTranslation();

    const aggregateStatus: NodeStatus = run.aggregateStatus ?? "pending";
    const reportStatus: NodeStatus = run.reportStatus ?? "pending";

    const edges: Edge[] = [
        ...run.tasks.flatMap((task) => {
            const parse = task.parseStatus ?? "pending";
            return [
                { from: `tool-${task.id}`, to: `parse-${task.id}`, status: edgeStatus(toolStatus(task), parse) },
                { from: `parse-${task.id}`, to: "aggregate", status: edgeStatus(parse, aggregateStatus) },
            ];
        }),
        { from: "aggregate", to: "report", status: edgeStatus(aggregateStatus, reportStatus) },
    ];
    const { containerRef, paths } = useEdgePaths(edges);

    const rows = Math.max(run.tasks.length, 1);

    return (
        <div className={styles.workflow}>
            <div className={styles.stageHeaders} aria-hidden="true">
                <span>{t("Run tools")}</span>
                <span>{t("Parse results")}</span>
                <span>{t("Aggregate")}</span>
                <span>{t("Report")}</span>
            </div>

            <div ref={containerRef} className={styles.graph} style={{ gridTemplateRows: `repeat(${rows}, auto)` }}>
                <svg className={styles.edges} aria-hidden="true">
                    {paths.map((path) => (
                        <path key={`${path.from}-${path.to}`} d={path.d} className={`${styles.edge} ${styles[`edge-${path.status}`]}`} />
                    ))}
                </svg>

                {run.tasks.map((task, index) => {
                    const duration = formatDuration(task.startedAt, task.finishedAt);
                    const parseStatus = task.parseStatus ?? "pending";
                    const row = { gridRow: index + 1 };
                    return (
                        <Fragment key={task.id}>
                            <div className={`${styles.cell} ${styles.toolCell}`} style={row}>
                                <WorkflowNode
                                    id={`tool-${task.id}`}
                                    status={toolStatus(task)}
                                    icon="fa-solid fa-terminal"
                                    title={task.commandName}
                                >
                                    <code className={styles.command} title={`${task.executablePath ?? ""} ${task.arguments ?? ""}`.trim()}>
                                        {`${task.executablePath ?? ""} ${task.arguments ?? ""}`.trim()}
                                    </code>
                                    <div className={styles.meta}>
                                        {duration && (
                                            <span>
                                                <i className="fa-regular fa-clock" aria-hidden="true" /> {duration}
                                            </span>
                                        )}
                                        {task.runnerName && (
                                            <span title={t("Runner")}>
                                                <i className="fa-solid fa-server" aria-hidden="true" /> {task.runnerName}
                                            </span>
                                        )}
                                        {task.argumentsAdapted && (
                                            <span className="tag is-warning is-light" title={t("The AI adapted the arguments of the catalog example for this target")}>
                                                {t("Adapted by AI")}
                                            </span>
                                        )}
                                    </div>
                                    {task.rationale && <p className={styles.rationale}>{task.rationale}</p>}
                                    {task.error && <p className={styles.error}>{task.error}</p>}
                                    {task.status === "failed" && task.jobId && <RetryJobButton jobId={task.jobId} />}
                                </WorkflowNode>
                            </div>
                            <div className={`${styles.cell} ${styles.parseCell}`} style={row}>
                                <WorkflowNode
                                    id={`parse-${task.id}`}
                                    status={parseStatus}
                                    icon="fa-solid fa-code"
                                    title={t("Parse {{tool}} output", { tool: task.commandName })}
                                >
                                    {parseStatus === "succeeded" && <Counts assets={task.assetsFound} findings={task.findingsFound} />}
                                    {parseStatus === "skipped" && (
                                        <p className={styles.muted}>{task.status === "failed" ? t("The tool failed.") : t("The tool produced no output to parse.")}</p>
                                    )}
                                    {task.parseError && <p className={styles.error}>{task.parseError}</p>}
                                </WorkflowNode>
                            </div>
                        </Fragment>
                    );
                })}

                <div className={`${styles.cell} ${styles.aggregateCell}`} style={{ gridRow: `1 / span ${rows}` }}>
                    <WorkflowNode id="aggregate" status={aggregateStatus} icon="fa-solid fa-layer-group" title={t("Aggregate")}>
                        {aggregateStatus === "succeeded" ? (
                            <Counts assets={run.assetsFound} findings={run.findingsFound} />
                        ) : aggregateStatus === "skipped" ? (
                            <p className={styles.muted}>{t("Nothing was parsed.")}</p>
                        ) : (
                            <p className={styles.muted}>{t("Totals what every parser found.")}</p>
                        )}
                    </WorkflowNode>
                </div>

                <div className={`${styles.cell} ${styles.reportCell}`} style={{ gridRow: `1 / span ${rows}` }}>
                    <WorkflowNode id="report" status={reportStatus} icon="fa-solid fa-file-lines" title={t("Report")}>
                        {reportStatus === "succeeded" ? (
                            <Link to={ReportsUrls.List}>
                                <i className="fa-solid fa-download" aria-hidden="true" /> {t("Open reports")}
                            </Link>
                        ) : run.reportError ? (
                            <p className={reportStatus === "failed" ? styles.error : styles.muted}>{run.reportError}</p>
                        ) : (
                            <p className={styles.muted}>{t("Generated from the default template.")}</p>
                        )}
                    </WorkflowNode>
                </div>
            </div>
        </div>
    );
};

export default ScanRunWorkflow;
