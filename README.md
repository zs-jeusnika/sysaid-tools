# SysAid Dev Tooling

Developer tooling for working with the SysAid API. Contains a [Bruno](https://www.usebruno.com/) collection, `bruno/collections/SysAid API`, with one folder per section of the [SysAid API reference](https://developers.sysaid.com/reference) and example environments (`environments/*.example.yml`) to copy for your own.

> **Note:** generate an application key (client) only once and reuse its `clientId`/`clientSecret` for new access tokens. SysAid limits each account to 100 clients.

`mcp-server/` contains an MCP server that gives AI assistants service desk access to SysAid with your own API credentials; see [its README](mcp-server/README.md).
