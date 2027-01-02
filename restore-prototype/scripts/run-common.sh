#!/bin/bash
# Experiment 3, the common cases. Runs inside the container (via container.sh), as uid 1000.
# usage: run-common.sh ITERATIONS PROJECTS
# For each project p (medium, large):
#   add, bump (variants runprojects/<p>-add, <p>-bump, when present): the project changed; the cache is full
#     A-<v>   stock restore with the full cache
#     W-<v>   FirstRestore, whole bodies, from the packages folder of a whole-body FirstRestore of <p>
#     S-<v>   FirstRestore, selected files, from the packages folder of a selected-file FirstRestore of <p>
#   c50, c90: a CI machine holds 50% or 90% of the packages; packages.sum is complete
#     A-cNN   stock restore with the partial cache, no obj/
#     B-cNN   phase 1 client, whole archives for what's missing from packages.sum
#     H-cNN   phase 1 client, size policy and selected files for what's missing
#   noop: nothing changed; the cache is full
#     A-noop  stock restore after a restore of the same project (its no-op check)
#     N-noop  hash packages.sum, compare with the stored hash, look up one record
# Working caches are copies under /work/tmp, so the seeds are never written to.
set -u
iterations=$1
IFS=, read -ra projects <<< "$2"
out=/work/results/common-$PROFILE
mkdir -p $out
base=https://localhost:5443
declare -A target=([small]=template_webapi.csproj [medium]=src/WebApp/WebApp.csproj [large]=backend/Squidex.slnx)
tmp=/work/tmp/$PROFILE

lo() { cat /sys/class/net/lo/statistics/tx_bytes; }
mark() { curl -s -o /dev/null "$base/control/mark/$1"; }
now() { date +%s%N; }
stock() { # dir project log [extra]
    (cd $1 && NUGET_PACKAGES=$tmp/pkgs NUGET_HTTP_CACHE_PATH=$tmp/http dotnet restore ${target[$2]} \
        -p:NuGetAudit=false -clp:PerformanceSummary ${4:-} > $3 2>&1)
}

one() { # project run iter
    local p=$1 r=$2 i=$3 code
    local id="$PROFILE-$p-$r-$i" v=$p scenario=${r#*-}
    rm -rf $tmp /tmp/w; mkdir -p $tmp
    case $scenario in add|bump) v=$p-$scenario ;; esac
    case $r in
        A-add|A-bump|A-noop) cp -r /work/fullcache/$p $tmp/pkgs ;;
        A-c*) cp -r /work/common/stock-$scenario/$p $tmp/pkgs ;;
        W-*) cp -r /work/common/first-whole/$p $tmp/pkgs ;;
        S-*) cp -r /work/common/first-selected/$p $tmp/pkgs ;;
        B-*|H-*) cp -r /work/common/client-$scenario/$p $tmp/cache ;;
    esac
    cp -r /work/runprojects/$v /tmp/w
    if [ $r = A-noop ]; then stock /tmp/w $p $out/$id.prep.log; fi
    if [ $r = N-noop ]; then
        cp /work/inputs/$p/packages.sum $tmp/packages.sum
        dotnet /proto/firstrestore3/FirstRestore.dll --noop-check $tmp/packages.sum --base $base --out $tmp/prep.json > /dev/null
    fi
    mark "$id-start"; local b0=$(lo) t0=$(now)
    case $r in
        A-*) stock /tmp/w $p $out/$id.log ;;
        W-*|S-*)
            local bodies=whole; [ ${r%%-*} = S ] && bodies=selected
            local extra=""; [ $i = 1 ] && extra="--keep-assets $out/$id.assets"
            dotnet /proto/firstrestore3/FirstRestore.dll --dgspec /work/dgspec/$v.dgspec.json --base $base \
                --packages $tmp/pkgs --bodies $bodies --out $out/$id.json $extra > $out/$id.log 2>&1 ;;
        B-*|H-*)
            dotnet /proto/client3/Client.dll --mode ${r%%-*} --base $base --feed repacked --inputs /work/inputs/$p \
                --log /work/repack-out/sums/log.sum --cache $tmp/cache --out $out/$id.json \
                --sums /work/inputs/$p/packages.sum > $out/$id.log 2>&1 ;;
        N-noop)
            dotnet /proto/firstrestore3/FirstRestore.dll --noop-check $tmp/packages.sum --base $base --out $out/$id.json > $out/$id.log 2>&1 ;;
    esac
    code=$?
    local t1=$(now) b1=$(lo); mark "$id-end"
    # The first iteration keeps stock's assets for the changed projects, to check FirstRestore's against.
    if [ $i = 1 ] && [[ $r == A-add || $r == A-bump ]]; then
        mkdir -p $out/$id.assets
        (cd /tmp/w && find . -name project.assets.json -exec cp --parents {} $out/$id.assets/ \;)
    fi
    printf '{"profile":"%s","project":"%s","run":"%s","iter":%s,"exit":%s,"wall_ms":%s,"lo_bytes":%s,"load":"%s"}\n' \
        "$PROFILE" "$p" "$r" "$i" "$code" "$(( (t1-t0)/1000000 ))" "$((b1-b0))" "$(cut -d' ' -f1 /proc/loadavg)" >> $out/runs.jsonl
    echo "$(date +%T) $id exit=$code $(( (t1-t0)/1000000 ))ms"
    rm -rf $tmp /tmp/w
}

for i in $(seq $iterations); do
    for p in "${projects[@]}"; do
        runs=()
        for s in add bump; do [ -d /work/runprojects/$p-$s ] && runs+=(A-$s W-$s S-$s); done
        runs+=(A-c50 B-c50 H-c50 A-c90 B-c90 H-c90 A-noop N-noop)
        n=${#runs[@]}
        for k in $(seq 0 $((n-1))); do one $p ${runs[$(( (k+i) % n ))]} $i; done
    done
done
