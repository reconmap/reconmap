import { describe, expect, it } from "vitest";
import { tableQueryParams } from "./tableQueryParams";

describe("tableQueryParams", () => {
    const sortBy = { column: "createdAt", order: "DESC" };

    it("sends the sort order", () => {
        expect(tableQueryParams(sortBy, {})).toEqual({ orderColumn: "createdAt", orderDirection: "DESC" });
    });

    it("leaves out filters that are null, undefined or empty", () => {
        const params = tableQueryParams(sortBy, { projectId: null, status: "", risk: undefined, priority: "high" });

        expect(params).toEqual({ orderColumn: "createdAt", orderDirection: "DESC", priority: "high" });
    });

    it("adds extra params as strings, over the filters", () => {
        const params = tableQueryParams(sortBy, { projectId: "from-filter" }, { projectId: "p1", isTemplate: false, page: 2 });

        expect(params).toMatchObject({ projectId: "p1", isTemplate: "false", page: "2" });
    });
});
