# SysAid Dev Tooling

Developer tooling for working with the SysAid API. Currently contains a [Bruno](https://www.usebruno.com/) workspace with a collection for SysAid authentication.

## Prerequisites

- [Bruno](https://www.usebruno.com/downloads) v3.0.0 or later (workspaces require v3+)

## Getting Started

1. Open Bruno.
2. Click the **workspace dropdown** (top-left) → **Import workspace** → **From Git Repository**, and clone this repo — or, if you've already cloned it locally, choose **Open Workspace** and select the `bruno` folder in this repo (`bruno/workspace.yml` must be present).
3. The workspace will load with the **Authentication** collection and a **Test** environment.
4. Select the **Test** environment (top-right environment selector) and fill in the required variables:
   - `accountId` — your SysAid account ID
   - `userName` — your SysAid account username
   - `password` — your SysAid account password (secret)
   - `applicationName` / `description` — free text for the application key you're creating
   - `tokenLifetime` — token lifetime in seconds (`0` = default 24h, max `2592000`)

## Using the Authentication Collection

Run the requests in order:

1. **Create Application Key** — exchanges your SysAid account credentials for a `clientId`/`clientSecret` pair. Requires administrator permissions. Only needs to be run once; reuse the resulting credentials afterwards. On success, `clientId` and `clientSecret` are automatically saved to the active environment.
2. **Generate Access Token** — exchanges `clientId`/`clientSecret` for a short-lived `accessToken`, used to authenticate subsequent SysAid API calls. Run this whenever your token expires; no need to recreate the application key. On success, `accessToken` is automatically saved to the active environment.
3. **Get App Keys by Account ID** — lists all application keys on the account (`clientId`, `name`, `username`). Requires the `accessToken` from step 2 and SysAdmin permissions.
4. **Delete App Key** — deletes an application key by `clientId` (defaults to the `clientId` environment variable). Requires the `accessToken` from step 2.

Docs: https://developers.sysaid.com/docs/authentication-guide

## Repository Structure

```
bruno/
├── workspace.yml            # Bruno workspace config
├── collections/
│   └── Authentication/      # SysAid authentication collection (OpenCollection format)
└── environments/
    └── Test.yml              # Global environment variables
```
