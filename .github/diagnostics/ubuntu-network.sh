#!/usr/bin/env bash
# Collect all probes even when individual DNS or HTTP requests fail.
set -u

printf '\nResolver configuration\n'
cat /etc/resolv.conf
printf '\nSystem\n'
cat /etc/os-release

for host in archive.ubuntu.com security.ubuntu.com registry.npmjs.org; do
  printf '\nDNS: %s\n' "$host"
  timeout 15 getent ahostsv4 "$host"
  printf 'IPv4 lookup exit code: %s\n' "$?"
  timeout 15 getent ahostsv6 "$host"
  printf 'IPv6 lookup exit code: %s\n' "$?"
done

for url in \
  http://archive.ubuntu.com/ubuntu/dists/noble/InRelease \
  http://security.ubuntu.com/ubuntu/dists/noble-security/InRelease; do
  printf '\nHTTP: %s\n' "$url"
  # Bash and coreutils are present in the .NET image; no apt install is needed.
  timeout 20 bash -c '
    address=${1#http://}
    host=${address%%/*}
    path=/${address#*/}
    exec 3<>/dev/tcp/"$host"/80 || exit
    printf "GET %s HTTP/1.1\r\nHost: %s\r\nConnection: close\r\n\r\n" "$path" "$host" >&3
    IFS= read -r status <&3 || exit
    printf "%s\n" "$status"
    [[ $status == *" 200 "* ]]
  ' bash "$url"
  printf 'HTTP probe exit code: %s\n' "$?"

  if command -v curl >/dev/null; then
    printf '\nHTTPS comparison: %s\n' "${url/http:/https:}"
    curl --silent --show-error --fail --output /dev/null \
      --connect-timeout 10 --max-time 20 \
      --write-out 'HTTP %{http_code}; remote IP %{remote_ip}\n' \
      "${url/http:/https:}"
    printf 'HTTPS probe exit code: %s\n' "$?"
  fi
done

# Probe failures are logged above. The separate apt probe and real build decide
# success; gathering diagnostics must not prevent the normal Compose build.
exit 0
