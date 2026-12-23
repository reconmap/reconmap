import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import AssetScopeBadge from "./AssetScopeBadge";
import AssetScopeDialog from "./AssetScopeDialog";

const mutate = vi.hoisted(() => vi.fn());
vi.mock("api/assets", () => ({ useUpdateAssetMutation: () => ({ mutate, isPending: false }) }));

const host = { id: "1", name: "10.0.0.5", scope: "out_of_scope", scopeNote: "Fragile" };
const port = { id: "2", name: "443/tcp", scope: "pending_review" };

describe("AssetScopeBadge", () => {
    it("inherits the scope of the closest ancestor with a decision", () => {
        render(<AssetScopeBadge path={[host, port]} />);
        expect(screen.getByText("Out of scope")).toBeInTheDocument();
        expect(screen.getByText("(from 10.0.0.5)")).toBeInTheDocument();
    });

    it("prefers the asset's own decision", () => {
        render(<AssetScopeBadge path={[host, { ...port, scope: "in_scope" }]} />);
        expect(screen.getByText("In scope")).toBeInTheDocument();
        expect(screen.queryByText(/from/)).not.toBeInTheDocument();
    });

    it("is pending review when nobody decided", () => {
        render(<AssetScopeBadge path={[port]} />);
        expect(screen.getByText("Pending review")).toBeInTheDocument();
    });
});

describe("AssetScopeDialog", () => {
    beforeEach(() => {
        HTMLDialogElement.prototype.showModal = function () {
            this.open = true;
        };
        HTMLDialogElement.prototype.close = function () {
            this.open = false;
        };
    });

    it("saves the scope and note, keeping the asset's other fields", async () => {
        const asset = { ...port, type: "port", parentId: "1", attributes: '{"port":443}', tags: null, children: [] };
        render(<AssetScopeDialog asset={asset} onClose={vi.fn()} />);

        await userEvent.selectOptions(screen.getByLabelText("Scope"), "out_of_scope");
        await userEvent.type(screen.getByLabelText("Scope note"), "Third party");
        await userEvent.click(screen.getByRole("button", { name: "Save" }));

        expect(mutate.mock.calls[0][0]).toEqual({
            id: "2", name: "443/tcp", type: "port", parentId: "1", attributes: '{"port":443}', tags: null,
            scope: "out_of_scope", scopeNote: "Third party",
        });
    });
});
