import { act, render, screen } from "@testing-library/react";
import CommandTerminal from "./CommandTerminal";

const { open, dispose } = vi.hoisted(() => ({ open: vi.fn(), dispose: vi.fn() }));

vi.mock("@xterm/xterm", () => ({
    Terminal: class {
        rows = 24;
        cols = 80;
        loadAddon = vi.fn();
        onData = vi.fn();
        onResize = vi.fn();
        onTitleChange = vi.fn();
        focus = vi.fn();
        dispose = dispose;
        open(parent: HTMLElement | null) {
            if (!parent) throw new Error("Terminal requires a parent element.");
            open(parent);
        }
    },
}));
vi.mock("@xterm/addon-fit", () => ({ FitAddon: class { fit = vi.fn(); } }));

const auth = { user: { access_token: "token-1" } };
vi.mock("contexts/AuthContext", () => ({ useAuth: () => auth }));
vi.mock("services/auth", () => ({ hasRunnerTerminalAccess: () => true }));

class FakeWebSocket {
    static OPEN = 1;
    static instances: FakeWebSocket[] = [];
    readyState = 0;
    send = vi.fn();
    onopen?: () => void;
    onerror?: (event: Event) => void;
    onclose?: () => void;
    constructor() {
        FakeWebSocket.instances.push(this);
    }
    close() {
        this.readyState = 3;
        this.onclose?.();
    }
}

const errorText = /Unable to establish connection/;
const failLastConnection = () => act(() => FakeWebSocket.instances.at(-1)!.onerror?.(new Event("error")));

describe("CommandTerminal", () => {
    beforeEach(() => {
        vi.useFakeTimers();
        vi.stubGlobal("WebSocket", FakeWebSocket);
        vi.spyOn(console, "error").mockImplementation(() => {});
        FakeWebSocket.instances = [];
        auth.user = { access_token: "token-1" };
        open.mockClear();
    });
    afterEach(() => {
        vi.useRealTimers();
        vi.unstubAllGlobals();
        vi.restoreAllMocks();
    });

    it("survives a restart after a failed connection", () => {
        const { rerender } = render(<CommandTerminal runnerIp="localhost" runnerPort=":10000" />);
        failLastConnection();
        expect(screen.getByText(errorText)).toBeInTheDocument();

        auth.user = { access_token: "token-2" };
        rerender(<CommandTerminal runnerIp="localhost" runnerPort=":10000" />);
        expect(open).toHaveBeenCalledTimes(2);
    });

    it("reconnects in the same terminal, sends its size and clears the error", () => {
        render(<CommandTerminal runnerIp="localhost" runnerPort=":10000" />);
        failLastConnection();
        act(() => vi.advanceTimersByTime(1000));
        expect(FakeWebSocket.instances).toHaveLength(2);

        const socket = FakeWebSocket.instances[1];
        act(() => {
            socket.readyState = FakeWebSocket.OPEN;
            socket.onopen?.();
        });
        expect(screen.queryByText(errorText)).not.toBeInTheDocument();
        expect(socket.send).toHaveBeenCalledTimes(1);
        expect(open).toHaveBeenCalledTimes(1);
    });
});
