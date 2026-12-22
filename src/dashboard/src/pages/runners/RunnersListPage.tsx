import { useDeleteRunnerMutation, useRunnersQuery } from "api/runners";
import { useJobsQuery } from "api/jobs";
import NativeButton from "components/forms/NativeButton";
import NativeButtonGroup from "components/forms/NativeButtonGroup";
import JobsTable from "components/jobs/JobsTable";
import RunnerModalDialog from "components/runners/RunnerModalDialog";
import Breadcrumb from "components/ui/Breadcrumb";
import CreateButton from "components/ui/buttons/CreateButton";
import DeleteButton from "components/ui/buttons/DeleteButton";
import PageTitleHeader from "components/ui/PageTitleHeader";
import NativeTable from "components/ui/tables/NativeTable";
import { toast } from "components/ui/toast";
import { useConfirm } from "components/ui/useConfirm";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";

const pingedRecently = (lastPingAt) => {
    if (!lastPingAt) return false;
    const lastPingDate = new Date(lastPingAt);
    const now = new Date();
    const diffMinutes = (now.getTime() - lastPingDate.getTime()) / 1000 / 60;
    return diffMinutes < 5; // Consider online if pinged within the last 5 minutes
}

const RunnersListPage = () => {
    const [t] = useTranslation();
    const [isRunnerDialogOpen, setIsRunnerDialogOpen] = useState(false);
    const { confirm, confirmDialog } = useConfirm();
    const { data: runners, isLoading, isFetching, refetch } = useRunnersQuery();
    const { data: runningJobs } = useJobsQuery({ status: "running", limit: 100 });
    const deleteRunnerMutation = useDeleteRunnerMutation();

    const columns = [
        {
            header: "Status",
            cell: (runner) => <>
                {pingedRecently(runner.lastPingAt) ? (<span className="tag is-success">Online</span>) : (
                    <span className="tag is-warning">Offline</span>
                )}
            </>
        },
        {
            header: "Enabled",
            cell: (runner) => (runner.active ? <>True</> : <>False</>),
            enabled: false
        },
        {
            header: "Client ID",
            cell: (runner) => (
                <>
                    <Link to={`/runners/${runner.id}`}>{runner.clientId}</Link>
                </>
            ),
        },
        {
            header: "Name",
            cell: (runner) => (
                <>
                    <Link to={`/runners/${runner.id}`}>{runner.name}</Link>
                </>
            ),
        },
        {
            header: "Current jobs",
            cell: (runner) => {
                const jobs = runningJobs?.filter((job) => job.runnerId === runner.id) ?? [];
                return jobs.length === 0 ? "-" : jobs.map((job) => job.commandName ?? job.commandLine).join(", ");
            },
        },
        {
            header: "Hostname",
            property: "hostname",
        },
        {
            header: "OS",
            property: "os",
        },
        {
            header: "Arch",
            property: "arch",
        },
        {
            header: "CPU",
            property: "cpu",
        },
        {
            header: "Mem",
            property: "memory",
        },
        {
            header: "IP",
            property: "ip",
        },
        {
            header: "Listen address",
            property: "listenAddr",
        },
        {
            header: "Last boot at",
            property: "lastBootAt",
        },
        {
            header: "Last ping at",
            property: "lastPingAt",
        },
        {
            header: "",
            cell: (runner) => (
                <>
                    <DeleteButton display="icon" onClick={async () => {
                        if (await confirm("Are you sure you want to delete this runner?")) {
                            deleteRunnerMutation.mutate(runner.id, {
                                onSuccess: () => toast.success("Runner deleted successfully"),
                                onError: () => toast.error("Failed to delete runner"),
                            });
                        }
                    }} />
                </>
            ),
        }
    ];

    return <>
        <div className="heading">
            <Breadcrumb />
            <NativeButtonGroup>
                <NativeButton onClick={() => refetch()} disabled={isFetching}>Refresh</NativeButton>
                <CreateButton onClick={() => setIsRunnerDialogOpen(true)}>New runner&hellip;</CreateButton>
            </NativeButtonGroup>
        </div>
        <PageTitleHeader title={t("Runners")} />

        <NativeTable columns={columns} rows={isLoading ? null : runners} rowId={(runner) => runner.id}></NativeTable>

        <h2 className="title is-4 mt-5">{t("Jobs")}</h2>
        <JobsTable emptyMessage={t("No jobs yet.")} />
        <RunnerModalDialog isOpen={isRunnerDialogOpen} onClose={() => setIsRunnerDialogOpen(false)} />
        {confirmDialog}
    </>
}

export default RunnersListPage;
