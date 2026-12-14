#!/bin/bash
bash /backup.sh

while true; do
    now=$(date +%s)
    wait=$(( (7200 - now % 86400 + 86400) % 86400 )) # How many seconds until 02:00 UTC 
    echo "Next backup in $wait seconds"
    sleep $wait
    bash /backup.sh
done