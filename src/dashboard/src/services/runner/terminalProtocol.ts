import { create, fromBinary, toBinary } from "@bufbuild/protobuf";
import {
    type TerminalServerMessage,
    TerminalClientMessageSchema,
    TerminalServerMessageSchema,
} from "./protocol/terminal_pb";

/** WebSocket subprotocol of the terminal messages. The runner refuses connections that ask for another version. */
export const TERMINAL_SUBPROTOCOL = "reconmap-terminal.v2";

const textEncoder = new TextEncoder();

export const encodeInput = (text: string) =>
    toBinary(
        TerminalClientMessageSchema,
        create(TerminalClientMessageSchema, { payload: { case: "input", value: textEncoder.encode(text) } }),
    );

export const encodeResize = (rows: number, cols: number) =>
    toBinary(
        TerminalClientMessageSchema,
        create(TerminalClientMessageSchema, { payload: { case: "resize", value: { rows, cols } } }),
    );

export const decodeServerMessage = (data: ArrayBuffer): TerminalServerMessage["payload"] =>
    fromBinary(TerminalServerMessageSchema, new Uint8Array(data)).payload;
