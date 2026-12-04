import { useEffect, type Dispatch, type SetStateAction } from "react";

/**
 * Tells the search page whether `entity` has no matches, once its results have loaded.
 * `results` is undefined while loading, so nothing is reported until the answer is known.
 */
const useReportEmptyResults = (
    entity: string,
    results: unknown[] | undefined,
    setEmptyResults: Dispatch<SetStateAction<string[]>>,
) => {
    const isEmpty = results === undefined ? undefined : results.length === 0;

    useEffect(() => {
        if (isEmpty === undefined) return;
        setEmptyResults((emptyResults) =>
            isEmpty
                ? emptyResults.concat(entity)
                : emptyResults.filter((value) => value !== entity),
        );
    }, [entity, isEmpty, setEmptyResults]);
};

export default useReportEmptyResults;
