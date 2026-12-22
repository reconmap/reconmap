const requestGitHub = async (resource: string, init?: RequestInit) => {
    const resp = await fetch(`https://api.github.com/repos/reconmap/reconmap/${resource}`, init);
    // fetch only rejects on network failures; GitHub reports rate limiting as a 403 with an object body.
    if (!resp.ok) throw new Error(`Loading GitHub ${resource} failed with status ${resp.status}`);
    return resp;
};

export const requestReleases = (init?: RequestInit) => requestGitHub("releases", init);

export const requestDiscussions = (init?: RequestInit) => requestGitHub("discussions", init);
