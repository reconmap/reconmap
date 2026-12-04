import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { UserInterface } from "models/User";
import {
    deleteUser,
    deleteUsers,
    enableMfaApi,
    getUser,
    getUsers,
    OwnerFields,
    requestUserActivity,
    requestUserPatch,
    resetPassword,
    updateUser,
} from "./requests/users";
import useInvalidatingMutation from "./useInvalidatingMutation";

const useUserQuery = (userId: number) => {
    return useQuery({
        queryKey: ["users", userId],
        queryFn: ({ signal }) => getUser(userId, { signal }).then((res) => res.json()),
    });
};

const useUserActivity = (userId: number) => {
    return useQuery({
        queryKey: ["user", userId, "activity"],
        queryFn: ({ signal }) => requestUserActivity(userId, { signal }).then((res) => res.json()),
    });
};

const useUsersQuery = () => {
    return useQuery({
        queryKey: ["users"],
        queryFn: ({ signal }) => getUsers({ signal }).then((res) => res.json()),
    });
};

const useUserUpdateMutation = (userId: number) => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: async ({ user, ownerFields }: { user: UserInterface; ownerFields?: OwnerFields }) => {
            const res = await updateUser(user, ownerFields);
            if (!res.ok) throw new Error(`Updating the user failed with status ${res.status}`);
            return res;
        },
        onSuccess: () => {
            // The API merges Keycloak data into responses, so refetch the user and any list showing it.
            queryClient.invalidateQueries({ queryKey: ["users", userId] });
            queryClient.invalidateQueries({ queryKey: ["users"] });
        },
    });
};

const useUserDeleteMutation = () => {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: (userId: number) => deleteUser(userId).then((res) => res.json()),
        onSettled: () => {
            queryClient.invalidateQueries({ queryKey: ["users"] });
        },
    });
};

const useUsersDeleteMutation = () =>
    useInvalidatingMutation([["users"]], (userIds: number[]) => deleteUsers(userIds));

const useUserPreferencesMutation = () =>
    useInvalidatingMutation([["users"]], ({ userId, preferences }: { userId: number; preferences: Record<string, unknown> }) =>
        requestUserPatch(userId, { preferences }),
    );

const useEnableMfaMutation = () => useInvalidatingMutation([["users"]], (userId: number) => enableMfaApi(userId));

const useResetPasswordMutation = () => useInvalidatingMutation([], (userId: number) => resetPassword(userId));

export {
    useEnableMfaMutation,
    useResetPasswordMutation,
    useUserActivity,
    useUserDeleteMutation,
    useUserPreferencesMutation,
    useUsersDeleteMutation,
    useUserQuery,
    useUsersQuery,
    useUserUpdateMutation,
};
