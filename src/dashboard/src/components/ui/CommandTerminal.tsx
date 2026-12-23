import { FitAddon } from "@xterm/addon-fit";
import { Terminal } from "@xterm/xterm";
import "@xterm/xterm/css/xterm.css";
import { useAuth } from "contexts/AuthContext";
import { useEffect, useRef, useState } from "react";
import { hasRunnerTerminalAccess } from "services/auth";
import { decodeServerMessage, encodeInput, encodeResize, TERMINAL_SUBPROTOCOL } from "services/runner/terminalProtocol";

const CommandTerminal = ({ runnerIp, runnerPort }: { runnerIp: string; runnerPort: string }) => {
    const terminalEl = useRef<any>(null);
    const [terminalTitle, setTerminalTitle] = useState("Terminal");
    const { user } = useAuth();
    const terminalAllowed = hasRunnerTerminalAccess(user);

    const [connectionFailed, setConnectionFailed] = useState(false);

    useEffect(() => {
        if (!terminalAllowed || !user?.access_token) {
            return undefined;
        }
        const term = new Terminal({
                        cursorBlink: true,
        });
        const fitAddon = new FitAddon();
        term.loadAddon(fitAddon);
        term.open(terminalEl.current);

        let retryHandle: any = null;
        let webSocket: WebSocket | null = null;
        let disposed = false;

        const send = (message: Uint8Array<ArrayBuffer>) => {
            if (webSocket?.readyState === WebSocket.OPEN) webSocket.send(message);
        };
        term.onData((data) => send(encodeInput(data)));
        term.onResize((size) => send(encodeResize(size.rows, size.cols)));
        term.onTitleChange(setTerminalTitle);

        const connectTerminal = () => {
            const scheme = window.location.protocol === "https:" ? "wss" : "ws";
            const runnerServiceUrl = `${scheme}://${runnerIp}${runnerPort}`;
            const socket = new WebSocket(`${runnerServiceUrl}/term`, [
                TERMINAL_SUBPROTOCOL,
                `bearer.${user.access_token}`,
            ]);
            webSocket = socket;
            socket.binaryType = "arraybuffer";

            socket.onopen = () => {
                setTerminalTitle("Connected!");
                setConnectionFailed(false);

                fitAddon.fit();
                // Every connection starts a new shell, which has to be told the size even if it did not change.
                send(encodeResize(term.rows, term.cols));
                term.focus();
            };

            socket.onmessage = (event) => {
                const message = decodeServerMessage(event.data);
                if (message.case === "output") {
                    term.write(message.value);
                } else if (message.case === "error") {
                    term.writeln(`\r\n${message.value}`);
                }
            };

            socket.onerror = (event) => {
                console.error(event);
                setConnectionFailed(true);
                socket.close();
            };

            socket.onclose = () => {
                if (disposed) return;
                setTerminalTitle("Disconnected");
                clearTimeout(retryHandle);
                retryHandle = setTimeout(connectTerminal, 1000);
            };
        };

        connectTerminal();

        return () => {
            disposed = true;
            clearTimeout(retryHandle);
            webSocket?.close();
            term.dispose();
        };
    }, [runnerIp, runnerPort, terminalAllowed, user?.access_token]);

    if (!terminalAllowed) {
        return (
            <article className="message is-danger">
                <div className="message-body">Terminal access is restricted to administrators and superusers.</div>
            </article>
        );
    }

    return (
        <div>
            {connectionFailed && (
                <article className="message is-danger">
                    <div className="message-body">
                        <strong>Unable to establish connection to the Reconmap runner.</strong> Please review the
                        web socket connection settings.
                    </div>
                </article>
            )}
            <h4>{terminalTitle}</h4>
            {/* Always rendered: the terminal lives in this element while it reconnects. */}
            <div ref={terminalEl}></div>
        </div>
    );
};

export default CommandTerminal;
