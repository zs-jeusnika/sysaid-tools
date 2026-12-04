# SysAid MCP server

A [Model Context Protocol](https://modelcontextprotocol.io) server for the [SysAid API](https://developers.sysaid.com/reference), built with .NET 10 and the official MCP C# SDK. It runs locally over stdio and calls SysAid as you: your SysAid permissions apply.

## Tools

| Area | Tools |
| --- | --- |
| Service records | `list_service_records`, `get_service_record`, `create_service_record`, `update_service_record`, `list_service_record_notes`, `add_service_record_note` |
| Users | `search_users`, `list_end_users`, `get_end_user`, `create_end_user`, `update_end_user`, `list_agents`, `get_agent`, `create_agent`, `update_agent` |
| Categories | `get_categories`, `create_category` |
| Knowledge base | `list_kb_articles`, `get_kb_article`, `suggest_kb_articles`, `create_kb_article` |

There are no delete, permission or application key tools. Lists return one page with `nextOffset` for the next. Updates need the `version` from the last read; a conflict means the entity changed, so read it again. Errors come back as `code: message`, e.g. `permission.denied` for a SysAid 403.

## Setup

1. Create an application key in SysAid once and reuse its `clientId` and `clientSecret` (SysAid allows 100 per account). The server only uses it to get and refresh access tokens.
2. Build: `dotnet build src/SysAid.Mcp.Host -c Release` (output: `src/SysAid.Mcp.Host/bin/Release/net10.0/sysaid-mcp.dll`).
3. Store your credentials as user secrets:

   ```sh
   cd src/SysAid.Mcp.Host
   dotnet user-secrets set SysAid:AccountId <account-id>
   dotnet user-secrets set SysAid:ClientId <client-id>
   dotnet user-secrets set SysAid:ClientSecret <client-secret>
   ```

   Or set the environment variables `SysAid__AccountId`, `SysAid__ClientId` and `SysAid__ClientSecret`. The account id is the first part of `<account-id>.sysaidit.com`.

4. Add the server to your MCP client, e.g. VS Code `.vscode/mcp.json`:

   ```json
   {
     "servers": {
       "sysaid": {
         "type": "stdio",
         "command": "dotnet",
         "args": ["/path/to/sysaid-tools/mcp-server/src/SysAid.Mcp.Host/bin/Release/net10.0/sysaid-mcp.dll"]
       }
     }
   }
   ```

Logs go to stderr; stdout is reserved for the protocol. Secrets are never logged.

## Structure

Clean architecture layers, so another transport (e.g. HTTP) only needs a new host:

- `SysAid.Mcp.Contracts`: requests, DTOs, `Result<T>` and error codes.
- `SysAid.Mcp.Application.Abstractions`: SysAid API interfaces.
- `SysAid.Mcp.Application`: Mediator handlers, FluentValidation validators and pipeline behaviours.
- `SysAid.Mcp.Infrastructure`: SysAid HTTP client, access token handling, error mapping.
- `SysAid.Mcp.Tools`: MCP tool definitions, independent of the transport.
- `SysAid.Mcp.Host`: stdio host and configuration.

## Build and test

```sh
docker build --target test .
```

Tests run against a fake SysAid server, never the live API: unit tests, integration tests through the application and infrastructure layers, and a stdio smoke test that starts the server and lists and calls tools.
