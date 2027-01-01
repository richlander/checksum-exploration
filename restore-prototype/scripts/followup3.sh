#!/bin/bash
# Waits for followup2.sh, then measures the 1 ms, 1 Gbit/s profile: main runs, then size-policy runs.
# usage: followup3.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
while [ ! -f $scratch/policy-end.txt ]; do sleep 30; done
run() { docker run --rm --network none --cap-add NET_ADMIN "$@"; }
run -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 \
    /scripts/container.sh rtt1-1gbit /scripts/check-shaping.sh > $scratch/shaping-rtt1-1gbit.txt 2>&1
run -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 \
    /scripts/container.sh rtt1-1gbit /scripts/run-batch.sh $n small,medium,large A,B,Bpub,B11,C,D,E,F
run -e BATCH=policy- -e CLIENT=/proto/client2/Client.dll -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro \
    local/ckproto:1 /scripts/container.sh rtt1-1gbit /scripts/run-batch.sh $n small,medium,large B,E,G,H
uptime > $scratch/rtt1-end.txt
