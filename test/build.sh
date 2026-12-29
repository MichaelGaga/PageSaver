#!/bin/bash
# Builds PageSaver.exe on Windows with its own compiler: ./build.sh OUT.exe [version] [-define:TEST]
cd "$(dirname "$0")/../src" || exit 1
CSC="$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe"; APP=App.cs
if [ -n "$2" ]; then APP="$(mktemp -d)/App.cs"; sed "s/\(AssemblyVersion\|AssemblyFileVersion\)(\"[0-9.]*\")/\1(\"$2.0.0\")/" App.cs > "$APP"; APP=$(cygpath -w "$APP"); fi
"$CSC" -nologo $3 @build.rsp -out:"$(cygpath -w "$1")" Core.cs Sheet.cs Library.cs Engine.cs Watch.cs Portable.cs Update.cs Api.cs Browser.cs Parts.cs Ui.cs "$APP"
