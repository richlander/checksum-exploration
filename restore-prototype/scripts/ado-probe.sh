#!/bin/bash
# Characterize ckproto-published: connect times, TTFB, redirect, throughput (package already in the feed).
cfg=$(mktemp); chmod 600 $cfg; printf 'user = "ckproto:%s"\n' "$(cat ~/.config/ckproto/ado-pat)" > $cfg
flat=https://pkgs.dev.azure.com/richlander/ad6e39f6-ea63-4efd-8f8d-2fb89f90711d/_packaging/840f6b54-7239-48c8-ab19-62d05f21cb7a/nuget/v3/flat2
echo "ping pkgs.dev.azure.com: $(ping -c5 -q pkgs.dev.azure.com 2>&1 | tail -1)"
for i in 1 2 3; do curl -s -K $cfg -o /dev/null -w "versions list: connect=%{time_connect} tls=%{time_appconnect} ttfb=%{time_starttransfer} total=%{time_total} v%{http_version}\n" $flat/newtonsoft.json/index.json; done
u=$flat/newtonsoft.json/13.0.3/newtonsoft.json.13.0.3.nupkg
for i in 1 2 3; do curl -s -K $cfg -o /dev/null -w "nupkg 303: ttfb=%{time_starttransfer} total=%{time_total}\n" $u; done
loc=$(curl -s -K $cfg -o /dev/null -w '%{redirect_url}' $u); h=$(echo $loc | sed -E 's#https://([^/]+)/.*#\1#')
echo "blob host $h ping: $(ping -c5 -q $h 2>&1 | tail -1)"
curl -s -o /dev/null -w "blob get: connect=%{time_connect} tls=%{time_appconnect} ttfb=%{time_starttransfer} total=%{time_total} v%{http_version}\n" "$loc"
rm -f $cfg
