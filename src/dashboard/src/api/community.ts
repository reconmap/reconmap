import { useQuery } from "@tanstack/react-query";
import { requestDiscussions, requestReleases } from "./requests/community";

// GitHub allows 60 unauthenticated requests per hour and IP address, so avoid refetching.
const GITHUB_STALE_TIME = 60 * 60 * 1000;

export const useReleasesQuery = () => {
    return useQuery({
        queryKey: ["releases"],
        staleTime: GITHUB_STALE_TIME,
        gcTime: GITHUB_STALE_TIME,
        queryFn: ({ signal }) => requestReleases({ signal }).then((res) => res.json()),
    });
};

export const useDiscussionsQuery = () => {
    return useQuery({
        queryKey: ["discussions"],
        staleTime: GITHUB_STALE_TIME,
        gcTime: GITHUB_STALE_TIME,
        queryFn: ({ signal }) => requestDiscussions({ signal }).then((res) => res.json())
            .then(json => json.filter((d: any) => d.category.name === 'Announcements')
                .sort(
                    (a: any, b: any) =>
                        new Date(b.created_at).getTime() - new Date(a.created_at).getTime()
                )),
    });
};
