#!/bin/bash
# usage: wan.sh STREAMS URL  -> aggregate Mbit/s
n=$1; url=$2; s=$(date +%s.%N)
for i in $(seq $n); do curl -s -o /dev/null -w '%{size_download}\n' "$url" & done > /tmp/wan.$$ ; wait
e=$(date +%s.%N); b=$(paste -sd+ /tmp/wan.$$ | bc); rm /tmp/wan.$$
echo "streams=$n bytes=$b secs=$(echo "$e-$s"|bc) mbit=$(echo "$b*8/($e-$s)/1000000"|bc)"
