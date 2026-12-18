# A throwaway Ubuntu 24.04 box with systemd, for tests/docker-web-test.sh (the web parts of build-linux.sh).
FROM ubuntu:24.04
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update -q && apt-get install -yq --no-install-recommends systemd systemd-sysv dbus curl ca-certificates python3 \
      openssl iproute2 openssh-server iptables sudo && rm -rf /var/lib/apt/lists/* \
 && systemctl mask getty.target console-getty.service systemd-firstboot.service systemd-udevd.service >/dev/null 2>&1 || true
STOPSIGNAL SIGRTMIN+3
CMD ["/sbin/init"]
