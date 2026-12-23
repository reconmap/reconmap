import { decodeServerMessage, encodeInput, encodeResize } from "./terminalProtocol";

const toHex = (bytes: Uint8Array) => Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");
const fromHex = (hex: string) => Uint8Array.from(hex.match(/../g)!, (byte) => parseInt(byte, 16)).buffer;

// The runner's terminal_handler_test.go checks the same bytes, so that both ends agree on them.
describe("terminalProtocol", () => {
    it("encodes keystrokes and sizes", () => {
        expect(toHex(encodeInput("ls\r"))).toBe("0a036c730d");
        expect(toHex(encodeResize(24, 80))).toBe("120408181050");
    });

    it("decodes output and errors", () => {
        const output = decodeServerMessage(fromHex("0a03e29ca8"));
        expect(output.case).toBe("output");
        expect(new TextDecoder().decode(output.value as Uint8Array)).toBe("✨");
        expect(decodeServerMessage(fromHex("1204626f6f6d"))).toEqual({ case: "error", value: "boom" });
    });

    it("rejects data that is not a message", () => {
        expect(() => decodeServerMessage(fromHex("0a"))).toThrow();
    });
});
