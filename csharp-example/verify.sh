#!/usr/bin/env bash
# Run in generate.py's staging directory, with the raw downloads and restore assets.
set -euo pipefail
export LC_ALL=C
mkdir checks
header='# nuget-checksum/v1'

sha2() { sha512sum | cut -d' ' -f1; }
sha3() { openssl dgst -sha3-512 | awk '{print $NF}'; }
compare() {
    echo "$header" > checks/expected
    cat "$1" >> checks/expected
    sort "$1" | sort -cu
    cmp checks/expected "$2"
}

# Repacked archives have the same IDs but deliberately different bytes. Only
# the generator's published inputs are compared with nuget.org.
repacked=false
if [[ ${1:-} == --repacked ]]; then
    repacked=true
    ln -s "$2" archives
    ln -s "$3/packages" packages
    ln -s "$3/packages.sum" packages.sum
fi
total=0
for folder in packages/*/*; do
    id=$(basename "$(dirname "$folder")")
    v=$(basename "$folder")
    target="$id $v"
    archive="archives/$id.$v.nupkg"
    contents="$folder/files.sum"
    extracted="checks/$id.$v"
    h2=$(sha2 < "$archive")
    h3=$(sha3 < "$archive")
    bytes=$(wc -c < "$archive")

    if $repacked; then
        unzip -Z1 "$archive" > checks/order
        [[ $(tail -3 checks/order | head -1) =~ ^[^/]+[.][Nn][Uu][Ss][Pp][Ee][Cc]$ ]]
        [[ $(tail -2 checks/order) == $'dependencies.sum\nfiles.sum' ]]
        [[ $(grep -cxF dependencies.sum checks/order) == 1 ]]
        [[ $(grep -cxF files.sum checks/order) == 1 ]]
        ! grep -qxF .signature.p7s checks/order || exit 1
        unzip -p "$archive" files.sum > checks/embedded
        cmp checks/embedded "$contents"
        contents=checks/embedded
        unzip -p "$archive" dependencies.sum | cmp - "$folder/dependencies.sum"
    else
        unzip -Z1 "$archive" > checks/order
        ! grep -Ex '(dependencies|packages|files)[.]sum' checks/order || exit 1
        registration="https://api.nuget.org/v3/registration5-gz-semver2/$id/$v.json"
        catalog=$(curl -fsSL --retry 3 --compressed "$registration" | jq -er .catalogEntry)
        [[ $catalog == https://api.nuget.org/v3/catalog0/* ]]
        curl -fsSL --retry 3 --compressed "$catalog" -o checks/catalog.json
        jq -e --arg id "$id" --arg v "$v" --argjson size "$bytes" '
            (.id | ascii_downcase) == $id and .version == $v and
            .packageSize == $size and .packageHashAlgorithm == "SHA512"
        ' checks/catalog.json > /dev/null
        jq -er '.created[0:10]' checks/catalog.json > "$extracted.day"
        hex=$(jq -er .packageHash checks/catalog.json | base64 -d | od -An -v -tx1 | tr -d ' \n')
        [[ $hex == "$h2" ]] || { echo "Catalog mismatch: $target" >&2; exit 1; }
    fi

    unzip -Z1 "$archive" | sed -e '/\/$/d' -e '/^files[.]sum$/d' | sort > checks/names
    sort -cu checks/names
    tr 'A-Z' 'a-z' < checks/names | sort | sort -cu
    unzip -q "$archive" -d "$extracted"
    while IFS= read -r entry; do
        file="$extracted/$entry"
        digest2=$(sha2 < "$file")
        digest3=$(sha3 < "$file")
        size=$(wc -c < "$file")
        echo "$target/$entry size:$size"
        echo "$target/$entry sha3-512:$digest3"
        echo "$target/$entry sha512:$digest2"
    done < checks/names > checks/entries
    compare checks/entries "$contents"
    count=$(wc -l < checks/names)
    total=$((total + count))
    $repacked || echo "$target | $count entries OK | catalog SHA-512 and size OK | $catalog"

    c2=$(sha2 < "$contents")
    c3=$(sha3 < "$contents")
    {
        echo "$target size:$bytes"
        echo "$target sha3-512:$h3"
        echo "$target sha512:$h2"
        echo "$target/files.sum sha3-512:$c3"
        echo "$target/files.sum sha512:$c2"
    } > "$extracted.facts"
    echo "size:$bytes sha512:$h2 sha3-512:$h3" > "$extracted.fields"
done
echo "$total entries verified with sha512sum, openssl dgst -sha3-512 and wc -c"

# The actual dependency elements in both nuspecs use one line and bare x.y.z versions.
for deps in packages/*/*/dependencies.sum; do
    id=$(basename "$(dirname "$(dirname "$deps")")")
    v=$(basename "$(dirname "$deps")")
    sed -nE 's/^ *<dependency id="([^"]+)" version="([0-9.]+)".*/\1 \2/p' \
        checks/"$id.$v"/*.nuspec | tr '[:upper:]' '[:lower:]' | sort -t ' ' -k1,1 -k2,2 -u > checks/deps
    while read -r dep version; do
        cat "checks/$dep.$version.facts"
    done < checks/deps > checks/dependency
    compare checks/dependency "$deps"
    $repacked || echo "$deps OK ($(wc -l < checks/deps) dependencies)"
done

if $repacked; then
    while read -r id v; do
        grep -v ' sha3-512:' "checks/$id.$v.facts"
    done < <(awk '$3 ~ /^size:/ {print $1, $2}' packages.sum | sort -k1,1 -k2,2) > checks/project
    compare checks/project packages.sum
    echo "Repacked files.sum, dependencies.sum and packages.sum OK"
    exit 0
fi

jq -r '.libraries | to_entries[] | select(.value.type == "package") | .key | ascii_downcase' \
    project/obj/project.assets.json | tr / " " | sort -t ' ' -k1,1 -k2,2 > checks/graph
: > checks/project
: > checks/commons
: > checks/days
while read -r id v; do
    grep -v ' sha3-512:' "checks/$id.$v.facts" >> checks/project
    cat "checks/$id.$v.day" >> checks/days
    name=$(printf '%s' "$id" | sha2)
    pair=$(printf '%s %s' "$id" "$v" | sha2)
    echo "$name $pair $(cat "checks/$id.$v.fields")" >> checks/commons
done < checks/graph
compare checks/project packages.sum
day=$(sort checks/days | tail -1)
rows=$(wc -l < checks/graph)
{
    echo "nuget-commons-day/v1 5 5 $day $rows"
    sort checks/commons
} | cmp - commons.txt
tail -n +2 commons.txt | sort -cu
echo "packages.sum and commons.txt OK ($(wc -l < checks/graph) packages, including both identifier hashes per row)"
echo 'All files match byte for byte, including required sizes, target order and key order.'

# A wheel RECORD row is the path, sha256= with unpadded URL-safe base64, and the size.
wheel=$(echo archives/*.whl)
unzip -q "$wheel" -d checks/wheel
record=$(echo checks/wheel/*.dist-info/RECORD)
rows=0
while IFS=, read -r path digest size; do
    rows=$((rows + 1))
    if [[ $path == *.dist-info/RECORD ]]; then
        [[ -z $digest && -z $size ]]
        continue
    fi
    actual=$(openssl dgst -sha256 -binary "checks/wheel/$path" | base64 -w0 | tr '+/' '-_' | tr -d '=')
    [[ $digest == "sha256=$actual" ]] || { echo "RECORD digest mismatch: $path" >&2; exit 1; }
    [[ $size == "$(wc -c < "checks/wheel/$path")" ]] || { echo "RECORD size mismatch: $path" >&2; exit 1; }
done < "$record"
unzip -Z1 "$wheel" | sed '/\/$/d' | sort > checks/wheel-names
cut -d, -f1 "$record" | sort | cmp - checks/wheel-names
echo "$(basename "$wheel") RECORD OK ($rows rows, including its own row with no digest or size)"

# Extraction example
cd checks/newtonsoft.json.13.0.3
cp ../../packages/newtonsoft.json/13.0.3/files.sum .
sed -nE 's|^newtonsoft.json 13.0.3/(.*) sha512:([0-9a-f]+)$|\2  \1|p' files.sum | sha512sum -c
