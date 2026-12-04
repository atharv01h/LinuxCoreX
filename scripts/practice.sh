set -eu
cd "$(mktemp -d)"
case "$1" in
permissions)
    printf 'service ready\n' > health.txt
    chmod 000 health.txt
    printf 'Ticket: the service user cannot read health.txt. Restore owner-only read/write access (0600).\n'
    verify() { [ "$(stat -c %a health.txt)" = 600 ] && [ "$(cat health.txt)" = 'service ready' ]; };;
symlink)
    mkdir -p releases/v1
    printf 'build 1\n' > releases/v1/version
    ln -s releases/v0 current
    printf 'Ticket: current/version fails after deployment. Correct the release symlink to releases/v1.\n'
    verify() { [ -L current ] && [ "$(readlink -f current)" = "$(readlink -f releases/v1)" ] && [ "$(cat current/version)" = 'build 1' ]; };;
script)
    printf '#!/bin/sh\nprintf "health: down\\n"\nexit 3\n' > check.sh
    chmod 700 check.sh
    printf 'Ticket: check.sh must print health: up and exit 0. Repair the script.\n'
    verify() { result=$(./check.sh) && [ "$result" = 'health: up' ]; };;
env-config)
    printf 'APP_HOST=127.0.0.1\nAPP_PORT=invalid\n' > app.env
    printf 'Ticket: service startup rejects app.env because APP_PORT is invalid. Change APP_PORT to 8080.\n'
    verify() { grep -q '^APP_HOST=127\.0\.0\.1$' app.env && grep -q '^APP_PORT=8080$' app.env; };;
log-triage)
    mkdir -p var/log
    i=1; while [ "$i" -le 80 ]; do printf '2026-12-04T10:%02d:00Z INFO worker ok\n' "$((i % 60))" >> var/log/app.log; i=$((i + 1)); done
    printf '2026-12-04T11:12:04Z ERROR ERR_UPSTREAM_TIMEOUT backend=127.0.0.1:9001\n' >> var/log/app.log
    printf 'Ticket: inspect var/log/app.log for the ERROR code and write only that error token into rca.txt.\n'
    verify() { [ -f rca.txt ] && [ "$(tr -d ' \r\n' < rca.txt)" = 'ERR_UPSTREAM_TIMEOUT' ]; };;
cron-syntax)
    printf '*/5 * * * /usr/local/bin/rotate.sh\n' > cron.job
    printf 'Ticket: cron.job fails validation (needs 5 time fields + command). Fix it to run every 5 minutes (*/5 * * * * ...).\n'
    verify() { grep -Eq '^\*/5 \* \* \* \* /usr/local/bin/rotate\.sh$' cron.job; };;
path-override)
    mkdir -p bin
    printf '#!/bin/sh\necho worker-ok\n' > bin/worker
    chmod 644 bin/worker
    printf 'Ticket: bin/worker fails with Permission denied. Make bin/worker executable (755).\n'
    verify() { [ -x bin/worker ] && [ "$(./bin/worker)" = 'worker-ok' ]; };;
disk-cleanup)
    mkdir -p var/cache
    printf 'keep\n' > var/cache/keep.dat
    dd if=/dev/zero of=var/cache/stale.tmp bs=1024 count=1536 2>/dev/null
    printf 'Ticket: tmpfs cache budget exceeded. Remove stale.tmp while preserving var/cache/keep.dat.\n'
    verify() { [ ! -e var/cache/stale.tmp ] && [ "$(cat var/cache/keep.dat)" = 'keep' ]; };;
hosts-config)
    printf 'UPSTREAM_PORT=8080\n' > service.conf
    printf 'TARGET=127.0.0.1:9999\n' > proxy.conf
    printf 'Ticket: proxy.conf routes to 9999 instead of UPSTREAM_PORT in service.conf. Align proxy.conf.\n'
    verify() { grep -q '^TARGET=127\.0\.0\.1:8080$' proxy.conf && grep -q '^UPSTREAM_PORT=8080$' service.conf; };;
pid-lock)
    printf '999999\n' > service.pid
    printf '#!/bin/sh\nif [ -f service.pid ]; then echo "locked by stale pid"; exit 1; fi\necho "started"\n' > start.sh
    chmod 700 start.sh
    printf 'Ticket: start.sh fails due to stale service.pid. Verify no process matches, clear lock, verify start.sh outputs started.\n'
    verify() { [ ! -e service.pid ] && [ "$(./start.sh)" = 'started' ]; };;
*) exit 2;;
esac
printf 'Inspect the working directory, repair the fault, then type exit to verify.\n'
while :; do
    sh -i || :
    if verify; then echo 'Resolved. The filesystem or executable check passed.'; exit 0; fi
    printf 'Check failed. Retry? [y/N] '; read -r answer || exit 1
    [ "$answer" = y ] || exit 1
done
