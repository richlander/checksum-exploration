#!/bin/bash
# Runs inside the container (via container.sh), as uid 1000, after the profile is applied.
# usage: run-batch.sh ITERATIONS PROJECTS RUNS
#   PROJECTS: comma list of small,medium,large
#   RUNS: comma list of A,Aresolve,B,Bpub,B11,C,D,E,F,G,H
# Each iteration rotates the order of runs, so drift on the host falls on every run alike.
set -u
iterations=$1
IFS=, read -ra projects <<< "$2"
IFS=, read -ra runs <<< "$3"
out=/work/results/${BATCH:-}$PROFILE
mkdir -p $out /work/seeds /work/fullcache
base=https://localhost:5443
client="dotnet ${CLIENT:-/proto/client/Client.dll}"
declare -A target=([small]=template_webapi.csproj [medium]=src/WebApp/WebApp.csproj [large]=backend/Squidex.slnx)

lo() { cat /sys/class/net/lo/statistics/tx_bytes; }
mark() { curl -s -o /dev/null "$base/control/mark/$1"; }
now() { date +%s%N; }

record() { # project run iter code start end bytes
    printf '{"profile":"%s","project":"%s","run":"%s","iter":%s,"exit":%s,"wall_ms":%s,"lo_bytes":%s,"load":"%s"}\n' \
        "$PROFILE" "$1" "$2" "$3" "$4" "$(( ($6-$5)/1000000 ))" "$7" "$(cut -d' ' -f1 /proc/loadavg)" >> $out/runs.jsonl
}

one() { # project run iter
    local p=$1 r=$2 i=$3 w=/tmp/w code
    rm -rf $w; mkdir -p $w
    local id="$PROFILE-$p-$r-$i"
    case $r in
    A|Aresolve)
        cp -r /work/runprojects/$p $w/src
        local pkgs=$w/pkgs
        if [ $r = Aresolve ]; then
            [ -d /work/fullcache/$p ] || { echo "no full cache for $p"; return; }
            pkgs=/work/fullcache/$p
            # Restore once so obj/ exists; --force below turns off the no-op check.
            (cd $w/src && NUGET_PACKAGES=$pkgs NUGET_HTTP_CACHE_PATH=$w/http dotnet restore ${target[$p]} -p:NuGetAudit=false >/dev/null 2>&1)
        fi
        local force=""; [ $r = Aresolve ] && force=--force
        mark "$id-start"; local b0=$(lo) t0=$(now)
        (cd $w/src && NUGET_PACKAGES=$pkgs NUGET_HTTP_CACHE_PATH=$w/http dotnet restore ${target[$p]} $force \
            -p:NuGetAudit=false -clp:PerformanceSummary > $out/$id.log 2>&1)
        code=$?
        local t1=$(now) b1=$(lo); mark "$id-end"
        record $p $r $i $code $t0 $t1 $((b1-b0))
        if [ $r = A ] && [ ! -d /work/fullcache/$p ] && [ $code = 0 ]; then mv $w/pkgs /work/fullcache/$p; fi
        ;;
    B|Bpub|B11|C|D|E|F|G|H)
        local args="--base $base --feed repacked --inputs /work/inputs/$p --log /work/repack-out/sums/log.sum --cache $w/cache --out $out/$id.json"
        case $r in
            B) args="$args --mode B --sums /work/inputs/$p/packages.sum" ;;
            H) args="$args --mode H --sums /work/inputs/$p/packages.sum" ;;
            B11) args="$args --mode B --sums /work/inputs/$p/packages.sum --http 1.1" ;;
            Bpub) args="--base $base/published/flat --feed flat --inputs /work/inputs/$p --log /work/repack-out/sums/log.sum --cache $w/cache --out $out/$id.json --mode B --sums /work/inputs/$p/packages.published.sum --generate" ;;
            F) [ -d /work/seeds/$p ] || { echo "no seed for $p"; return; }
               cp -a /work/seeds/$p $w/cache
               args="$args --mode F" ;;
            *) args="$args --mode $r" ;;
        esac
        mark "$id-start"; local b0=$(lo) t0=$(now)
        $client $args > $out/$id.log 2>&1
        code=$?
        local t1=$(now) b1=$(lo); mark "$id-end"
        record $p $r $i $code $t0 $t1 $((b1-b0))
        if [ $r = D ] && [ ! -d /work/seeds/$p ] && [ $code = 0 ]; then
            $client --mode seed --inputs /work/inputs/$p --log /work/repack-out/sums/log.sum \
                --sums-dir /work/repack-out/sums --from $w/cache --cache /work/seeds/$p >> $out/seed-$p.log 2>&1
        fi
        ;;
    esac
    echo "$(date +%T) $id exit=$code $(tail -1 $out/$id.json 2>/dev/null | head -c 0)$(grep -h -m1 "wall=" $out/$id.log 2>/dev/null)"
    rm -rf $w
}

for p in "${projects[@]}"; do
    # Iteration 0 builds the full cache for Aresolve and the seed for F. Excluded from results.
    [ -d /work/fullcache/$p ] || one $p A 0
    [ -d /work/seeds/$p ] || one $p D 0
done
for i in $(seq $iterations); do
    n=${#runs[@]}
    for p in "${projects[@]}"; do
        for k in $(seq 0 $((n-1))); do
            one $p ${runs[$(( (k + i - 1) % n ))]} $i
        done
    done
done
