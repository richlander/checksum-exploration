#!/bin/bash
# Waits for followup3.sh, then measures the first restore with NuGet's resolver (run-first.sh) on every profile.
# usage: followup4.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
while [ ! -f $scratch/rtt1-end.txt ]; do sleep 30; done
uptime > $scratch/first-start.txt
for profile in none rtt1-1gbit rtt20-1gbit rtt20-100mbit rtt100-20mbit; do
    docker run --rm --network none --cap-add NET_ADMIN -e SERVER=/proto/server-first/Server.dll \
        -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 \
        /scripts/container.sh $profile /scripts/run-first.sh $n small,medium,large \
        tails-whole,tails-selected,union-selected,framework-selected,direct-selected
done
uptime > $scratch/first-end.txt
