#!/bin/bash 

pg_dump -h db -U forum forum > /backups/crawlspace-backup-$(date +%F_%H%M%S).sql