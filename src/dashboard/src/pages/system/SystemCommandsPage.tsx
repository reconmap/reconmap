import { useCommandsQuery } from "api/commands";
import { useOutputParsersQuery } from "api/system";
import NativeTabs from "components/forms/NativeTabs";
import Breadcrumb from "components/ui/Breadcrumb";
import ExternalLink from "components/ui/ExternalLink";
import PageTitleHeader from "components/ui/PageTitleHeader";
import Tag from "components/ui/Tag";
import NativeTable from "components/ui/tables/NativeTable";
import { useState } from "react";
import { useTranslation } from "react-i18next";

const SystemCommandsPage = () => {
    const [t] = useTranslation();
    const [tabIndex, tabIndexSetter] = useState(0);

    const { data: commands, isLoading: isLoadingCommands } = useCommandsQuery();
    const { data: parsers, isLoading: isLoadingParsers } = useOutputParsersQuery();

    const commandColumns = [
        {
            header: t("Name"),
            cell: (command) =>
                command.moreInfoUrl ? (
                    <ExternalLink href={command.moreInfoUrl}>{command.name}</ExternalLink>
                ) : (
                    command.name
                ),
        },
        {
            header: t("Description"),
            cell: (command) => command.description,
        },
        {
            header: t("Executable"),
            cell: (command) => <code>{command.executable}</code>,
        },
        {
            header: t("Target types"),
            cell: (command) => (command.targetTypes ?? []).map((type) => <Tag key={type}>{type}</Tag>),
        },
        {
            header: t("Usage examples"),
            cell: (command) => command.usageCount,
        },
    ];

    const parserColumns = [
        {
            header: t("Name"),
            cell: (parser) => parser.name,
        },
        {
            header: t("Description"),
            cell: (parser) => parser.description,
        },
        {
            header: t("External URL"),
            cell: (parser) => <ExternalLink href={parser.externalUrl}>{parser.externalUrl}</ExternalLink>,
        },
        {
            header: t("Configured?"),
            cell: (parser) => (parser.configured ? t("Yes") : t("No")),
        },
    ];

    return (
        <div>
            <div className="heading">
                <Breadcrumb>
                    <div>System</div>
                </Breadcrumb>
            </div>
            <PageTitleHeader title={t("Commands")} />

            <NativeTabs
                labels={[t("Command catalog"), t("Output parsers")]}
                tabIndex={tabIndex}
                tabIndexSetter={tabIndexSetter}
            />

            {0 === tabIndex && (
                <NativeTable
                    columns={commandColumns}
                    rows={commands?.data}
                    rowId={(command) => command.id}
                    isLoading={isLoadingCommands}
                />
            )}
            {1 === tabIndex && (
                <NativeTable
                    columns={parserColumns}
                    rows={parsers}
                    rowId={(parser) => parser.name}
                    isLoading={isLoadingParsers}
                />
            )}
        </div>
    );
};

export default SystemCommandsPage;
