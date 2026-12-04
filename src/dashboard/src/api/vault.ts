import { requestEntityPost, requestEntityPut } from "utilities/requests";
import { requestSecretDelete } from "./requests/vault";
import useInvalidatingMutation from "./useInvalidatingMutation";

// A project's secrets are cached under ["projects", projectId, "vault"].
const VAULT_QUERY_KEYS = [["projects"], ["vault"]];

const useCreateSecretMutation = () =>
    useInvalidatingMutation(VAULT_QUERY_KEYS, (secret: Record<string, any>) => requestEntityPost("/secrets", secret));

const useUpdateSecretMutation = () =>
    useInvalidatingMutation(VAULT_QUERY_KEYS, ({ secretId, secret }: { secretId: number; secret: any }) =>
        requestEntityPut(`/secrets/${secretId}`, secret),
    );

const useDeleteSecretMutation = () =>
    useInvalidatingMutation(VAULT_QUERY_KEYS, (secretId: number) => requestSecretDelete(secretId));

/** Not cached: the decrypted secret only lives in the component that asked for it. */
const useDecryptSecretMutation = () =>
    useInvalidatingMutation<{ secretId: number; password: string }>([], ({ secretId, password }) =>
        requestEntityPost(`/secrets/${secretId}/decrypt`, { password }),
    );

export { useCreateSecretMutation, useDecryptSecretMutation, useDeleteSecretMutation, useUpdateSecretMutation };
