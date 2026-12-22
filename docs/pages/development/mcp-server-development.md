---
title: MCP server development
---

How to run, test and extend the [MCP server](../integrations/mcp-server.md). It is a standalone ASP.NET Core (.NET 10) application in `src/server/Mcp`.

## Run locally

1. Ensure you have the .NET 10 SDK installed.
2. Build and run the project: 

```bash
cd src/server
dotnet run --project Mcp/Mcp.csproj
```

By default, the server will start on port `5000` (e.g. `http://localhost:5000`).

## Test with the MCP Inspector

The [MCP Inspector](https://github.com/modelcontextprotocol/inspector) is an official interactive developer tool that allows you to test and debug your MCP server locally without needing to connect it to a full AI client. 

To launch the MCP Inspector and connect it to your running Reconmap MCP Server, execute this command from a separate terminal:

```bash
npx @modelcontextprotocol/inspector http://localhost:5000/mcp
```

The Inspector detects the transport from the URL (`/mcp` means Streamable HTTP). Do not put a transport name such as `sse` before the URL: the Inspector treats it as a command to spawn, which fails with `spawn sse ENOENT`. If you prefer the web UI, run `npx @modelcontextprotocol/inspector` with no arguments, choose **Streamable HTTP** as the transport, and enter `http://localhost:5000/mcp`.

This will start a local web interface where you can:

- View all available Resources (like `reconmap://projects`).
- See all registered Tools (like `ListProjects`).
- Execute tools interactively and see their JSON responses.

## Code layout

Prompts live in `Mcp/Prompts/`, tools in `Mcp/Tools/` and resources in `Mcp/Resources/`, with one class per entity (`ProjectTools`, `ProjectResources`, `TaskResources`, `FindingResources`, `RunnerResources`).

## Shared services

The MCP tools and resources do not query the database themselves. They call the same application services as the REST controllers (`IProjectService`, `ITaskService`, `IFindingService` and `IRunnerService`, in `src/server/Api/Application/Services`). Filtering and lookup logic lives in those services. When you add a tool or resource, add or extend a service and call it from both the controller and the MCP class. The MCP layer only applies access scoping (`McpAccessGuard`) and shapes the output.

## Docker image

The container runs as a non-root user. Build or push it by hand with `make build-mcp push-mcp` in `src/server`.
