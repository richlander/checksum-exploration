#!/bin/bash
# Builds the caches experiment 3 starts from. Runs inside the container (via container.sh none), as uid 1000.
#   /work/common/first-whole/<p>     packages folder after a FirstRestore with whole bodies
#   /work/common/first-selected/<p>  packages folder after a FirstRestore with selected files
#   /work/common/client/<p>          phase 1 client cache after run B from packages.sum
# The stock restore's full cache is /work/fullcache/<p>, from phase 1. Partial caches are cut on the host
# with make-partial.py.
# usage: prepare-common.sh PROJECTS
set -eu
IFS=, read -ra projects <<< "$1"
base=https://localhost:5443
for p in "${projects[@]}"; do
    for b in whole selected; do
        rm -rf /tmp/w /work/common/first-$b/$p; cp -r /work/runprojects/$p /tmp/w
        dotnet /proto/firstrestore3/FirstRestore.dll --dgspec /work/dgspec/$p.dgspec.json --base $base \
            --packages /work/common/first-$b/$p --bodies $b --out /work/common/first-$b-$p.json
    done
    rm -rf /work/common/client/$p
    dotnet /proto/client3/Client.dll --mode B --base $base --feed repacked --inputs /work/inputs/$p \
        --log /work/repack-out/sums/log.sum --cache /work/common/client/$p --out /work/common/client-$p.json \
        --sums /work/inputs/$p/packages.sum
done
