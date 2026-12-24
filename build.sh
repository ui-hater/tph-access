#!/bin/sh
# Incremental build; run "dotnet restore src/TphAccess.csproj" once first.
cd "$(dirname "$0")" && dotnet build src/TphAccess.csproj -c Release --no-restore -v q -nologo 2>&1 | grep -E 'error|Elapsed' | sort -u | cut -c1-240 | head -40
