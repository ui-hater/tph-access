#!/bin/bash
# Makes dist/TphAccess-<version>.zip: mod, NVDA client and BepInEx, ready to extract into the game folder.
set -e
cd "$(dirname "$0")"
GAME="${GAME:-/c/Program Files (x86)/Steam/steamapps/common/TPH}"
V=$(sed -n 's/.*BepInPlugin([^)]*"\([0-9][0-9.]*\)").*/\1/p' src/Plugin.cs | head -1)
[ -n "$V" ] || { echo "version not found in Plugin.cs"; exit 1; }
rm -rf dist/stage; P=dist/stage/BepInEx/plugins/TphAccess; mkdir -p "$P" dist/stage/BepInEx/core dist/build
# No debug info: it would contain the paths of this computer.
dotnet build src/TphAccess.csproj -c Release --no-restore --no-incremental -p:DebugType=none -p:OutDir="$(cygpath -m "$PWD")/dist/build/" -v q -nologo
cp dist/build/TphAccess.dll lib/nvda/nvdaControllerClient.dll "$P/"
cp lib/nvda/license.txt "$P/nvdaControllerClient-license.txt"
cp "$GAME"/BepInEx/core/* dist/stage/BepInEx/core/
cp "$GAME/winhttp.dll" "$GAME/doorstop_config.ini" "$GAME/.doorstop_version" dist/stage/
cp README.md dist/stage/TphAccess-README.md
rm -f "dist/TphAccess-$V.zip"
(cd dist/stage && /c/Windows/System32/tar.exe -a -c -f "../TphAccess-$V.zip" BepInEx winhttp.dll doorstop_config.ini .doorstop_version TphAccess-README.md)
rm -rf dist/stage dist/build
ls -la "dist/TphAccess-$V.zip"
