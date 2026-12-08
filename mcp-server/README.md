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

## WebUi mode (experimental)

`SysAid:Mode` selects the backend: `OfficialApi` (default, above) or `WebUi`. There is no fallback between them.

> **Experimental.** WebUi mode calls the undocumented SysAid Spaces web UI API with your browser session. SysAid does not support it, any SysAid release may break it, and it acts with the permissions of the signed-in user. Tool descriptions carry the same warning.

The server signs in with a browser (Chrome by default, through Playwright), so run it on your own desktop, not in a dev container or over SSH without a display:

1. First use (no sign-in saved in the profile yet): the first tool call opens a browser window. Sign in to SysAid there (SSO and MFA as usual). The call returns `authentication.sign.in.required` while you do; call the tool again once signed in.
2. Later calls, and later runs, sign in with a hidden browser on the same profile. The window reopens only when the hidden browser stays on a successfully loaded known sign-in page (Microsoft Entra ID, SysAid's `Login.jsp`, or a `SignInPages` entry), e.g. for an account picker or MFA prompt. If the hidden sign-in does not finish within `SilentSignInTimeout` (SysAid or the sign-in service slow or unreachable, or an unknown sign-in page), the call returns `upstream.unavailable` and no window opens. If the hidden browser closes unexpectedly, it returns `browser.unavailable`. After each sign-in the browser is closed (never killed); until it has exited, the profile stays locked and a new sign-in returns `upstream.unavailable`.

```sh
cd src/SysAid.Mcp.Host
dotnet user-secrets set SysAid:Mode WebUi
dotnet user-secrets set SysAid:WebUi:Origin https://<tenant>.sysaidit.com
```

Or use `SysAid__Mode` and `SysAid__WebUi__Origin`. Optional settings under `SysAid:WebUi`:

- `ProfileDirectory`: the browser profile, by default `sysaid-mcp/browser-profile` under your local app data (`%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux, `~/Library/Application Support` on macOS). It holds live session cookies: keep it private (on Linux and macOS the server limits it to your user) and never commit or share it. One server process uses it at a time.
- `BrowserChannel`: `chrome` (default) or `msedge`. Without that browser, Playwright's Chromium is used; install it with `pwsh src/SysAid.Mcp.Host/bin/Release/net10.0/playwright.ps1 install chromium`. If no browser starts, tools return `browser.unavailable`.
- `SignInPages`: extra sign-in page URL prefixes for other identity providers, e.g. `https://<idp-host>/adfs/` (https only; set entries as `SignInPages:0`, `SignInPages:1`, ...).
- `SignInWait` (30 s): how long a tool call waits for the window sign-in; `SignInTimeout` (5 min): how long the window stays open; `SilentSignInTimeout` (30 s): the whole hidden sign-in, browser start included; `Timeout` (60 s) per request.

The session cookies stay in memory and are never logged or returned.

Not available in WebUi mode (not listed): `create_category`, `create_end_user`, `update_end_user`, `create_agent`, `update_agent` and all knowledge base tools.

Differences, also stated in each tool's description:

- `list_service_records`: `fields` and `sortBy` take only id, status, title, assignee and assignedGroup (rows may also hold insertTime and srType); filters only on status, assignee, assignedGroup and requestUser; no `expand` or `statusClass: ignore`.
- `create_service_record`: incidents only, all three category level ids required, default template used.
- `update_service_record`: incidents only; status, description, assignedGroup and assignee. Writes check the edit permission and lock the record while they run.
- `add_service_record_note`: no `sendNotification`.
- Users and categories come back in the web UI's own shape; user lists have no `total`.
- SysAid error messages are not passed on, as they may echo the session; server errors return only its `reference` id, to quote to an administrator.

## Structure

Clean architecture layers, so another transport (e.g. HTTP) only needs a new host:

- `SysAid.Mcp.Contracts`: requests, DTOs, `Result<T>` and error codes.
- `SysAid.Mcp.Application.Abstractions`: SysAid API interfaces.
- `SysAid.Mcp.Application`: Mediator handlers, FluentValidation validators and pipeline behaviours.
- `SysAid.Mcp.Infrastructure`: SysAid HTTP clients (official API with access tokens; web UI in `WebUi/`), error mapping.
- `SysAid.Mcp.Tools`: MCP tool definitions, independent of the transport.
- `SysAid.Mcp.Host`: stdio host and configuration.

## Build and test

```sh
docker build --target test .
```

Tests run against a fake SysAid server, never the live API: unit tests, integration tests through the application and infrastructure layers, and a stdio smoke test that starts the server and lists and calls tools.
