#!/bin/bash
# Stock `dotnet restore` of the phase 1 projects through an Azure DevOps feed.
# usage: ado-restore.sh SCRATCH FEED_V3_INDEX LABEL ITER PROJECTS
#   SCRATCH   phase 1 scratch folder (runprojects/, ado/ results)
#   LABEL     e.g. cold or warm, recorded with the result
#   PROJECTS  comma list of small,medium,large
# Reads the PAT from ~/.config/ckproto/ado-pat. It never appears on a command line or in a file
# other than a private env file that is removed on exit. Every restore uses scratch caches.
set -u
scratch=$1 feed=$2 label=$3 iter=$4
IFS=, read -ra projects <<< "$5"
out=$scratch/ado; mkdir -p $out
envf=$(mktemp); chmod 600 $envf; trap 'rm -f $envf' EXIT
printf 'NuGetPackageSourceCredentials_ado=Username=ckproto;Password=%s\n' "$(cat ~/.config/ckproto/ado-pat)" > $envf
declare -A target=([small]=template_webapi.csproj [medium]=src/WebApp/WebApp.csproj [large]=backend/Squidex.slnx)

for p in "${projects[@]}"; do
    id=ado-$label-$p-$iter; w=$(mktemp -d $scratch/ado-work.XXXX)
    cp -r $scratch/runprojects/$p $w/src
    # Point the project's config at the feed, under the source key "ado" (eShop maps packages by key).
    cfg=$(ls $w/src/[Nn]u[Gg]et.config)
    sed -i -E "s#https://localhost:5443/published/v3/index.json#$feed#; s#key=\"nuget(\.org)?\"#key=\"ado\"#g" $cfg
    docker run --rm -u 1000:1000 --env-file $envf -e HOME=/tmp -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
        -e MSBUILDDISABLENODEREUSE=1 -e DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1 \
        -e NUGET_PACKAGES=/w/pkgs -e NUGET_HTTP_CACHE_PATH=/w/http -v $w:/w local/ckproto:1 \
        bash -c "cd /w/src && s=\$(date +%s%N) && dotnet restore ${target[$p]} -p:NuGetAudit=false -v:n -clp:PerformanceSummary > /w/restore.log 2>&1; c=\$?; e=\$(date +%s%N); echo \$c \$(( (e-s)/1000000 )) > /w/result"
    read code wall < $w/result
    cp $w/restore.log $out/$id.log
    python3 - "$w" "$(dirname $0)/../projects/$p" "$id" "$code" "$wall" "$out/runs.jsonl" <<'EOF'
import glob, hashlib, json, os, re, sys
w, proj, run_id, code, wall, runs = sys.argv[1:]
log = open(f"{w}/restore.log", errors="replace").read()
gets = re.findall(r"^\s*GET (\S+)", log, re.M)
kinds = {"index": 0, "versions": 0, "nupkg": 0, "nuspec": 0, "other": 0}
for u in gets:
    u = u.split("?")[0]
    k = "nupkg" if u.endswith(".nupkg") else "nuspec" if u.endswith(".nuspec") else \
        "versions" if u.endswith("/index.json") and "/flat" in u else "index" if u.endswith("index.json") else "other"
    kinds[k] += 1
got = set()
for a in glob.glob(f"{w}/src/**/project.assets.json", recursive=True):
    for key, lib in json.load(open(a))["libraries"].items():
        if lib.get("type") == "package":
            got.add(key.lower().replace("/", " "))
want = set(json.load(open(f"{proj}/ground.json"))["packages"])
sums = {}
for line in open(f"{proj}/packages.published.sum"):
    f = line.split()
    if len(f) == 3 and f[2].startswith("sha512:"): sums[f"{f[0]} {f[1]}"] = f[2][7:]
# Check the archive bytes the feed delivered against the published digests.
mismatch = []
for k in sorted(got):
    i, v = k.split()
    path = f"{w}/pkgs/{i}/{v}/{i}.{v}.nupkg"
    h = hashlib.sha512(open(path, "rb").read()).hexdigest() if os.path.exists(path) else None
    if h != sums.get(k): mismatch.append(k)
missing = sorted(want - got); extra = sorted(got - want)
m = re.search(r"(\d+) ms\s+RestoreTask", log)
rec = {"run_id": run_id, "exit": int(code), "wall_ms": int(wall), "restore_task_ms": int(m.group(1)) if m else None,
       "gets": len(gets), **kinds, "packages": len(got),
       "missing": len(missing), "extra": len(extra), "sha512_mismatch": len(mismatch)}
open(runs, "a").write(json.dumps(rec) + "\n"); print(json.dumps(rec))
if missing: print("missing:", missing[:10])
if extra: print("extra:", extra[:10])
if mismatch: print("sha512 mismatch:", mismatch[:10])
EOF
    rm -rf $w
done
