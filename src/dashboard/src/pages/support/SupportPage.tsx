import Configuration from "Configuration";
import { ServerIssuesUrl } from "ServerUrls";
import { useSystemHealthQuery } from "api/system";
import ExternalLink from "components/ui/ExternalLink";
import PageTitleHeader from "components/ui/PageTitleHeader";
import { toast } from "components/ui/toast";
import { AuthContext } from "contexts/AuthContext";
import { SseContext } from "contexts/SseContext";
import { useContext, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import convertReadyStateToText from "utilities/WebsocketState";
import { buildSupportReport } from "./supportReport";

const COPIED_RESET_MS = 2000;

const SupportPage = () => {
    const { t, i18n } = useTranslation();
    const { user } = useContext(AuthContext);
    const sseContextData = useContext(SseContext);
    const health = useSystemHealthQuery();
    const [copied, setCopied] = useState(false);
    const copiedTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

    useEffect(() => () => clearTimeout(copiedTimer.current), []);

    const keycloak = Configuration.getKeycloakConfig();
    const report = buildSupportReport({
        generatedAt: new Date(),
        user,
        client: {
            url: `${document.location.protocol}//${document.location.host}`,
            build: import.meta.env.VITE_GIT_COMMIT_HASH,
            userAgent: navigator.userAgent,
            browserLanguage: navigator.languages?.join(", ") || navigator.language,
            uiLanguage: i18n.language,
            timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
            viewport: `${window.innerWidth}x${window.innerHeight}`,
            screen: `${window.screen.width}x${window.screen.height} @${window.devicePixelRatio}x`,
            online: navigator.onLine,
            cookiesEnabled: navigator.cookieEnabled,
            sseState: convertReadyStateToText(sseContextData?.connection ?? null),
        },
        configuration: {
            apiUrl: Configuration.getDefaultApiUrl(),
            notificationsUrl: Configuration.getNotificationsServiceUrl(),
            keycloakUrl: keycloak.url,
            keycloakRealm: keycloak.realm,
            keycloakClientId: keycloak.clientId,
            contextPath: Configuration.getContextPath(),
        },
        health: { data: health.data, isLoading: health.isLoading, error: health.error },
    });

    const onCopyClick = () => {
        navigator.clipboard
            .writeText(report)
            .then(() => {
                setCopied(true);
                clearTimeout(copiedTimer.current);
                copiedTimer.current = setTimeout(() => setCopied(false), COPIED_RESET_MS);
            })
            .catch((err) => {
                toast.error(`Could not copy to the clipboard: ${err?.message ?? err}`);
            });
    };

    return (
        <div>
            <PageTitleHeader title={t("Support")} />

            <div className="content">
                <p>
                    Found a problem? <ExternalLink href={ServerIssuesUrl}>Open an issue</ExternalLink> and paste the
                    report below into it. It describes your browser, this installation and the state of its services,
                    which is usually what is needed to find the cause.
                </p>
                <ul>
                    <li>Say what you did, what you expected and what happened instead.</li>
                    <li>Include the exact error message, and any errors in the browser console (F12).</li>
                    <li>
                        The report contains no passwords or tokens, but it does include your server URLs. Review it
                        before posting it publicly.
                    </li>
                </ul>
            </div>

            <div className="buttons">
                <button type="button" className={`button ${copied ? "is-success" : "is-primary"}`} onClick={onCopyClick}>
                    {copied ? t("Copied") : t("Copy to clipboard")}
                </button>
                <button
                    type="button"
                    className="button"
                    onClick={() => health.refetch()}
                    disabled={health.isFetching}
                >
                    {health.isFetching ? t("Checking…") : t("Check services again")}
                </button>
            </div>

            <pre aria-label="Support report" style={{ whiteSpace: "pre-wrap", wordBreak: "break-word" }}>
                {report}
            </pre>
        </div>
    );
};

export default SupportPage;
