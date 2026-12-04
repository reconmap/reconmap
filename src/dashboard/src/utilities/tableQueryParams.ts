interface SortBy {
    column: string;
    order: string;
}

type Filters = Record<string, string | string[] | null | undefined>;

/**
 * Builds the query parameters of a list request from a table's sort order and filters.
 * Filters that are null or empty are left out; `extra` is added last and wins over both.
 */
const tableQueryParams = (
    sortBy: SortBy,
    filters: Filters,
    extra: Record<string, string | number | boolean> = {},
): Record<string, string> => {
    const params: Record<string, string> = {
        orderColumn: sortBy.column,
        orderDirection: sortBy.order,
    };
    Object.entries(filters).forEach(([key, value]) => {
        if (value === null || value === undefined || value.length === 0) return;
        params[key] = String(value);
    });
    Object.entries(extra).forEach(([key, value]) => {
        params[key] = String(value);
    });
    return params;
};

export { tableQueryParams };
