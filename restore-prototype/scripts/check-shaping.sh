#!/bin/bash
# Verifies a network profile: warm-connection round trip and bulk throughput on loopback.
base=https://localhost:5443
small=$base/published/flat/newtonsoft.json/index.json
big=$(ls /work/store/published/flat/magick.net-q8-anycpu/*/*.nupkg | head -1 | sed "s#/work/store/published/flat#$base/published/flat#")
# The second transfer reuses the connection, so its time to first byte is one request round trip.
echo "warm request: $(curl -s -o /dev/null -o /dev/null -w "ttfb_s=%{time_starttransfer}\n" $small $small | tail -1)"
echo "bulk: $(curl -s -o /dev/null -w "bytes=%{size_download} total_s=%{time_total} bytes_per_s=%{speed_download}" $big)"
