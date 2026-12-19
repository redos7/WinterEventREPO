#!/usr/bin/env bash
# The web server end to end in Docker (linux/amd64 Ubuntu 24.04 with systemd), without a real world:
#   ServerHost/webserver/tests/docker-web-test.sh            # from the repository root; needs Docker and internet (apt, Caddy repo)
#   PLATFORM=linux/arm64 ServerHost/webserver/tests/docker-web-test.sh   # on Apple Silicon: under amd64 emulation
#                                  # systemd starts no service at all (every unit exits 255), so test natively there.
#   KEEP=1 keeps the containers for poking around; LOG=dir for the logs.
# Runs `build-linux.sh --web-only` in a "server" container (Caddy + panel + a fake world state), then checks from a
# second "client" container on the same Docker network: redirects, TLS certificate (self-signed for the IP), headers,
# compression, no listings, /api/public/status shape, the /admin login (wrong -> 401, 5x -> lockout, right -> panel,
# CSRF), password reset, ports 5090/5088/2019 closed from outside, ufw rules, and the --domain Caddyfile.
set -uo pipefail
REPO="$(cd "$(dirname "$0")/../../.." && pwd)"
PLATFORM=${PLATFORM:-linux/amd64}; IMG=starlight-webtest:24.04-${PLATFORM##*/}; NET=starlight-webtest; SRV=starlight-websrv; CLI=starlight-webcli
LOG=${LOG:-/tmp/starlight-webtest}; mkdir -p "$LOG"
PASS=0; FAIL=0
ok() { PASS=$((PASS+1)); echo "  ok   $1"; }
bad() { FAIL=$((FAIL+1)); echo "  FAIL $1"; }
check() { local name="$1"; shift; if "$@" >>"$LOG/checks.log" 2>&1; then ok "$name"; else bad "$name"; fi; }
s() { docker exec "$SRV" "$@"; }
c() { docker exec "$CLI" "$@"; }
export SRV CLI; export -f s c

cleanup() { docker rm -f "$SRV" "$CLI" >/dev/null 2>&1; docker network rm "$NET" >/dev/null 2>&1; }
cleanup
docker build -q --platform $PLATFORM -t $IMG "$REPO/ServerHost/webserver/tests" >"$LOG/build.log" 2>&1 || { echo "image build failed: $LOG/build.log"; exit 1; }
docker network create $NET >/dev/null
docker run -d --platform $PLATFORM --name $SRV --hostname starlight-websrv --network $NET --privileged --cgroupns=host \
  -v /sys/fs/cgroup:/sys/fs/cgroup:rw --tmpfs /run --tmpfs /run/lock -v "$REPO:/src:ro" $IMG >/dev/null
docker run -d --platform $PLATFORM --name $CLI --network $NET --entrypoint sleep $IMG infinity >/dev/null
for _ in $(seq 60); do s systemctl is-system-running 2>/dev/null | grep -qE 'running|degraded' && break; sleep 1; done
IP=$(docker inspect -f "{{(index .NetworkSettings.Networks \"$NET\").IPAddress}}" $SRV)
echo "server container $IP ($PLATFORM)"

echo "== install (web only, no domain: self-signed HTTPS on the IP)"
s /src/ServerHost/build-linux.sh --web-only --public-ip "$IP" --hostname starlight.test --room "Test Evening" >"$LOG/install.log" 2>&1
echo "  installer exit $? (log $LOG/install.log)"
PW=$(sed -n 's/^  ADMIN PASSWORD (shown once): *//p' "$LOG/install.log")
FP=$(sed -n 's/^Certificate: *self-signed, SHA-256 //p' "$LOG/install.log")
s sh -c 'nohup python3 /src/ServerHost/webserver/tests/fake_world.py /opt/starlight/control >/dev/null 2>&1 &'
sleep 3
U="https://$IP"
K="curl -sk --max-time 10"

echo "== checks"
check "installer printed a 4x5 password"        grep -Eq '^[0-9a-z]{5}(-[0-9a-z]{5}){3}$' <<<"$PW"
check "password file root 0600 with delete note" s sh -c 'test "$(stat -c %a:%U /etc/starlight/admin-password.txt)" = 600:root && grep -q "DELETE THIS FILE" /etc/starlight/admin-password.txt'
check "only a hash stored for the panel"         s sh -c "! grep -rq '$PW' /opt/starlight /etc/starlight/web.env /etc/starlight/panel.env && grep -q pbkdf2-sha256 /opt/starlight/panel-password.json"
check "caddy and panel active"                   s sh -c 'systemctl is-active caddy starlight-panel'
check "http redirects to https"                  bash -c "c curl -s -o /dev/null -w '%{http_code} %{redirect_url}' http://$IP/x | grep -q '^308 https://$IP/x'"
check "certificate SAN has the IP and hostname"  bash -c "c sh -c 'echo | openssl s_client -connect $IP:443 2>/dev/null | openssl x509 -noout -ext subjectAltName' | grep -q 'IP Address:$IP' && c sh -c 'echo | openssl s_client -connect $IP:443 2>/dev/null | openssl x509 -noout -ext subjectAltName' | grep -q 'DNS:starlight.test'"
check "fingerprint printed = served"             bash -c "test -n '$FP' && c sh -c 'echo | openssl s_client -connect $IP:443 2>/dev/null | openssl x509 -noout -fingerprint -sha256' | grep -q '$FP'"
check "certificate valid ~2 years, key 0640 root:caddy" s sh -c 'openssl x509 -in /etc/starlight/tls/cert.pem -noout -checkend 60000000 && test "$(stat -c %a:%U:%G /etc/starlight/tls/key.pem)" = 640:root:caddy'
c $K -D - -o /dev/null "$U/" >"$LOG/landing.headers"
check "landing 200"                              grep -q '^HTTP/[0-9.]* 200' "$LOG/landing.headers"
check "landing security headers"                 bash -c "grep -qi '^content-security-policy:.*frame-ancestors' $LOG/landing.headers && grep -qi '^x-content-type-options: nosniff' $LOG/landing.headers && grep -qi '^referrer-policy' $LOG/landing.headers"
check "no HSTS on the self-signed IP"            bash -c "! grep -qi '^strict-transport-security' $LOG/landing.headers"
check "no Server header"                         bash -c "! grep -qi '^server:' $LOG/landing.headers"
check "zstd/gzip compression"                    bash -c "c $K -H 'Accept-Encoding: zstd' -D - -o /dev/null $U/ | grep -qi '^content-encoding: zstd' && c $K -H 'Accept-Encoding: gzip' -D - -o /dev/null $U/ | grep -qi '^content-encoding: gzip'"
s mkdir -p /opt/starlight/web/emptydir
check "no directory listing"                     bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' $U/emptydir/)\" = 404"
check "error pages carry no Server header"       bash -c "! c $K -D - -o /dev/null $U/nope.html | grep -qi '^server:'"
check "landing files published, tools/ and dotfiles not" bash -c "s test -f /opt/starlight/web/index.html && ! s test -e /opt/starlight/web/tools"
check "the real landing (not the fallback page)"   bash -c "c $K $U/ | grep -q 'assets/js/site.js' && c $K $U/ | grep -q 'id=\"liveBox\"'"
check "landing assets: hero webp/jpg, manifest, strings, font" bash -c "for f in assets/art/hero-wide.webp:image/webp assets/art/hero-portrait.jpg:image/jpeg assets/art/manifest.json:application/json assets/i18n/ru.json:application/json assets/fonts/EstateDisplay.woff2:font/woff2 assets/js/site.js:text/javascript; do c $K -o /dev/null -w '%{http_code} %{content_type}\n' $U/\${f%%:*} | grep -q \"^200 \${f#*:}\" || { echo bad \$f; exit 1; }; done"
check "every image in the art manifest is served"  bash -c "c $K $U/assets/art/manifest.json | python3 -c 'import json,sys; m=json.load(sys.stdin); es=[m[\"hero\"],m[\"hero_portrait\"],m[\"skins_strip\"]]+m[\"features\"]+m[\"screens\"]+m[\"skins\"]; print(\"\\n\".join(f for e in es for f in (e[\"file\"],e[\"fallback\"])))' >$LOG/art.txt && test \$(wc -l <$LOG/art.txt) -ge 80 && while read f; do test \"\$(c $K -o /dev/null -w '%{http_code}' $U/assets/art/\$f)\" = 200 || { echo missing \$f; exit 1; }; done <$LOG/art.txt"
check "no Markdown/README published"            bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' $U/README.md)\" = 404 && test \"\$(c $K -o /dev/null -w '%{http_code}' $U/assets/art/LICENSE.md)\" = 404"
c $K "$U/api/public/status" >"$LOG/status.json"
check "public status shape (contract v1)"        python3 - "$LOG/status.json" <<'EOF'
import json, sys
s = json.load(open(sys.argv[1]))
assert s["schema"] == 1 and s["server"]["online"] is True, s
assert set(s["server"]) == {"name", "address", "port", "room", "version", "online", "uptime_s", "capacity", "password_protected"}
assert s["server"]["name"] == "Test Evening" and s["server"]["room"] == "Starlight Cabaret" and s["server"]["capacity"] == 60
assert s["players"]["count"] == 2 and [p["name"] for p in s["players"]["list"]] == ["Petya", "Masha"]
assert s["players"]["list"][0] == {"name": "Petya", "role": "host", "team": {"name": "Owls", "color": "#e3b55b"}, "where": "room", "score": 12}
assert s["evening"]["running"] and s["evening"]["teams"][0]["score"] == 17 and s["evening"]["screen"]["source"] == "youtube"
text = json.dumps(s)
assert "actor" not in text and "/opt" not in text and "srv" not in text
EOF
check "public status Cache-Control max-age=2"    bash -c "c $K -D - -o /dev/null $U/api/public/status | grep -qi '^cache-control: public, max-age=2'"
check "public info"                              bash -c "c $K $U/api/public/info | grep -q '\"display_name\": \"Test Evening\"'"
s starlight-admin public-names no >/dev/null; sleep 6
check "public-names no hides names"              bash -c "c $K $U/api/public/status | python3 -c 'import json,sys; p=json.load(sys.stdin)[\"players\"]; assert p[\"count\"]==2 and \"list\" not in p and not p[\"names_public\"]'"
s starlight-admin public-names yes >/dev/null
check "public rate limit -> 429"                 bash -c "c sh -c 'for i in \$(seq 40); do curl -sk -o /dev/null -w \"%{http_code}\n\" $U/api/public/info; done' | grep -q 429"

J=/tmp/jar
check "/admin -> /admin/"                         bash -c "c $K -o /dev/null -w '%{http_code} %{redirect_url}' $U/admin | grep -q '^308 .*/admin/$'"
check "login page in the landing style"          bash -c "c $K $U/admin/ | grep -q 'Administrator login'"
check "login page has its own nonce CSP"         bash -c "c $K -D - -o /dev/null $U/admin/ | grep -qi \"content-security-policy: default-src 'none'\""
check "summary needs login (401)"                bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' $U/admin/api/summary)\" = 401"
check "wrong password -> 401"                    bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' -H 'Origin: $U' --data-urlencode password=nope $U/admin/login)\" = 401"
check "right password -> 303 + secure cookie"    bash -c "c $K -c $J -D - -o /dev/null -H 'Origin: $U' --data-urlencode 'password=$PW' $U/admin/login | tee /dev/stderr | grep -qi '^set-cookie: panel_session=.*Path=/admin/; HttpOnly; SameSite=Strict; Max-Age=43200; Secure'"
c $K -b $J "$U/admin/" >"$LOG/panel.html"
check "panel page after login"                   grep -q "const BASE='/admin'" "$LOG/panel.html"
CSRF=$(sed -n "s/.*const CSRF='\([^']*\)'.*/\1/p" "$LOG/panel.html")
check "summary with session"                     bash -c "c $K -b $J $U/admin/api/summary | grep -q '\"ok\": true'"
check "command without CSRF token -> 403"        bash -c "test \"\$(c $K -b $J -o /dev/null -w '%{http_code}' -H 'Origin: $U' -H 'Content-Type: application/json' -d '{\"action\":\"open\"}' $U/admin/api/command)\" = 403"
check "command cross-origin -> 403"              bash -c "test \"\$(c $K -b $J -o /dev/null -w '%{http_code}' -H 'Origin: https://evil.example' -H 'X-Admin-Token: $CSRF' -d '{}' $U/admin/api/command)\" = 403"
check "command with token reaches the panel"     bash -c "test \"\$(c $K -b $J -o /dev/null -w '%{http_code}' -H 'Origin: $U' -H 'X-Admin-Token: $CSRF' -d '{\"action\":\"bogus\"}' $U/admin/api/command)\" = 400"
check "wrong Host is refused"                    bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' -H 'Host: evil.example' $U/admin/)\" = 403"
check "hostname from --hostname is accepted"     bash -c "test \"\$(c $K --resolve starlight.test:443:$IP -o /dev/null -w '%{http_code}' https://starlight.test/admin/)\" = 200"
for i in 1 2 3 4 5; do c $K -o /dev/null -H "Origin: $U" -H "X-Forwarded-For: 198.51.100.20$i" --data-urlencode password=nope "$U/admin/login"; done
check "5 wrong tries (forged X-Forwarded-For) -> lockout, right password too" bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' -H 'Origin: $U' --data-urlencode 'password=$PW' $U/admin/login)\" = 429"
check "ports 5090/5088/2019 closed from outside" bash -c "for p in 5090 5088 2019 5089; do if c curl -s --max-time 3 -o /dev/null http://$IP:\$p/; then echo open \$p; exit 1; fi; done"
check "panel listens on 127.0.0.1:5090 only"     bash -c "s ss -ltnH | grep ':5090 ' | grep -q '127.0.0.1:5090' && ! s ss -ltnH | grep ':5090 ' | grep -vq '127.0.0.1'"
s systemctl restart starlight-panel; sleep 2      # lockouts live in memory
NEWPW=$(s starlight-admin reset-password | sed -n 's/^    \([0-9a-z-]\{23\}\)$/\1/p'); sleep 2
check "reset-password: new works"                bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' -H 'Origin: $U' --data-urlencode 'password=$NEWPW' $U/admin/login)\" = 303"
check "reset-password: old refused"              bash -c "test \"\$(c $K -o /dev/null -w '%{http_code}' -H 'Origin: $U' --data-urlencode 'password=$PW' $U/admin/login)\" = 401"
check "old session ended by reset"               bash -c "test \"\$(c $K -b $J -o /dev/null -w '%{http_code}' $U/admin/api/summary)\" = 401"
check "show-url prints URLs + fingerprint"       bash -c "s starlight-admin show-url | grep -q 'https://$IP/admin/' && s starlight-admin show-url | grep -q 'SHA-256'"
OLDFP=$FP; s starlight-admin regen-cert >"$LOG/regen.log" 2>&1; sleep 2
check "regen-cert serves a new certificate"      bash -c "! c sh -c 'echo | openssl s_client -connect $IP:443 2>/dev/null | openssl x509 -noout -fingerprint -sha256' | grep -q '$OLDFP'"
s ufw status >"$LOG/ufw.txt" 2>&1
check "ufw: 22, 27000:27002/udp, 80, 443 allowed; active" bash -c "grep -q 'Status: active' $LOG/ufw.txt && grep -q '^22/tcp' $LOG/ufw.txt && grep -q '27000:27002/udp' $LOG/ufw.txt && grep -q '^80/tcp' $LOG/ufw.txt && grep -q '^443/tcp' $LOG/ufw.txt && ! grep -q 5090 $LOG/ufw.txt"
check "re-run keeps the password, prints no new one" bash -c "s /src/ServerHost/build-linux.sh --web-only --public-ip $IP --no-firewall >$LOG/rerun.log 2>&1 && grep -q 'unchanged' $LOG/rerun.log && ! grep -q 'ADMIN PASSWORD' $LOG/rerun.log && grep -q 'starlight.test' $LOG/rerun.log"

echo "== domain mode (Caddyfile only: no public DNS here, the real certificate is the e2e run's job)"
s sh -c 'sed -i "s/^DOMAIN=.*/DOMAIN=play.example.org/" /etc/starlight/web.env && starlight-admin apply --no-reload' >"$LOG/domain.log" 2>&1
check "domain Caddyfile validates, has HSTS, no self-signed tls" bash -c "s runuser -u caddy -- env HOME=/var/lib/caddy caddy validate --adapter caddyfile --config /etc/caddy/Caddyfile && s grep -q 'Strict-Transport-Security' /etc/caddy/Caddyfile && ! s grep -q 'tls /etc/starlight' /etc/caddy/Caddyfile && s grep -q '^play.example.org, starlight.test {' /etc/caddy/Caddyfile"
check "panel origins follow the domain"          s grep -q -- '--public-origin https://play.example.org' /etc/starlight/panel.env

echo "== $PASS passed, $FAIL failed (logs in $LOG)"
[ "${KEEP:-0}" = 1 ] || cleanup
[ "$FAIL" = 0 ]
