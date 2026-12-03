# SysAid Dev Tooling

Developer tooling for working with the SysAid API. Contains a [Bruno](https://www.usebruno.com/) workspace with one collection per section of the [SysAid API reference](https://developers.sysaid.com/reference).

## Prerequisites

- [Bruno](https://www.usebruno.com/downloads) v3.0.0 or later (workspaces require v3+)

## Getting Started

1. Open Bruno.
2. Click the **workspace dropdown** (top-left) → **Import workspace** → **From Git Repository**, and clone this repo — or, if you've already cloned it locally, choose **Open Workspace** and select the `bruno` folder in this repo (`bruno/workspace.yml` must be present).
3. Create your environment by copying an example (only `*.example.yml` environments are tracked; all others are gitignored):
   ```sh
   cp bruno/environments/sample.example.yml bruno/environments/<name>.yml
   ```
   Set `name: <name>` in the copy. Always run requests with your copy selected, never an example: scripts write `clientId` back into the selected environment file.
4. In Bruno, select your environment in the **global** environment selector (it serves every collection) and fill in:
   - `accountId` — your SysAid account ID
   - `userName` / `password` — your SysAid account credentials (secret)
   - `applicationName` / `applicationDescription` — free text for the application key you're creating
   - `tokenLifetime` — token lifetime in seconds (`0` = default 24h, max `2592000`)

## Using the Authentication Collection

Run the requests in order:

1. **Create Application Key** — exchanges your SysAid account credentials for a `clientId`/`clientSecret` pair. Requires administrator permissions. Only needs to be run once; reuse the resulting credentials afterwards. On success, `clientId` and `clientSecret` are automatically saved to the active global environment.
2. **Generate Access Token** — exchanges `clientId`/`clientSecret` for a short-lived `accessToken`, used to authenticate subsequent SysAid API calls. Run this whenever your token expires; no need to recreate the application key. On success, `accessToken` is automatically saved to the active global environment.
3. **Get App Keys by Account ID** — lists all application keys on the account (`clientId`, `name`, `username`). Requires the `accessToken` from step 2 and SysAdmin permissions.
4. **Delete App Key** — deletes an application key by `clientId` (defaults to the `clientId` environment variable). Requires the `accessToken` from step 2.

Docs: https://developers.sysaid.com/docs/authentication-guide

## Other Collections

Every other collection (Agents, Service Records, CIs, ...) authenticates with the shared `accessToken`. Fill in path parameters on each request's **Params** tab; optional query parameters are listed there disabled. Each request's **Docs** tab links to its reference page.

## Repository Structure

```
bruno/
├── workspace.yml            # Bruno workspace config
├── collections/
│   ├── Authentication/      # Application keys and access tokens
│   └── <Section>/           # One collection per API reference section (OpenCollection format)
└── environments/
    └── *.example.yml        # Example global environments; copy one to create yours
```
