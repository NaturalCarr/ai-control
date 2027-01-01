"""Install a private Playwright MCP runtime and print client configuration snippets."""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

source = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument("--directory", type=Path, default=Path.home()/".local/share/ai-control/browser")
parser.add_argument("--mode-file", type=Path, help="WSL path to LocalAI/browser-mode.txt")
args = parser.parse_args()
root = args.directory.expanduser().resolve()
mode = args.mode_file
if not mode:
    win = subprocess.check_output([
        "powershell.exe", "-NoProfile", "-NonInteractive", "-Command",
        "[Console]::OutputEncoding=[Text.Encoding]::UTF8; [Environment]::GetFolderPath('LocalApplicationData')"
    ], encoding="utf-8").strip()
    mode = Path(subprocess.check_output(["wslpath", "-u", win], text=True).strip())/"LocalAI/browser-mode.txt"
node = shutil.which("node")
if not node or not shutil.which("npm"):
    raise SystemExit("Install Node.js and npm in WSL first.")
os.umask(0o077)
marker = root/"runtime.json"
if root.exists() and any(root.iterdir()) and not (marker.is_file() and
        json.loads(marker.read_text()).get("app") == "ai-control-browser"):
    raise SystemExit("Choose an empty --directory or a previous AI Control browser installation.")
root.mkdir(parents=True, exist_ok=True)
for name in ("package.json", "package-lock.json", "browser.py"):
    shutil.copyfile(source/name, root/name)
subprocess.run(["npm", "ci", "--ignore-scripts", "--no-audit", "--no-fund"], cwd=root, check=True)
install = [node, "node_modules/playwright/cli.js", "install", "chromium", "--only-shell"]
subprocess.run(install, cwd=root, check=True)
info = subprocess.check_output(install + ["--dry-run"], cwd=root, text=True)
locations = re.findall(r"Install location:\s+(.+)", info)
shells = [p for folder in locations for p in Path(folder.strip()).rglob("chrome-headless-shell")
          if p.is_file() and os.access(p, os.X_OK)]
if len(shells) != 1:
    raise SystemExit("Unable to find a unique Chromium headless shell in the installed browser directories.")
marker.write_text(json.dumps(dict(app="ai-control-browser", node=node, shell=str(shells[0]),
                                  mode=str(mode.resolve())), indent=2))
print("Mode file:", mode)
for client in ("opencode", "hermes", "webui"):
    argv = [str(root/"browser.py"), client]
    entry = (dict(type="local", command=["/usr/bin/python3", *argv]) if client=="opencode"
             else dict(command="/usr/bin/python3", args=argv))
    print(client, json.dumps({"playwright": entry}))
