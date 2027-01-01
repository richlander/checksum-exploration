#!/bin/bash
# Waits for measure.sh, then runs the 1 Gbit/s profile and the nuget.org runs.
# usage: followup.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
while [ ! -f $scratch/measure-end.txt ]; do sleep 30; done
docker run --rm --network none --cap-add NET_ADMIN -v $scratch:/work -v $scratch/proto:/proto \
    -v $scripts:/scripts:ro local/ckproto:1 /scripts/container.sh rtt20-1gbit /scripts/run-batch.sh $n small,medium,large A,B,Bpub,B11,C,D,E,F
uptime > $scratch/gbit-end.txt
docker run --rm -u 1000:1000 -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 /scripts/nugetorg.sh 3
uptime > $scratch/nugetorg-end.txt
