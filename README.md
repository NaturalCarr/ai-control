# AI Control

AI Control is a small Windows desktop manager for a local AI stack. It gives you one place to start, stop, open, and inspect the services that make up a local text, vision, and video workflow.

## What it manages

- **llama-swap**: the local model router on port `8080`
- **Open WebUI**: the browser chat interface on port `3000`
- **ComfyUI**: image and video generation on port `8188`
- **MCP**: local workspace bridge and configurator
- **Coding agents**: launch OpenCode in WSL, or the installed Codex and Claude Code Windows CLIs, in a selected project folder
- **Local models**: start a model through llama-swap, watch active services, and stop them when finished

The manager is a Windows Forms application. llama-swap and Open WebUI run under WSL2; ComfyUI runs natively on Windows.

## Current model set

The example configuration includes:

- Qwen2.5 Coder 14B
- Qwen3.5 9B Vision
- Qwen3 14B Abliterated Q5_K_M
- Qwen3.8 27B UD-Q3_K_XL

Model weights are deliberately excluded from Git. Download them separately and update the paths in `config/llama-swap-config.example.yaml` for your machine.

## Requirements

- Windows 10 or 11 (64-bit) with .NET Framework 4.8
- WSL2 with an installed Linux distribution. The Windows release requires WSL2 for llama-swap, Open WebUI, MCP, and OpenCode.
- The .NET Framework C# compiler (`csc.exe`) if you're building from source. The release EXE is already built.
- A working llama.cpp build with `llama-server`
- llama-swap
- Python 3.11 or newer for Open WebUI and the helper scripts
- ComfyUI, if image or video generation is needed

## Build and launch

1. Copy [ai-control.settings.example.json](ai-control.settings.example.json) to
   `ai-control.settings.json` next to the executable.
2. Set the distro and folders for your machine. Run `wsl.exe --list --quiet`
   to find the distro name. Leave `WslDistro` blank to use WSL's default.
3. Download the Windows EXE, extract the release ZIP, or run `build.bat` from a source checkout.
4. Start `ai-control.exe`. Restart the manager after editing settings.

| Setting | What to enter |
| --- | --- |
| `WslDistro` | The distro that runs your local AI services and OpenCode. |
| `StackWslPath` | An absolute Linux path containing `llama-swap`, its YAML config, and the `owui-venv` environment. |
| `ComfyUiWindowsPath` | The Windows ComfyUI folder containing `main.py` and `venv`. `%USERPROFILE%` and other environment variables are expanded. |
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

Choose **Coding agents → Launch** and select the CLI you want. Codex and
Claude Code use their existing Windows configuration and sign-in. Install
them separately and make the CLI available on PATH. The Codex launcher starts
its interactive CLI with `--no-daemon`. OpenCode uses the
configured WSL distribution. The shared picker keeps recent project paths under
`%LOCALAPPDATA%\LocalAI`. Removing a recent entry only removes it from the list.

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
- **Local coding.** Point [OpenCode](https://github.com/anomalyco/opencode) at the llama-swap OpenAI-compatible endpoint, `http://localhost:8080/v1`,. Choose a project in AI Control and pick a model ID returned by the router.
- **Image generation.** Open [ComfyUI](https://github.com/Comfy-Org/ComfyUI) from AI Control. Load a built-in text-to-image template, pick a checkpoint you already have, and queue a test image.

## Helper scripts

- `scripts/download_llm_models.py` downloads the Qwen GGUF files into the llama.cpp models folder.
- `scripts/download_video_models.py` downloads the video dependencies used by the configured ComfyUI workflows.
- `scripts/register_owui_models.py` creates or updates the local model presets in Open WebUI.
- `scripts/register_prefill_filter.py` installs the Open WebUI prefill filter.
- `scripts/owui_prefill_filter.py` contains the filter implementation.

## Service controls

Right-click **Stop All** for the exit options. **Stop All, Exit Manager + WSL** checks running WSL distributions for OpenCode and terminal sessions before stopping anything. If it finds one, save your work and close that session, then retry.


The manager uses exact process-name matching when stopping WSL services. This avoids matching the launcher command itself and is safer than broad command-line matching.

The **Open** buttons open the local dashboards:

- llama-swap playground: `http://localhost:8080/ui/#/playground`
- Open WebUI: `http://localhost:3000`
- ComfyUI: `http://localhost:8188`
