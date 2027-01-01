# Headless browser setup

This optional WSL integration gives OpenCode, Hermes and Open WebUI a separate Chromium profile each. It does not attach to your desktop browser. The Windows menu saves a preference. Install the bridge once per WSL user and register it in the clients you use.

## Install in WSL

Use your regular Linux account with Python 3.10+, Linux Node.js 22, npm, Windows interop and Chromium's system dependencies. From the extracted ZIP or repository root in WSL, run

~~~sh
python3 scripts/browser/install.py
~~~

The installer downloads the locked Microsoft Playwright MCP package and its matching Chromium headless shell. It writes to `~/.local/share/ai-control/browser` and prints three registration snippets. Rerunning it updates dependencies in place. Close connected clients before upgrading. Keep the sandbox enabled. If Chromium reports missing system libraries, use the installed Playwright CLI to install them on a supported distro.

If Windows interop is disabled, pass `--mode-file` with the full WSL path to your Windows `%LOCALAPPDATA%\LocalAI\browser-mode.txt`. The file is created when you select a mode. The installer also accepts an empty `--directory` for a separate installation.

## Connect clients

Merge only the printed **playwright** entry into each indicated section, preserving your current servers. The installer leaves client configuration untouched.

- **OpenCode v2** — add the opencode entry under `mcp.servers` in `~/.config/opencode/opencode.json`. Run `opencode reload` and `opencode mcp list`.
- **Hermes** — use the hermes entry under `mcp_servers` in `~/.hermes/config.yaml`, or run the following for the default location. Verify with `hermes mcp test playwright`.

~~~sh
hermes mcp add playwright -- /usr/bin/python3 "$HOME/.local/share/ai-control/browser/browser.py" hermes
~~~

- **Open WebUI** — add the webui entry under `mcpServers` in your stack's `mcp-readonly.json`. Start your existing mcpo bridge and add an OpenAPI tool server named Playwright Browser with URL `http://127.0.0.1:8787/playwright` and spec path `openapi.json`. Select it in chat. This assumes mcpo and Open WebUI share the same network namespace. The ZIP does not include mcpo or a workspace server. For a standalone browser-only bridge, put the webui entry inside a JSON object under `mcpServers` and run `mcpo --host 127.0.0.1 --port 8787 --config mcp-readonly.json` instead of running a second bridge on that port.

## Using the browser

Choose **Settings → Headless browser**. Switching modes closes the previous browser on the next browser call. Finish active work first.

- **Isolated** is the default. Browser storage lasts until browser_close, disconnect or ten minutes of inactivity. A new chat can reuse an existing connection.
- **Persistent** keeps cookies and site storage under `profiles/<client>`. Switching back to Isolated preserves those files. Use one persistent connection per client at a time.

Screenshots and downloads can remain under `output/<client>` in either mode. Keep the runtime directory private. Each app shares its browser across users who can invoke that connection. Use a trusted, local-only setup. Avoid sensitive logins in shared tools. The bridge permits 19 tools including navigation, snapshots and screenshots. It excludes file uploads and the unsafe code runner. It does not enforce confirmation for purchases, submissions or messages.
