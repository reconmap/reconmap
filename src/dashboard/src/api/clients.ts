import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { requestContactDelete } from "./requests/contacts";
import {
    requestOrganisation,
    requestOrganisationContactPost,
    requestOrganisationContacts,
    requestOrganisationDelete,
    requestOrganisationPost,
    requestOrganisationPut,
    requestOrganisations,
} from "./requests/organisations";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useOrganisationsQuery = (params: any) => {
    return useQuery({
        queryKey: ["organisations", params],
        queryFn: ({ signal }) => requestOrganisations(params, { signal }).then((res) => res.json()),
    });
};

const useOrganisationQuery = (clientId: number) => {
    return useQuery({
        queryKey: ["organisations", clientId],
        queryFn: ({ signal }) => requestOrganisation(clientId, { signal }).then((res) => res.json()),
    });
};

const useOrganisationContactsQuery = (clientId: number) => {
    return useQuery({
        queryKey: ["organisations", clientId, "contacts"],
        queryFn: ({ signal }) => requestOrganisationContacts(clientId, { signal }).then((res) => res.json()),
    });
};

const useDeleteOrganisationMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (organisationId: number) => requestOrganisationDelete(organisationId),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["organisations"] });
        },
    });
};

/** Takes the form itself, as FormData, because it carries the logo files. */
const useCreateOrganisationMutation = () =>
    useInvalidatingMutation([["organisations"]], (organisation: FormData) => requestOrganisationPost(organisation));

const useUpdateOrganisationMutation = () =>
    useInvalidatingMutation([["organisations"]], ({ organisationId, organisation }: { organisationId: number; organisation: any }) =>
        requestOrganisationPut(organisationId, organisation),
    );

const useAddOrganisationContactMutation = () =>
    useInvalidatingMutation([["organisations"]], ({ organisationId, contact }: { organisationId: number; contact: any }) =>
        requestOrganisationContactPost(organisationId, contact),
    );

const useDeleteOrganisationContactMutation = () =>
    useInvalidatingMutation([["organisations"]], ({ organisationId, contactId }: { organisationId: number; contactId: number }) =>
        requestContactDelete(organisationId, contactId),
    );

export {
    useAddOrganisationContactMutation,
    useCreateOrganisationMutation,
    useDeleteOrganisationContactMutation,
    useDeleteOrganisationMutation,
    useOrganisationContactsQuery,
    useOrganisationQuery,
    useOrganisationsQuery,
    useUpdateOrganisationMutation,
};
