import { useOrganisationQuery, useUpdateOrganisationMutation } from "api/clients";
import { Link, useNavigate, useParams } from "react-router";
import Breadcrumb from "components/ui/Breadcrumb";
import Loading from "components/ui/Loading";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import ClientForm from "components/clients/ClientForm";
import { useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";

const ClientEditPage = () => {
    const [t] = useTranslation();
    const navigate = useNavigate();
    const { clientId } = useParams() as any;

    const { data: serverClient } = useOrganisationQuery(clientId);
    const [clientEdits, setClientClient] = useState<any>(null);
    const clientClient = clientEdits ?? serverClient;
    const updateOrganisationMutation = useUpdateOrganisationMutation();

    const onFormSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        updateOrganisationMutation.mutate(
            { organisationId: clientId, organisation: clientClient },
            {
                onSuccess: () => {
                    toast.success(`The client "${clientClient.name}" has been updated.`);
                    navigate(`/organisations/${clientId}`);
                },
                onError: (err) => toast.error(err),
            },
        );
    };

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to="/clients">Clients</Link>
                </Breadcrumb>
            </div>

            <PageTitleHeader title={t("Edit organisation")} />

            {!clientClient ? (
                <Loading />
            ) : (
                <ClientForm
                    onFormSubmit={onFormSubmit}
                    client={clientClient}
                    clientSetter={setClientClient}
                />
            )}
        </div>
    );
};

export default ClientEditPage;
