#!/bin/bash
# Builds and runs one set of checks: ./run.sh EngineTests, ItemTests or ConvertTests. On Windows it uses the
# compiler and .NET Framework that Page Saver itself runs on, elsewhere the .NET SDK.
cd "$(dirname "$0")/../src" || exit 1
O=$(mktemp -d); SRC="Core.cs Sheet.cs Library.cs Engine.cs Watch.cs Portable.cs ../test/Fake.cs ../test/$1.cs"
if [ -n "$WINDIR" ]; then
  "$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe" -nologo -codepage:65001 -r:System.IO.Compression.dll -r:System.Xml.Linq.dll -out:"$(cygpath -w "$O")\\t.exe" ${SRC//\//\\} || exit 1   # this old compiler reads .. only with backslashes
  exec "$O/t.exe"
fi
V=$(dotnet --version); D=$(dotnet --list-sdks | grep "^$V " | sed 's/.*\[\(.*\)\]/\1/'); F=$(dotnet --list-runtimes | grep "^Microsoft.NETCore.App ${V%%.*}\." | tail -1); FV=$(echo "$F" | cut -d' ' -f2); R=$(echo "$F" | sed 's/.*\[\(.*\)\]/\1/')/$FV
REFS=$(for f in $R/System*.dll $R/mscorlib.dll $R/netstandard.dll $R/Microsoft.CSharp.dll $R/Microsoft.Win32.Primitives.dll; do case $f in *.Native.dll) ;; *) echo "-r:$f";; esac; done)
dotnet "$D/$V/Roslyn/bincore/csc.dll" -nologo -noconfig -nostdlib+ -langversion:5 $REFS -nowarn:1701,1702 -out:$O/t.dll $SRC || exit 1
echo "{\"runtimeOptions\":{\"tfm\":\"net${V%%.*}.0\",\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$FV\"}}}" > $O/t.runtimeconfig.json
exec dotnet $O/t.dll
