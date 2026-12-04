import { useConfirm } from "components/ui/useConfirm";
import { useDeleteFindingsMutation, useFindingsQuery } from "api/findings";
import { tableQueryParams } from "utilities/tableQueryParams";
import NativeButtonGroup from "components/forms/NativeButtonGroup";
import PaginationV2 from "components/layout/PaginationV2";
import RestrictedComponent from "components/logic/RestrictedComponent";
import Breadcrumb from "components/ui/Breadcrumb";
import PageTitleHeader from "components/ui/PageTitleHeader";
import DeleteButton from "components/ui/buttons/DeleteButton";
import { toast } from "components/ui/toast";
import { useState } from "react";
import { useNavigate, useSearchParams } from "react-router";
import CreateButton from "components/ui/buttons/CreateButton";
import FindingFilters from "components/findings/FindingFilters";
import FindingsTable from "components/findings/FindingsTable";
import FindingTableModel from "components/findings/FindingTableModel";
import { useTranslation } from "react-i18next";

const FindingsListPage = () => {
    const [t] = useTranslation();
    const { confirm, confirmDialog } = useConfirm();
    const navigate = useNavigate();
    const [query] = useSearchParams();
    let pageNumber: any = query.get("page");
    pageNumber = pageNumber !== null ? parseInt(pageNumber) : 1;
    const apiPageNumber = pageNumber - 1;

    const deleteFindingsMutation = useDeleteFindingsMutation();

    const [tableModel, setTableModel] = useState(new FindingTableModel());
    const { data: findings, refetch } = useFindingsQuery(
        tableQueryParams(tableModel.sortBy, tableModel.filters, { isTemplate: false, page: pageNumber }),
    );
    const totalCount = findings?.totalCount ?? "?";
    const numberPages = findings?.pageCount ?? 1;

    const onPageChange = (pageNumber) => {
        const queryParams = new URLSearchParams(
            tableQueryParams(tableModel.sortBy, tableModel.filters, { isTemplate: false, page: pageNumber + 1 }),
        );
        navigate(`/findings?${queryParams.toString()}`);
    };

    const onDeleteButtonClick = async () => {
        if (!(await confirm(t("Are you sure you want to delete the selected findings?")))) return;
        deleteFindingsMutation.mutate(tableModel.selection, {
            onSuccess: () => {
                setTableModel((tableModel) => ({ ...tableModel, selection: [] }));
                toast.success("All selected findings were deleted.");
            },
            onError: (err) => toast.error(err),
        });
    };

    const onAddFindingClick = () => {
        navigate(`/findings/create`);
    };

    return (
        <>
            <div className="heading">
                <Breadcrumb />
                <PaginationV2 page={apiPageNumber} total={numberPages} onPageChange={onPageChange} />
                <div>
                    <NativeButtonGroup>
                        <RestrictedComponent roles={["administrator", "superuser", "user"]}>
                            <DeleteButton onClick={onDeleteButtonClick} disabled={!tableModel.selection.length}>
                                Delete selected
                            </DeleteButton>
                        </RestrictedComponent>
                        <CreateButton onClick={onAddFindingClick}>New finding</CreateButton>
                    </NativeButtonGroup>
                </div>
            </div>
            <PageTitleHeader title={t("Findings")} header={`${t("Findings")} (${totalCount})`} />
            <FindingFilters tableModel={tableModel} tableModelSetter={setTableModel} />
            <FindingsTable
                tableModel={{ ...tableModel, findings: findings?.data ?? null }}
                tableModelSetter={setTableModel}
                reloadCallback={() => refetch()}
            />
            {confirmDialog}
        </>
    );
};

export default FindingsListPage;
