import { useRetryJobMutation } from "api/jobs";
import { toast } from "components/ui/toast";
import { useTranslation } from "react-i18next";

/** Queues a failed job again. Runs the command against its target once more, so it is never automatic. */
const RetryJobButton = ({ jobId }: { jobId: number }) => {
    const { t } = useTranslation();
    const retryJobMutation = useRetryJobMutation();

    const retry = () =>
        retryJobMutation.mutate(jobId, {
            onSuccess: () => toast.success(t("The job was queued again.")),
            onError: (error) => toast.error(error.message),
        });

    return (
        <button type="button" className="button is-small" onClick={retry} disabled={retryJobMutation.isPending}>
            {t("Retry")}
        </button>
    );
};

export default RetryJobButton;
