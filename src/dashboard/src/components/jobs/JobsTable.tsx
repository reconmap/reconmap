import { useCancelJobMutation, useJobsQuery } from "api/jobs";
import type { Job } from "api/requests/jobs";
import { ScansUrls } from "AppUrls";
import ScanStatusTag from "components/scans/ScanStatusTag";
import RelativeDateFormatter from "components/ui/RelativeDateFormatter";
import NativeTable from "components/ui/tables/NativeTable";
import { toast } from "components/ui/toast";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { formatDuration } from "utilities/duration";
import RetryJobButton from "./RetryJobButton";

interface JobsTableProps {
    runnerId?: number | string;
    status?: Job["status"];
    emptyMessage: string;
}

const JobsTable = ({ runnerId, status, emptyMessage }: JobsTableProps) => {
    const { t } = useTranslation();
    const { data: jobs, isError } = useJobsQuery({ runnerId, status });
    const cancelJobMutation = useCancelJobMutation();

    if (isError && !jobs) {
        return <div className="notification is-danger is-light">{t("The jobs could not be loaded.")}</div>;
    }

    const cancel = (job: Job) =>
        cancelJobMutation.mutate(job.id, {
            onSuccess: () => toast.success(t("The job was cancelled.")),
            onError: (error) => toast.error(error.message),
        });

    const columns = [
        { header: t("Status"), cell: (job: Job) => <ScanStatusTag status={job.status} /> },
        {
            header: t("Command"),
            cell: (job: Job) => (
                <>
                    <strong>{job.commandName ?? job.commandId}</strong>
                    <br />
                    <code style={{ overflowWrap: "anywhere" }}>{job.commandLine}</code>
                    {job.error && <p className="has-text-danger">{job.error}</p>}
                </>
            ),
        },
        { header: t("Project"), cell: (job: Job) => job.projectName ?? "-" },
        {
            header: t("Scan"),
            cell: (job: Job) => (job.scanRunId ? <Link to={`${ScansUrls.Runs}/${job.scanRunId}`}>#{job.scanRunId}</Link> : "-"),
        },
        {
            header: t("Started"),
            cell: (job: Job) => (job.startedAt ? <RelativeDateFormatter date={job.startedAt} /> : "-"),
        },
        { header: t("Duration"), cell: (job: Job) => formatDuration(job.startedAt, job.finishedAt) ?? "-" },
        {
            header: "",
            cell: (job: Job) => (
                <>
                    {job.canRetry && <RetryJobButton jobId={job.id} />}
                    {job.status === "queued" && (
                        <button type="button" className="button is-small" onClick={() => cancel(job)} disabled={cancelJobMutation.isPending}>
                            {t("Cancel")}
                        </button>
                    )}
                </>
            ),
        },
    ];

    return <NativeTable columns={columns} rows={jobs} rowId={(job) => job.id} emptyRowsMessage={emptyMessage} />;
};

export default JobsTable;
