#!/bin/bash
set -e
umask 077
pg_dump -h db -U forum forum > /backups/crawlspace-backup-$(date +%F_%H%M%S).sql
ls -t /backups/*.sql | tail -n +8 | xargs -r rm