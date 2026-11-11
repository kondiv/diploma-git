#!/usr/bin/env bash
# Collect all failures; inspect exit codes in the log, not the step's green badge.
set -u
cat /etc/resolv.conf
cat /etc/os-release
for host in archive.ubuntu.com security.ubuntu.com azure.archive.ubuntu.com registry.npmjs.org; do
  printf '\nDNS: %s\n' "$host"
  timeout 10 getent ahostsv4 "$host"
  printf 'IPv4 lookup exit code: %s\n' "$?"
  timeout 10 getent ahostsv6 "$host"
  printf 'IPv6 lookup exit code: %s\n' "$?"
done
for url in \
  http://archive.ubuntu.com/ubuntu/dists/noble/InRelease \
  http://security.ubuntu.com/ubuntu/dists/noble-security/InRelease \
  http://azure.archive.ubuntu.com/ubuntu/dists/noble/InRelease \
  http://azure.archive.ubuntu.com/ubuntu/dists/noble-security/InRelease; do
  printf '\nHTTP: %s\n' "$url"
  timeout 15 bash -c '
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
    curl --silent --show-error --fail --output /dev/null \
      --connect-timeout 5 --max-time 10 \
      --write-out 'HTTPS %{http_code}; remote IP %{remote_ip}\n' "${url/http:/https:}"
    printf 'HTTPS probe exit code: %s\n' "$?"
  fi
done
exit 0
