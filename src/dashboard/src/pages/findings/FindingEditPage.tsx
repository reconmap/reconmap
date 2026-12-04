import { useFindingQuery, useUpdateFindingMutation } from "api/findings";
import { Link, useNavigate, useParams } from "react-router";
import Breadcrumb from "components/ui/Breadcrumb";
import Loading from "components/ui/Loading";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import FindingForm from "components/findings/FindingForm";
import { useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";

const FindingEditPage = () => {
    const [t] = useTranslation();
    const { findingId } = useParams() as any;

    const navigate = useNavigate();
    const updateFindingMutation = useUpdateFindingMutation();

    const { data: serverFinding } = useFindingQuery(findingId);
    const [findingEdits, setClientFinding] = useState<any>(null);
    const clientFinding = findingEdits ?? serverFinding;

    const onFormSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        updateFindingMutation.mutate(
            { findingId, finding: clientFinding },
            {
                onSuccess: () => {
                    toast.success(`The finding "${clientFinding.summary}" has been updated.`);

                    if (clientFinding.is_template) {
                        navigate(`/findings/templates/${findingId}`);
                    } else {
                        navigate(`/findings/${findingId}`);
                    }
                },
                onError: (err) => toast.error(err),
            },
        );
    };

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/findings">Findings</Link>
                </Breadcrumb>
            </div>
            <PageTitleHeader title={t("Edit finding")} />
            {!clientFinding ? (
                <Loading />
            ) : (
                <FindingForm
                    finding={clientFinding}
                    findingSetter={setClientFinding}
                    onFormSubmit={onFormSubmit}
                />
            )}
        </div>
    );
};

export default FindingEditPage;
