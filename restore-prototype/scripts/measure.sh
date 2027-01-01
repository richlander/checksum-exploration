#!/bin/bash
# Runs every measured batch in sequence on the measurement host. One container per profile.
# usage: measure.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
batch() { # profile runs
    docker run --rm --network none --cap-add NET_ADMIN -v $scratch:/work -v $scratch/proto:/proto \
        -v $scripts:/scripts:ro local/ckproto:1 /scripts/container.sh $1 /scripts/run-batch.sh $n small,medium,large $2
}
uptime > $scratch/measure-start.txt
batch none A,Aresolve,B,Bpub,B11,C,D,E,F
batch rtt20-100mbit A,B,Bpub,B11,C,D,E,F
batch rtt100-20mbit A,B,Bpub,B11,C,D,E,F
uptime > $scratch/measure-end.txt
