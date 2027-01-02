#!/bin/bash
# Waits for followup4.sh, then measures experiment 3 (run-common.sh) on every profile.
# usage: followup5.sh SCRATCH SCRIPTS ITERATIONS
scratch=$1; scripts=$2; n=${3:-5}
while [ ! -f $scratch/first-end.txt ]; do sleep 30; done
uptime > $scratch/common-start.txt
run() { docker run --rm --network none --cap-add NET_ADMIN -v $scratch:/work -v $scratch/proto:/proto -v $scripts:/scripts:ro local/ckproto:1 "$@"; }
mkdir -p $scratch/common
run /scripts/container.sh none /scripts/prepare-common.sh medium,large > $scratch/common/prepare.log 2>&1
for p in medium large; do
    for f in 50 90; do
        python3 $scripts/make-partial.py $scratch/fullcache/$p $scratch/common/stock-c$f/$p 0.$f
        python3 $scripts/make-partial.py $scratch/common/client/$p $scratch/common/client-c$f/$p 0.$f
    done
done >> $scratch/common/prepare.log
for profile in none rtt1-1gbit rtt20-1gbit rtt20-100mbit rtt100-20mbit; do
    run /scripts/container.sh $profile /scripts/run-common.sh $n medium,large
done
uptime > $scratch/common-end.txt
