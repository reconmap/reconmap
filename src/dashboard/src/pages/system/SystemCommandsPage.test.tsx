import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";

vi.mock("api/commands.js", () => ({
    useCommandsQuery: () => ({
        isLoading: false,
        data: {
            data: [
                {
                    id: "nmap",
                    name: "Nmap",
                    description: "Network scanner",
                    executable: "nmap",
                    targetTypes: ["hostname", "ip_address"],
                    usageCount: 7,
                },
            ],
        },
    }),
}));

vi.mock("api/system.js", () => ({
    useOutputParsersQuery: () => ({
        isLoading: false,
        data: [{ name: "Sarif", description: "SARIF reports", externalUrl: "https://sarifweb.azurewebsites.net", configured: true }],
    }),
}));

import SystemCommandsPage from "./SystemCommandsPage";

const renderPage = () =>
    render(
        <MemoryRouter>
            <SystemCommandsPage />
        </MemoryRouter>,
    );

describe("SystemCommandsPage", () => {
    it("lists the command catalog by default", () => {
        renderPage();

        expect(screen.getByText("Nmap")).toBeInTheDocument();
        expect(screen.getByText("ip_address")).toBeInTheDocument();
        expect(screen.getByText("7")).toBeInTheDocument();
        expect(screen.queryByText("SARIF reports")).not.toBeInTheDocument();
    });

    it("lists the output parsers in the second tab", () => {
        renderPage();

        fireEvent.click(screen.getByRole("button", { name: "Output parsers" }));

        expect(screen.getByText("Sarif")).toBeInTheDocument();
        expect(screen.getByText("SARIF reports")).toBeInTheDocument();
        expect(screen.queryByText("Nmap")).not.toBeInTheDocument();
    });
});
