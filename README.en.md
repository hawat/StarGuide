# StarGuide

[Polski](README.md) · **English**

**StarGuide is a self-hosted server that lets AI agents share project memory and hand tasks to one another.** Run it on your computer or local network. When you switch tools or devices, you can pick up earlier decisions without copying an entire conversation into a new chat.

## Who is it for?

StarGuide is for people who work across projects, computers, or AI clients such as Codex, Claude and Grok. **One owner manages each installation.** You assign each client profile to a project and decide which secrets it can access.

## What can you do with it?

- **Recover context.** Record decisions, import conversations and search by keyword or meaning.
- **Hand off work.** Send another agent a task or message, track progress and retrieve the result in your original client.
- **Share instructions.** Publish versions of skills and bot configurations, review contributions and sync approved versions to selected clients.
- **Control access.** Review recent device activity, revoke a client’s access and approve requests to read secrets from the encrypted vault.

For example, you can record a decision in Codex that search must work even when Ollama is offline. Assign Grok a task to design a test. When you ask Grok to check its queue, it can read the decision and submit a test plan. Read the result in Codex or in **Zadania** (Tasks) in the web dashboard.

## Getting started

For a shared LAN server, see the [LAN deployment, status dashboard and OpenTelemetry guide](docs/lan.md). The instructions below cover a local Windows installation with Ubuntu on WSL. The dashboard and detailed guides are in Polish.

[Documentation](docs/README.md) · [Agent workflows](docs/praca-z-agentami.md) · [API and MCP](docs/api.md) · [Architecture and security](docs/architektura.md) · [Administration](docs/administracja.md)

### Build and connect

Install Docker Compose, Node.js, npm and Ollama in Ubuntu on WSL, and the .NET 10 SDK on Windows. Run these commands in PowerShell from the repository root.

```powershell
wsl -d Ubuntu -- ollama pull bge-m3
wsl -d Ubuntu -- bash deploy.sh
dotnet publish companion -r win-x64 --self-contained true -o .local/client
.\ops\connect.ps1
wsl -d Ubuntu -- bash deploy.sh ps
```

**Review history sharing before launching a client.** The project profiles created by `ops/connect.ps1` enable background import of matching conversations, including older ones. See [Conversation history](#conversation-history) to disable it.

### Open the dashboard

```powershell
.\starguide.ps1 panel
```

The script opens http://127.0.0.1:5188/ and copies the owner key to the clipboard for 45 seconds. Paste it into the login form. Clipboard history and sync may retain a copy. Alternatively, open the dashboard yourself and retrieve the key from `~/.config/starguide/keys/owner` in a private Ubuntu terminal. Keep the key out of chats and agent prompts.

Restart your client or reload its MCP servers. Check the command and DLL path before trusting a project configuration. Git ignores the local configuration files for Claude Code (`.mcp.json`), Grok CLI (`.grok/config.toml`) and Codex (`.codex/config.toml`). Desktop clients may require you to register the same stdio command manually.

### Try a handoff

Ask Codex:

> Use StarGuide’s memory_store to save an entry called “Architecture” with the text “We use BGE-M3 for indexing.” Then use tasks_submit to ask the grok client to review that decision.

Then ask Grok:

> Claim the task with tasks_next. Look up the context using context_get, review the decision and return your findings with tasks_complete.

Check **Zadania** for the result. A queued task waits until an agent calls the retrieval tool. A claim lasts 30 minutes. After it expires, the next retrieval moves the task to review. Check for side effects before retrying.

## Skills and bots

Use lowercase ASCII letters, digits and hyphens for names and `x.y.z` for versions. In the dashboard, enter the description and instructions in the form. For a skill with supporting files, add the following under **Dodatkowe pola (JSON)**.

```json
{
  "files": {"references/checklist.md": "Check the assumptions and decision date."}
}
```

For bots, provide a description and instructions. Review agent submissions and any attached scripts before approving them. Owner publications are active immediately. Sync selects the most recently created approved version. It skips packages with unsupported permission requirements or conflicting local changes. Deleting a database entry leaves local files intact.

```powershell
.\starguide.ps1 status starguide-codex
.\starguide.ps1 sync starguide-codex $PWD.Path
.\starguide.ps1 sync starguide-claude $PWD.Path
.\starguide.ps1 sync starguide-grok $PWD.Path
.\starguide.ps1 sync starguide-grok $PWD.Path --desktop
```

## Conversation history

While the stdio process runs, background import matches the project directory against metadata in JSONL or Zstandard files. Grok requires both `chat_history.jsonl` and `prompt_context.json`. Sessions with missing or incompatible metadata are skipped. To disable background import, remove the project directory and `--project-history` from the end of the stdio command and reload the client.

Manual import also accepts Markdown. **It bypasses the project directory filter.** If you specify a folder, all supported files inside it can become visible to every profile in the receiving project.

```powershell
.\starguide.ps1 import starguide-grok C:\Export\conversation.md
.\starguide.ps1 watch starguide-claude C:\Export\StarGuide
```

The importer retains source files and can resume after a connection failure. Redaction may miss sensitive information. Use `sessions_search` to find excerpts and `sessions_history` to retrieve events in order. Deleting an entry in the dashboard deletes its vectors but leaves local history and backups intact.

## Vault

Add a secret under **Sejf** (Vault). Reusing a name creates a new version. Each policy applies to one device profile UUID and one secret name in its project.

- **ask** (default) requires the client to call `secrets_request` with `name` and `purpose`. After dashboard approval, repeat the call with the same name and the request ID. Approval is single-use and expires after five minutes.
- **deny** blocks disclosure.
- **allow** permits disclosure without further approval.
- **use_only** with `github_identity` lets the server check the GitHub login through `api.github.com/user`. Use this only for GitHub credentials.

**Your Windows account and WSL environment are part of the trust boundary.** Processes running as your user may read WSL files or use your Windows DPAPI credentials. API profiles cannot isolate a hostile process on the same account. Client tokens remain valid until revoked. Secrets disclosed to an agent may reach its model provider. Before storing production credentials, isolate the deployment and review the prototype’s security.

## Connect another computer

The default deployment binds the server and database to loopback. From another Windows computer with SSH access to Ubuntu, keep this tunnel running.

```powershell
ssh -N -L 127.0.0.1:5188:127.0.0.1:5188 user@ubuntu-host
```

Copy `.local/client` and `starguide.ps1` or build the companion locally. In **Urządzenia** (Devices), create a pairing code with a client type such as `codex`, `claude` or `grok` and a bot name. Enter the single-use code interactively within ten minutes.

```powershell
.\starguide.ps1 pair laptop-codex
.\starguide.ps1 status laptop-codex
.\starguide.ps1 setup laptop-codex
```

The setup command backs up the existing configuration and registers a user-level entry through the provider’s CLI. This makes the project available across that client’s sessions. Use separate profiles and project-specific configurations for isolation. Keep the database port private.

## Operations and tests

The server applies the schema at startup. JSON requests use `POST /api/v1/{operation}` with a Bearer token. OpenAPI is available at `/openapi/v1.json`, MCP at `/mcp` and WebSocket notifications at `/events`. Owner requests specify a project. Client profiles use the project assigned in the database. Text search remains available when Ollama is offline.

```powershell
wsl -d Ubuntu -- bash deploy.sh logs --tail 40 server
wsl -d Ubuntu -- bash tests/run.sh
```

Tests create a temporary database and use port 5189. Check for conflicts with the LAN status dashboard. In Ubuntu, set `SUITE=companion` for Windows companion tests or configure `CHROMIUM` and `NODE_PATH` with Playwright for browser tests. Keep WSL and Docker running. Services use the `unless-stopped` restart policy.

## Backups

In Ubuntu, run `bash ops/timer.sh` to schedule a CMS-encrypted database dump at 02:15 WSL time each day. To create a backup and test the latest archive in a separate database, run:

```bash
bash ops/backup.sh
bash ops/restore-test.sh "$(ls -t ~/.local/share/starguide/backups/*.cms | head -1)"
systemctl --user status starguide-backup.timer
```

Keep off-machine copies of the archives. Protect `~/.config/starguide/recovery.key` for database recovery and `~/.config/starguide/keys/master` for vault decryption separately from the backups. The owner key grants administrative access. The timer runs in the Ubuntu user’s systemd session and catches up after a missed run. Monitor disk usage and manage retention manually. The scripts do not archive WAL.
