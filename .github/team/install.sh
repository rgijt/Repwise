#!/usr/bin/env bash
# Prepares the GitHub machine so the team can build, test and run Repwise.
# Stack: .NET 10 Blazor WebAssembly + Tailwind CSS v4 (npm, in src/Repwise.Web).
set -euo pipefail

# .NET 10 SDK (ubuntu-latest may not ship it). Same channel as deploy.yml.
DOTNET_ROOT="$HOME/.dotnet"
curl -sSL https://dot.net/v1/dotnet-install.sh -o "$RUNNER_TEMP/dotnet-install.sh"
bash "$RUNNER_TEMP/dotnet-install.sh" --channel 10.0 --install-dir "$DOTNET_ROOT"
export PATH="$DOTNET_ROOT:$PATH"
{
  echo "DOTNET_ROOT=$DOTNET_ROOT"
  echo "DOTNET_CLI_TELEMETRY_OPTOUT=1"
  echo "DOTNET_NOLOGO=1"
} >> "${GITHUB_ENV:-/dev/null}"
echo "$DOTNET_ROOT" >> "${GITHUB_PATH:-/dev/null}"
dotnet --info | head -n 20

# Tailwind CLI, used by the Repwise.Web build.
(cd src/Repwise.Web && npm ci)

# Restore and build once, so the agents start from a working tree.
dotnet restore
dotnet build --no-restore

# A browser for the tester, so it can use the app and take screenshots.
# Run the app with: dotnet run --project src/Repwise.Web  (http://localhost:5076)
npm install -g playwright
playwright install --with-deps chromium
echo "NODE_PATH=$(npm root -g)" >> "${GITHUB_ENV:-/dev/null}"
