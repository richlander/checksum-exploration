#!/bin/bash
# Waits for followup.sh, then measures the size-policy runs G and H with B and E as paired controls.
# usage: followup2.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
while [ ! -f $scratch/nugetorg-end.txt ]; do sleep 30; done
for profile in none rtt20-1gbit rtt20-100mbit rtt100-20mbit; do
    docker run --rm --network none --cap-add NET_ADMIN -e BATCH=policy- -e CLIENT=/proto/client2/Client.dll \
        -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 \
        /scripts/container.sh $profile /scripts/run-batch.sh $n small,medium,large B,E,G,H
done
uptime > $scratch/policy-end.txt
