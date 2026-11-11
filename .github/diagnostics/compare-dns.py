"""Query DNS over UDP and TCP without installing packages through apt."""
import concurrent.futures
import ipaddress
import json
import secrets
import socket
import struct
from pathlib import Path


def receive_exact(connection, size):
    data = b""
    while len(data) < size:
        chunk = connection.recv(size - len(data))
        if not chunk:
            raise ValueError("truncated TCP response")
        data += chunk
    return data


def query(server, host, transport):
    result = {"server": server, "host": host, "transport": transport}
    try:
        request_id = secrets.randbits(16)
        question = b"".join(bytes([len(label)]) + label.encode("ascii") for label in host.split(".")) + b"\0"
        request = struct.pack("!6H", request_id, 0x0100, 1, 0, 0, 0) + question + struct.pack("!HH", 1, 1)
        family = socket.AF_INET6 if ipaddress.ip_address(server).version == 6 else socket.AF_INET
        kind = socket.SOCK_DGRAM if transport == "UDP" else socket.SOCK_STREAM
        with socket.socket(family, kind) as connection:
            connection.settimeout(3)
            connection.connect((server, 53))
            if transport == "UDP":
                connection.send(request)
                response = connection.recv(65535)
            else:
                connection.sendall(struct.pack("!H", len(request)) + request)
                size = struct.unpack("!H", receive_exact(connection, 2))[0]
                response = receive_exact(connection, size)
        response_id, flags, _, answers, _, _ = struct.unpack("!6H", response[:12])
        if response_id != request_id or not flags & 0x8000:
            raise ValueError("invalid DNS response")
        result.update(rcode=flags & 15, answers=answers, truncated=bool(flags & 0x0200))
    except (OSError, ValueError, struct.error) as error:
        result["error"] = str(error)
    return result


if __name__ == "__main__":
    servers = [line.split()[1] for line in Path("/etc/resolv.conf").read_text().splitlines()
               if line.startswith("nameserver ")]
    # Azure's upstream DNS is included to distinguish it from the local stub.
    servers = list(dict.fromkeys(servers + ["168.63.129.16", "1.1.1.1", "8.8.8.8"]))
    hosts = ["archive.ubuntu.com", "security.ubuntu.com", "azure.archive.ubuntu.com", "registry.npmjs.org"]
    print("A-record queries: rcode=0 means NOERROR, 2=SERVFAIL, 3=NXDOMAIN. Timeouts may mean blocked DNS traffic.", flush=True)
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as executor:
        futures = [executor.submit(query, server, host, transport)
                   for server in servers for host in hosts for transport in ("UDP", "TCP")]
        for future in futures:
            print(json.dumps(future.result(), sort_keys=True), flush=True)
