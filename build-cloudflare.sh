#!/usr/bin/env bash
set -euo pipefail

# Script build tự động trên Cloudflare Pages:
# Build command: bash ./build-cloudflare.sh
# Build output directory: dist/wwwroot
curl -sSL https://dot.net/v1/dotnet-install.sh > dotnet-install.sh
chmod +x dotnet-install.sh
./dotnet-install.sh --channel 10.0 --install-dir ./dotnet
./dotnet/dotnet publish src/Root.Web/Root.Web.csproj -c Release -o dist
cp dist/wwwroot/index.html dist/wwwroot/404.html
