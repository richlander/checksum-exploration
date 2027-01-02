#!/bin/bash
# Container entry point. Runs with --network none, so the feed is reachable on loopback only.
# usage: container.sh PROFILE COMMAND [ARGS...]
#   PROFILE: none | rtt1-1gbit | rtt20-1gbit | rtt20-100mbit | rtt100-20mbit
# Expects /work (scratch) with certs/, store/ (or STORE=...), and the built server in /proto/server.
set -euo pipefail
profile=$1; shift

cp /work/certs/ca.crt /etc/pki/ca-trust/source/anchors/ckproto-test-ca.crt
update-ca-trust
ip link set lo up
ip link set lo mtu 1500
# Loopback carries both directions, so each direction gets half the round trip.
# The rate applies to the sum of both directions; requests and ACKs are small.
case $profile in
    none) ;;
    rtt1-1gbit) tc qdisc add dev lo root netem delay 500us rate 1gbit limit 100000 ;;
    rtt20-1gbit) tc qdisc add dev lo root netem delay 10ms rate 1gbit limit 100000 ;;
    rtt20-100mbit) tc qdisc add dev lo root netem delay 10ms rate 100mbit limit 10000 ;;
    rtt100-20mbit) tc qdisc add dev lo root netem delay 50ms rate 20mbit limit 10000 ;;
    *) echo "unknown profile $profile"; exit 2 ;;
esac

export HOME=/tmp/home DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
       MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1 PROFILE=$profile
mkdir -p $HOME /work/logs && chown 1000:1000 $HOME /work/logs
as_user() { setpriv --reuid=1000 --regid=1000 --clear-groups "$@"; }
as_user dotnet ${SERVER:-/proto/server/Server.dll} 5443 /work/certs/server.crt /work/certs/server.key ${STORE:-/work/store} \
    /work/logs/server-$profile-$(date +%s).jsonl &
server=$!
for i in $(seq 100); do
    curl -sf -o /dev/null https://localhost:5443/published/v3/index.json && break
    sleep 0.1
done
as_user "$@"
code=$?
kill $server
exit $code
