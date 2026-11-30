#!/bin/bash
# PC side (Git Bash): publish linux-x64 at idle priority on 2 cores, package, copy to the Server stage folder and unpack a test copy.
# usage: linux/server/stage.sh <version>      Nothing live on the Server changes; installing is linux/server/50-harp-mxr.sh.
set -e; V=${1:?version}; cd "$(dirname "$0")/../.."; A=.artifacts-pub; P=$A/publish/HarpMxr.Linux/release_linux-x64; ST=$A/stage
cmd //c "start /low /affinity 3 /b /wait dotnet publish linux\HarpMxr.Linux.csproj -c Release -r linux-x64 --self-contained -nologo -v q -m:2 -clp:NoSummary --artifacts-path $(cygpath -w "$PWD/$A")" > $A/publish.log 2>&1 || true
if grep -qE "error" $A/publish.log; then grep -E "error" $A/publish.log | sort -u | head -20; exit 1; fi
rm -rf $ST; mkdir -p $ST/app/server; cp -r $P/. $ST/app/
rm -f $ST/app/*.pdb $ST/app/createdump $ST/app/libmscordaccore.so $ST/app/libmscordbi.so
cp linux/server/launch linux/server/vpad.py linux/server/e2e.sh linux/server/crash-test.sh $ST/app/server/; sed -i 's/\r$//' $ST/app/server/*; echo "$V" > $ST/app/VERSION
tar -C $ST/app -czf $ST/harp-mxr-$V.tar.gz .; (cd $ST && sha256sum harp-mxr-$V.tar.gz > harp-mxr-$V.tar.gz.sha256)
scp -q $ST/harp-mxr-$V.tar.gz $ST/harp-mxr-$V.tar.gz.sha256 ubana-home:harp-mxr-stage/
ssh ubana-home "cd ~/harp-mxr-stage && sha256sum -c --status harp-mxr-$V.tar.gz.sha256 && rm -rf test && mkdir test && nice -n 19 tar -xzf harp-mxr-$V.tar.gz -C test && chmod 755 test/harp-mxr test/server/* && test/harp-mxr --version"
echo "staged $V $(cut -c1-16 $ST/harp-mxr-$V.tar.gz.sha256)"
