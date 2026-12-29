#!/usr/bin/env bash
# Run in generate.py's staging directory, with the raw downloads and restore assets.
set -euo pipefail
export LC_ALL=C
mkdir checks
header='# nuget-checksum-v1'

sha2() { sha512sum | cut -d' ' -f1; }
sha3() { openssl dgst -sha3-512 | awk '{print $NF}'; }
compare() {
    echo "$header" > checks/expected
    sort "$1" >> checks/expected
    tail -n +2 checks/expected | sort -cu
    cmp checks/expected "$2"
}

total=0
for folder in packages/*/*; do
    id=$(basename "$(dirname "$folder")")
    v=$(basename "$folder")
    target="$id $v"
    archive="archives/$id.$v.nupkg"
    contents="$folder/package.contents.sum"
    extracted="checks/$id.$v"
    h2=$(sha2 < "$archive")
    h3=$(sha3 < "$archive")
    bytes=$(wc -c < "$archive")

    registration="https://api.nuget.org/v3/registration5-gz-semver2/$id/$v.json"
    catalog=$(curl -fsSL --retry 3 --compressed "$registration" | jq -er .catalogEntry)
    [[ $catalog == https://api.nuget.org/v3/catalog0/* ]]
    curl -fsSL --retry 3 --compressed "$catalog" -o checks/catalog.json
    jq -e --arg id "$id" --arg v "$v" --argjson size "$bytes" '
        (.id | ascii_downcase) == $id and .version == $v and
        .packageSize == $size and .packageHashAlgorithm == "SHA512"
    ' checks/catalog.json > /dev/null
    hex=$(jq -er .packageHash checks/catalog.json | base64 -d | od -An -v -tx1 | tr -d ' \n')
    [[ $hex == "$h2" ]] || { echo "Catalog mismatch: $target" >&2; exit 1; }

    unzip -Z1 "$archive" > checks/names
    sort checks/names | sort -cu
    unzip -q "$archive" -d "$extracted"
    while IFS= read -r entry; do
        file="$extracted/$entry"
        digest2=$(sha2 < "$file")
        digest3=$(sha3 < "$file")
        size=$(wc -c < "$file")
        echo "$target/$entry sha2-512:$digest2"
        echo "$target/$entry sha3-512:$digest3"
        echo "$target/$entry size:$size"
    done < checks/names > checks/entries
    compare checks/entries "$contents"
    count=$(wc -l < checks/names)
    total=$((total + count))
    echo "$target | $count entries OK | catalog SHA-512 and size OK | $catalog"

    c2=$(sha2 < "$contents")
    c3=$(sha3 < "$contents")
    {
        echo "$target sha2-512:$h2"
        echo "$target sha3-512:$h3"
        echo "$target size:$bytes"
        echo "$target/package.contents.sum sha2-512:$c2"
        echo "$target/package.contents.sum sha3-512:$c3"
    } > "$extracted.facts"
    echo "size:$bytes sha2-512:$h2 sha3-512:$h3" > "$extracted.fields"
done
echo "$total entries verified with sha512sum, openssl dgst -sha3-512 and wc -c"

# The actual dependency elements in both nuspecs use one line and bare x.y.z versions.
for deps in packages/*/*/package.dependencies.sum; do
    id=$(basename "$(dirname "$(dirname "$deps")")")
    v=$(basename "$(dirname "$deps")")
    sed -nE 's/^ *<dependency id="([^"]+)" version="([0-9.]+)".*/\1.\2/p' \
        checks/"$id.$v"/*.nuspec | tr '[:upper:]' '[:lower:]' | sort -u > checks/deps
    while IFS= read -r key; do
        cat "checks/$key.facts"
    done < checks/deps > checks/dependency
    compare checks/dependency "$deps"
    echo "$deps OK ($(wc -l < checks/deps) dependencies)"
done

jq -r '.libraries | to_entries[] | select(.value.type == "package") | .key | ascii_downcase' \
    project/obj/project.assets.json > checks/graph
: > checks/project
: > checks/commons
while IFS=/ read -r id v; do
    grep -v ' sha3-512:' "checks/$id.$v.facts" >> checks/project
    name=$(printf '%s' "$id" | sha2)
    pair=$(printf '%s %s' "$id" "$v" | sha2)
    echo "$name $pair $(cat "checks/$id.$v.fields")" >> checks/commons
done < checks/graph
compare checks/project project.sum
sort checks/commons | cmp - commons.txt
sort -cu commons.txt
echo "project.sum and commons.txt OK ($(wc -l < checks/graph) packages, including both identifier hashes per row)"
echo 'All files match byte for byte, with strictly increasing data lines.'

# Extraction example
cd checks/newtonsoft.json.13.0.3
sed -nE 's|^newtonsoft.json 13.0.3/(.*) sha2-512:([0-9a-f]+)$|\2  \1|p' ../../packages/newtonsoft.json/13.0.3/package.contents.sum | sha512sum -c
