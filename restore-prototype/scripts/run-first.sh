#!/bin/bash
# First restore with NuGet's resolver (FirstRestore), for the next round's experiments 1 and 2.
# Runs inside the container (via container.sh), as uid 1000, after the profile is applied.
# usage: run-first.sh ITERATIONS PROJECTS CONFIGS
#   PROJECTS: comma list of small,medium,large
#   CONFIGS:  comma list of
#     tails-whole         no prefetch, whole bodies (union store)
#     tails-selected      no prefetch, selected files
#     union-selected      prefetch every dependencies.sum line, transitive union shape
#     framework-selected  prefetch the nearest framework group, transitive per-framework shape
#     direct-selected     prefetch every dependencies.sum line, direct shape
# Each iteration rotates the order of configs, so drift on the host falls on every config alike.
set -u
iterations=$1
IFS=, read -ra projects <<< "$2"
IFS=, read -ra configs <<< "$3"
out=/work/results/first-$PROFILE
mkdir -p $out
base=https://localhost:5443
tool="dotnet ${FIRSTRESTORE:-/proto/firstrestore/FirstRestore.dll}"

lo() { cat /sys/class/net/lo/statistics/tx_bytes; }
mark() { curl -s -o /dev/null "$base/control/mark/$1"; }
now() { date +%s%N; }

one() { # project config iter
    local p=$1 c=$2 i=$3 w=/tmp/w
    rm -rf $w /tmp/pk; cp -r /work/runprojects/$p $w
    local id="$PROFILE-$p-$c-$i" b=$base pf bodies=selected
    case $c in
        tails-whole) pf=none; bodies=whole ;;
        tails-selected) pf=none ;;
        union-selected) pf=all ;;
        framework-selected) pf=framework; b=$base/v/framework ;;
        direct-selected) pf=all; b=$base/v/direct ;;
        *) echo "unknown config $c"; return ;;
    esac
    local extra=""
    [ $bodies = selected ] && extra="--ground-files /work/inputs/$p/files.json"
    # The first iteration keeps what it needs for checking: the assets files and packages.sum.
    [ $i = 1 ] && extra="$extra --keep-assets $out/$id.assets --sum $out/$id.packages.sum"
    mark "$id-start"; local b0=$(lo) t0=$(now)
    $tool --dgspec /work/dgspec/$p.dgspec.json --base $b --packages /tmp/pk --prefetch $pf --bodies $bodies \
        --out $out/$id.json --ground /work/inputs/$p/ground.txt $extra > $out/$id.log 2>&1
    local code=$? t1=$(now) b1=$(lo); mark "$id-end"
    printf '{"profile":"%s","project":"%s","config":"%s","iter":%s,"exit":%s,"wall_ms":%s,"lo_bytes":%s,"load":"%s"}\n' \
        "$PROFILE" "$p" "$c" "$i" "$code" "$(( (t1-t0)/1000000 ))" "$((b1-b0))" "$(cut -d' ' -f1 /proc/loadavg)" >> $out/runs.jsonl
    echo "$id exit=$code $(( (t1-t0)/1000000 ))ms"
}

n=${#configs[@]}
for i in $(seq $iterations); do
    for p in "${projects[@]}"; do
        for k in $(seq 0 $((n-1))); do
            one $p ${configs[$(( (k+i) % n ))]} $i
        done
    done
done
