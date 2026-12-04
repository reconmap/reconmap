import { useCreateOrganisationMutation } from "api/clients";
import ClientForm from "components/clients/ClientForm";
import Breadcrumb from "components/ui/Breadcrumb";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import Client from "models/Client";
import { useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Link, useNavigate } from "react-router";
import { ClientsUrls } from "AppUrls";

const ClientCreatePage = () => {
    const [t] = useTranslation();

    const navigate = useNavigate();
    const [newClient, setNewClient] = useState(Client);
    const createOrganisationMutation = useCreateOrganisationMutation();

    const onFormSubmit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        createOrganisationMutation.mutate(new FormData(event.currentTarget), {
            onSuccess: () => {
                toast.success(`The client "${newClient.name}" has been added.`);
                navigate(ClientsUrls.List);
            },
            onError: () =>
                toast.error("The client could not be saved. Review the form data or check the application logs."),
        });
    };

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <Link to={ClientsUrls.List}>{t("Organisations")}</Link>
                </Breadcrumb>
            </div>

            <PageTitleHeader title={t("New organisation")} />

            <ClientForm onFormSubmit={onFormSubmit} client={newClient} clientSetter={setNewClient} />
        </div>
    );
};

export default ClientCreatePage;
