# AI Control

AI Control is a small Windows desktop manager for a local AI stack. It gives you one place to start, stop, open, and inspect the services that make up a local text, vision, and video workflow.

## What it manages

- **llama-swap**: the local model router on port `8080`
- **Open WebUI**: the browser chat interface on port `3000`
- **ComfyUI**: image and video generation on port `8188`
- **MCP**: local workspace bridge and configurator
- **Coding agents**: launch OpenCode, Hermes Agent, Codex or Claude Code in a project folder
- **Local models**: start a model through llama-swap, watch active services, and stop them when finished

The manager is a Windows Forms application. llama-swap and Open WebUI run under WSL2; ComfyUI runs natively on Windows.

## Optional headless browser

Give OpenCode, Hermes and Open WebUI a dedicated Chromium browser in WSL.
Choose **Settings → Headless browser → Isolated** for temporary sessions
or **Persistent** to keep site data across launches. Each client has its own
profile. Existing browser sessions switch on their next browser call.

Follow the [Playwright setup guide](scripts/browser/README.md) in the ZIP or
source checkout. The EXE alone only saves the preference. The optional installer
needs Linux Node.js 22, npm and Python 3.10+ and prints client configuration
examples without modifying your existing tool servers.

## Current model set

The example configuration includes:

- Qwen2.5 Coder 14B
- Qwen3.5 9B Vision
- Qwen3 14B Abliterated Q5_K_M
- Qwen3.8 27B UD-Q3_K_XL

Model weights are deliberately excluded from Git. Download them separately and update the paths in `config/llama-swap-config.example.yaml` for your machine.

## Requirements

- Windows 10 or 11 (64-bit) with .NET Framework 4.8
- WSL2 with an installed Linux distribution. The Windows release requires WSL2 for llama-swap, Open WebUI, MCP and any CLI set to WSL.
- The .NET Framework C# compiler (`csc.exe`) if you're building from source. The release EXE is already built.
- A working llama.cpp build with `llama-server`
- llama-swap
- Python 3.11 or newer for Open WebUI and the helper scripts
- ComfyUI, if image or video generation is needed

## Build and launch

1. Extract the Windows ZIP or download the EXE and the settings template. For a source build, run `build.bat`.
2. Copy [ai-control.settings.example.json](ai-control.settings.example.json) to
   `ai-control.settings.json` next to the executable.
3. Set the distro and folders for your machine. Run `wsl.exe --list --quiet`
   to find the distro name. Leave `WslDistro` blank to use WSL's default.
4. Start `ai-control.exe`. Restart the manager after editing settings.

| Setting | What to enter |
| --- | --- |
| `WslDistro` | The distro that runs your local AI services and WSL agents. |
| `StackWslPath` | An absolute Linux path containing `llama-swap`, its YAML config, and the `owui-venv` environment. |
| `ComfyUiWindowsPath` | The Windows ComfyUI folder containing `main.py` and `venv`. `%USERPROFILE%` and other environment variables are expanded. |
| `HermesWslExecutable` | `hermes` by default. Set an absolute Linux executable path for a nonstandard installation. |
| `OpenCodeWslExecutable` | `opencode` if it is on the distro's non-interactive PATH, or the absolute Linux path to its executable. |
| `McpWindowsShare` | Optional UNC share for existing MCP setups. Leave it blank if the MCP files are already accessible. |
| `McpWslMountPoint` | The Linux mount point for that optional share. |

AI Control starts services you already installed. For MCP, the stack folder
also needs your `mcp_configurator.py`, `mcp-readonly.json`, and the wrapper
script if you use model wrapping. The public bundle doesn't include a
preconfigured MCP bridge. The main services bind to loopback, and Open WebUI
uses its normal authentication settings.

The window and tray use the included excavator rendition. See
[Icon status](docs/icon-status.md) for how the status colors work.

## Launch a coding agent

Choose **Coding agents → Launch**, select an agent and pick a project folder.
The menu and project picker show the selected host. Use the gear next to
**Reload All** to change it under **Coding agents** or to open individual logs.

| Agent | Default host | What to install |
| --- | --- | --- |
| OpenCode | WSL | OpenCode CLI in your selected distribution |
| Hermes Agent | WSL | [Hermes Agent](https://github.com/NousResearch/hermes-agent) in that distribution |
| Codex | PowerShell | Codex CLI for Windows |
| Claude Code | PowerShell | Claude Code CLI for Windows |

Install each CLI on the host you select. The Windows launcher checks PATH,
the user’s `.local\bin` folder and the npm application folder. Codex runs
with `--no-daemon` in PowerShell. WSL launches use your selected distribution
and include `~/.local/bin` and `~/.opencode/bin` on PATH.

To use Hermes with llama-swap, configure Hermes to use
`http://127.0.0.1:8080/v1` with the exact ID and context length of a model
served by your router. Hermes uses its own model, credentials and tool
settings. AI Control opens the CLI on demand.

Host choices and recent projects stay under `%LOCALAPPDATA%\LocalAI`.
Removing a project from the list leaves its files in place.

### Start a backend with a coding agent

Choose **Startup** beside **Launch**, or open **Settings → Agent startup**.
Check **All coding agents** to enable every row. Clear it to disable every
row. A dash means some agents are enabled. The arrow shows or hides their
individual settings. The top dropdown sets every backend at once. Changing
the checkbox keeps those backend choices.

For example, select llama-swap for OpenCode and Ollama for Hermes, check
those two rows, and choose **Save**. Codex and Claude Code can still open
without starting a server. All four rows start unchecked. Settings live in
`%LOCALAPPDATA%\LocalAI\agent-startup.json`.

| Backend | What the manager checks |
| --- | --- |
| llama-swap | Uses the existing WSL launcher and checks `/running` on port 8080. |
| Ollama | Checks `/api/version` on port 11434. Starts `ollama.exe serve` on Windows if needed. |
| Custom | Runs a local executable with the arguments you supply. A successful HTTP response from the specified loopback URL signals readiness. |

**Configure custom** sets one shared executable, argument list and health URL.
For a WSL server choose `wsl.exe` and supply arguments such as
`-d Ubuntu --exec /usr/local/bin/server`. Use a health endpoint reachable
from Windows, such as `http://127.0.0.1:8000/health`. Keep credentials out
of the arguments and URL. Settings are stored in plain text.

Startup runs after you pick a folder. The manager reuses a healthy server
and waits up to about a minute for a new one. **Cancel** skips the agent
launch and leaves the server running. If the check fails, you can open the
agent anyway. Configure each CLI's provider, endpoint and model separately.
**Stop All** covers the four dashboard services. Manage Ollama and custom
servers separately.

## First-time setup

1. Copy `config/llama-swap-config.example.yaml` to the location used by llama-swap.
2. Replace the example model paths with real GGUF paths.
3. Start llama-swap and confirm `http://localhost:8080/v1/models` responds.
4. Create the Open WebUI Python environment and install Open WebUI.
5. Optional. Set `OWUI_API_KEY` to an Open WebUI admin API key, then run `scripts/register_owui_models.py` to register the example model presets.
6. Install the ComfyUI custom nodes listed by the video downloader if video generation is enabled.

The download scripts default to folders under your Windows profile. Set
`AI_CONTROL_MODELS_DIR` or `COMFYUI_MODELS_DIR` to change their destinations.
The helper scripts use public Hugging Face repositories by default. Set `HF_TOKEN` only when a repository requires authentication.

## Example setups

- **Local chat.** Serve a GGUF with [llama.cpp](https://github.com/ggml-org/llama.cpp), route it through [llama-swap](https://github.com/mostlygeek/llama-swap), then open the playground from AI Control. Start with the [example router config](config/llama-swap-config.example.yaml). To check the API, run `curl.exe http://localhost:8080/v1/models`.
- **Local coding.** Point [OpenCode](https://github.com/anomalyco/opencode) at the llama-swap OpenAI-compatible endpoint, `http://localhost:8080/v1`. Choose a project in AI Control and pick a model ID returned by the router.
- **Image generation.** Open [ComfyUI](https://github.com/Comfy-Org/ComfyUI) from AI Control. Load a built-in text-to-image template, pick a checkpoint you already have, and queue a test image.

## Helper scripts

- `scripts/download_llm_models.py` downloads the Qwen GGUF files into the llama.cpp models folder.
- `scripts/download_video_models.py` downloads the video dependencies used by the configured ComfyUI workflows.
- `scripts/register_owui_models.py` creates or updates the local model presets in Open WebUI.
- `scripts/register_prefill_filter.py` installs the Open WebUI prefill filter.
- `scripts/owui_prefill_filter.py` contains the filter implementation.

## Service controls

Right-click **Stop All** to choose what stays running.

| Action | Effect |
| --- | --- |
| Stop All | Stop managed services and keep the manager open. |
| Stop All & Exit Manager | Stop managed services and close AI Control. |
| Stop All, Exit Manager + WSL | Check for open WSL sessions and ask before shutting down every distribution. |
| Exit Manager | Close the window and tray icon. Leave services, agent terminals and WSL running. |

Drag the header beside **Services** to move the window. Minimize and **X**
both hide the manager in the tray. Double-click the excavator to restore it.
The tray’s **Exit** does the same thing as **Exit Manager**.

Keep the backend your agent uses running while the session is active.
AI Control checks llama-swap’s `/running` response so another listener on
port 8080 won’t appear as a running model router.

The manager uses exact process-name matching when stopping WSL services. This avoids matching the launcher command itself and is safer than broad command-line matching.

The **Open** buttons open the local dashboards:

- llama-swap playground: `http://localhost:8080/ui/#/playground`
- Open WebUI: `http://localhost:3000`
- ComfyUI: `http://localhost:8188`
