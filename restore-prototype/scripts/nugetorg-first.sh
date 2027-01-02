#!/bin/bash
# Experiment 4: published packages on nuget.org, nothing repacked. Runs inside the container with the default
# network and no shaping. Read requests only.
#   A       stock dotnet restore (signature verification on, as the SDK sets it on Linux)
#   B-N     plain GETs of every archive in packages.sum (phase 1 client, HTTP/1.1, parallelism N)
#   W-N     first restore with NuGet's resolver: central directory and nuspec by range, whole bodies, HTTP/1.1,
#           parallelism N
#   S-N     as W-N, selected files by range (checked against the ZIP CRC-32 only)
#   B2-N, W2-N, S2-N   as B-N, W-N and S-N over HTTP/2, N streams
# usage: nugetorg-first.sh ITERATIONS PROJECTS PARALLELISMS [KINDS]
#   KINDS: comma list of A,B,W,S,B2,W2,S2 (default A,B,W,S)
set -u
n=$1
IFS=, read -ra projects <<< "$2"
IFS=, read -ra pars <<< "$3"
out=/work/results/nugetorg-first
mkdir -p $out
export HOME=/tmp/home DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1
mkdir -p $HOME
declare -A target=([small]=template_webapi.csproj [medium]=src/WebApp/WebApp.csproj [large]=backend/Squidex.slnx)
flat=https://api.nuget.org/v3-flatcontainer
now() { date +%s%N; }

IFS=, read -ra kinds <<< "${4:-A,B,W,S}"
runs=()
for kind in "${kinds[@]}"; do
    if [ $kind = A ]; then runs+=(A); else for k in "${pars[@]}"; do runs+=($kind-$k); done; fi
done

one() { # project run iter
    local p=$1 r=$2 i=$3 w=/tmp/w code t0 t1
    rm -rf $w /tmp/pk; mkdir -p $w
    local id=nugetorg-$p-$r-$i k=${r#*-}
    case $r in
    A)
        cp -r /work/runprojects/$p $w/src
        find $w/src -maxdepth 1 -iname nuget.config -exec sed -i 's#https://localhost:5443/published/v3/index.json#https://api.nuget.org/v3/index.json#' {} \;
        t0=$(now)
        (cd $w/src && NUGET_PACKAGES=$w/pkgs NUGET_HTTP_CACHE_PATH=$w/http dotnet restore ${target[$p]} \
            -p:NuGetAudit=false -clp:PerformanceSummary > $out/$id.log 2>&1)
        code=$? ;;
    B-*|B2-*)
        local http=1.1; [ ${r%%-*} = B2 ] && http=2
        t0=$(now)
        dotnet /proto/client/Client.dll --mode B --base $flat --feed flat --inputs /work/inputs/$p \
            --log /work/repack-out/sums/log.sum --cache $w/cache --out $out/$id.json \
            --sums /work/inputs/$p/packages.published.sum --generate --http $http --parallel $k > $out/$id.log 2>&1
        code=$? ;;
    W-*|S-*|W2-*|S2-*)
        local bodies=whole extra="" http=1.1
        [[ ${r%%-*} == S* ]] && bodies=selected
        [[ ${r%%-*} == *2 ]] && http=2
        [ $i = 1 ] && extra="--keep-assets $out/$id.assets"
        [ $bodies = selected ] && extra="$extra --ground-files /work/inputs/$p/files.json"
        rm -rf $w; cp -r /work/runprojects/$p $w
        t0=$(now)
        DOTNET_NUGET_SIGNATURE_VERIFICATION=true dotnet /proto/firstrestore-pub/FirstRestore.dll \
            --dgspec /work/dgspec/$p.dgspec.json --published $flat --base none --packages /tmp/pk --bodies $bodies \
            --http $http --parallel $k --out $out/$id.json --ground /work/inputs/$p/ground.txt $extra > $out/$id.log 2>&1
        code=$? ;;
    esac
    t1=$(now)
    printf '{"profile":"nugetorg","project":"%s","run":"%s","iter":%s,"exit":%s,"wall_ms":%s}\n' \
        "$p" "$r" "$i" "$code" "$(( (t1-t0)/1000000 ))" >> $out/runs.jsonl
    echo "$(date +%T) $id exit=$code ms=$(( (t1-t0)/1000000 ))"
    rm -rf $w /tmp/pk
}

m=${#runs[@]}
for i in $(seq $n); do
    for p in "${projects[@]}"; do
        for j in $(seq 0 $((m-1))); do one $p ${runs[$(( (j+i) % m ))]} $i; done
    done
done
