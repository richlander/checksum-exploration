#!/bin/bash
# Runs inside the container with the default network, no shaping, against nuget.org.
# Read requests only: plain GETs of published archives (run B) and the stock restore (run A).
# usage: nugetorg.sh ITERATIONS
set -u
n=$1
out=/work/results/nugetorg
mkdir -p $out
export HOME=/tmp/home DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1
mkdir -p $HOME
declare -A target=([small]=template_webapi.csproj [medium]=src/WebApp/WebApp.csproj [large]=backend/Squidex.slnx)
now() { date +%s%N; }
record() { printf '{"profile":"nugetorg","project":"%s","run":"%s","iter":%s,"exit":%s,"wall_ms":%s}\n' "$1" "$2" "$3" "$4" "$(( ($6-$5)/1000000 ))" >> $out/runs.jsonl; }
for i in $(seq $n); do
    for p in small medium large; do
        for r in A B; do
            w=/tmp/w; rm -rf $w; mkdir -p $w
            id=nugetorg-$p-$r-$i
            if [ $r = A ]; then
                cp -r /work/runprojects/$p $w/src
                find $w/src -maxdepth 1 -iname nuget.config -exec sed -i 's#https://localhost:5443/published/v3/index.json#https://api.nuget.org/v3/index.json#' {} \;
                t0=$(now)
                (cd $w/src && NUGET_PACKAGES=$w/pkgs NUGET_HTTP_CACHE_PATH=$w/http dotnet restore ${target[$p]} \
                    -p:NuGetAudit=false -clp:PerformanceSummary > $out/$id.log 2>&1)
                code=$?
            else
                t0=$(now)
                dotnet /proto/client/Client.dll --mode B --base https://api.nuget.org/v3-flatcontainer --feed flat \
                    --inputs /work/inputs/$p --log /work/repack-out/sums/log.sum --cache $w/cache --out $out/$id.json \
                    --sums /work/inputs/$p/packages.published.sum --generate --http 1.1 --parallel 8 > $out/$id.log 2>&1
                code=$?
            fi
            t1=$(now)
            record $p $r $i $code $t0 $t1
            echo "$(date +%T) $id exit=$code ms=$(( (t1-t0)/1000000 )) $(grep -h -m1 'wall=' $out/$id.log)"
            rm -rf $w
        done
    done
done
