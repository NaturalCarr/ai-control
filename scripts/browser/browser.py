"""Serial stdio bridge for the pinned Playwright MCP server."""
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parent
TOOLS = set("""
browser_close browser_resize browser_console_messages browser_handle_dialog
browser_emulate_media browser_find browser_fill_form browser_press_key browser_type
browser_navigate browser_navigate_back browser_take_screenshot browser_snapshot
browser_click browser_drag browser_hover browser_select_option browser_tabs browser_wait_for
""".split())


def start(client, runtime, persistent):
    output = ROOT/"output"/client
    output.mkdir(parents=True, exist_ok=True)
    args = [runtime["node"], str(ROOT/"node_modules/@playwright/mcp/cli.js"),
            "--headless", "--browser", "chromium", "--sandbox", "--output-dir", str(output),
            "--idle-timeout", "600000", "--executable-path", runtime["shell"],
            "--no-webmcp", "--codegen", "none"]
    if persistent:
        profile = ROOT/"profiles"/client
        profile.mkdir(parents=True, exist_ok=True)
        args.extend(["--user-data-dir", str(profile)])
    else:
        args.append("--isolated")
    return subprocess.Popen(args, cwd=output, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                            text=True, encoding="utf-8")


def stop(proc):
    if proc is None:
        return
    proc.stdin.close()
    try:
        proc.wait(timeout=8)
    except subprocess.TimeoutExpired:
        proc.terminate()
        proc.wait(timeout=5)


def emit(msg):
    print(json.dumps(msg), flush=True)


def request(proc, msg):
    proc.stdin.write(json.dumps(msg) + "\n")
    proc.stdin.flush()
    if "id" not in msg:
        return
    for line in proc.stdout:
        reply = json.loads(line)
        if reply.get("id") == msg["id"] and "method" not in reply:
            return reply
        if "method" in reply and "id" not in reply:
            emit(reply)
    raise RuntimeError("Playwright disconnected")


def main(client):
    os.umask(0o077)
    runtime = json.loads((ROOT/"runtime.json").read_text())
    mode = Path(runtime["mode"])
    proc = init = active = None
    try:
        for line in sys.stdin:
            msg = json.loads(line)
            method = msg.get("method")
            if method == "initialize":
                init = msg
            if not init:
                continue
            if method == "tools/call" and msg.get("params", {}).get("name") not in TOOLS:
                emit(dict(jsonrpc="2.0", id=msg.get("id"), error=dict(code=-32602, message="Disabled tool")))
                continue
            try:
                selected = mode.read_text(encoding="utf-8-sig").strip() == "Persistent"
            except (OSError, UnicodeError):
                selected = False
            if proc is None or proc.poll() is not None or (method == "tools/call" and active != selected):
                stop(proc)
                active = selected
                proc = start(client, runtime, active)
                if method != "initialize":
                    request(proc, init)
                    request(proc, dict(jsonrpc="2.0", method="notifications/initialized"))
            reply = request(proc, msg)
            if reply:
                if method == "tools/list" and "result" in reply:
                    result = reply["result"]
                    result["tools"] = [t for t in result["tools"] if t["name"] in TOOLS]
                emit(reply)
    finally:
        stop(proc)


if __name__ == "__main__":
    if len(sys.argv) != 2 or sys.argv[1] not in ("opencode", "hermes", "webui"):
        raise SystemExit("Choose opencode, hermes or webui.")
    main(sys.argv[1])
