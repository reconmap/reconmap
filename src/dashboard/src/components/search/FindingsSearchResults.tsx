import { useFindingsQuery } from "api/findings";
import FindingTableModel from "components/findings/FindingTableModel";
import { useState } from "react";
import FindingsTable from "../findings/FindingsTable";
import useReportEmptyResults from "./useReportEmptyResults";

const FindingsSearchResults = ({ keywords, emptyResultsSetter: setEmptyResults }: any) => {
    const [tableModel, setTableModel] = useState(new FindingTableModel());
    const { data } = useFindingsQuery({ isTemplate: "false", keywords });
    const findings: any[] | undefined = data?.data;

    useReportEmptyResults("findings", findings, setEmptyResults);

    if (!findings || findings.length === 0) return <></>;

    return (
        <>
            <h3>{findings.length} matching findings</h3>
            <FindingsTable
                tableModel={{ ...tableModel, findings }}
                tableModelSetter={setTableModel}
                showSelection={false}
            />
        </>
    );
};

export default FindingsSearchResults;
