import argparse, ipaddress, json, os, subprocess, time

rg = "rg-carrybridge-dev"
app = "cb-dev-jeaij7ywh7exw"
server = "cb-sql-jeaij7ywh7exw"
prefix = "cb-dev-out-"

def az(*args):
    return json.loads(subprocess.check_output(
        ["az", *args, "-g", rg, "--only-show-errors", "-o", "json"], text=True))

def rules():
    return az("sql","server","firewall-rule","list","-s",server)

def parse_ips(raw):
    if not isinstance(raw, str) or not raw.strip():
        raise SystemExit("Missing outbound address list; stopped.")
    ips = {ipaddress.IPv4Address(s.strip()) for s in raw.split(",") if s.strip()}
    if not ips:
        raise SystemExit("Empty outbound address list; stopped.")
    if any(not ip.is_global or ip.is_multicast for ip in ips):
        raise SystemExit("Unexpected non-public IPv4 address; stopped.")
    return set(map(str, ips))

def targets():
    site = az("webapp","show","-n",app,"--query",
              "{active:outboundIpAddresses,possible:possibleOutboundIpAddresses}")
    active = parse_ips(site.get("active"))
    possible = parse_ips(site.get("possible"))
    targets_set = active | possible
    print(f"Current IPv4: {len(active)} | Possible: {len(possible)} | Unique: {len(targets_set)}")
    print("Dev policy: include all possible outbound IPv4 addresses across tiers.")
    return sorted(targets_set)

def name(ip):
    return prefix + ip.replace(".", "-")

def plan(ips, rows):
    exact = {r["startIpAddress"] for r in rows if r["startIpAddress"] == r["endIpAddress"]}
    existing = {r["name"].lower() for r in rows}
    missing = [ip for ip in ips if ip not in exact]
    if any(name(ip) in existing for ip in missing):
        raise SystemExit("Rule name collision. Review SQL firewall manually.")
    if len(rows) + len(missing) > 256:
        raise SystemExit("Conservative 256-rule limit exceeded. Review existing rules.")
    return missing

def stale(ips, rows):
    # The exact naming convention is reserved for CarryBridge, including legacy rules.
    result = set()
    for row in rows:
        ip = row["startIpAddress"]
        if ip in ips or ip != row["endIpAddress"] or row["name"] != name(ip):
            continue
        address = ipaddress.IPv4Address(ip)
        if address.is_global and not address.is_multicast:
            result.add(ip)
    return result

def remove(ip):
    subprocess.run(["az", "sql", "server", "firewall-rule", "delete",
                    "-g", rg, "-s", server, "-n", name(ip),
                    "--only-show-errors", "-o", "none"], check=True)

def run(mode):
    if mode == "preview":
        resources = az("resource","list","--query","[].name")
        if app not in resources or server not in resources:
            print("Firewall preview deferred until App Service and SQL server exist.")
            return
    ips = targets()
    rows = rules()
    missing = plan(ips, rows)
    obsolete = stale(ips, rows)
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
        def report(msg):
            print(msg, flush=True)
            print(msg, file=summary, flush=True)
        report(f"### {app} → {server} (server-wide SQL firewall)")
        report(f"Target IPv4: {len(ips)} | Already exact: {len(ips)-len(missing)} | To add: {len(missing)} | To remove: {len(obsolete)} | Existing rules: {len(rows)}")
        for r in rows:
            if r["startIpAddress"] == "0.0.0.0" and r["endIpAddress"] == "0.0.0.0":
                report("**Warning:** Allow Azure services is already enabled. Review manually.")
        for ip in missing:
            report(f"- Add single IP: {ip}")
        for ip in sorted(obsolete):
            report(f"- Remove stale rule: {name(ip)} ({ip})")
        if not missing and not obsolete:
            report("No changes needed.")
            return
        if mode == "preview":
            report("Preview only. No firewall changes made.")
            return
        if mode != "apply":
            raise SystemExit("Invalid mode")
        for ip in missing:
            az("sql","server","firewall-rule","create","-s",server,"-n",name(ip),
               "--start-ip-address",ip,"--end-ip-address",ip,"--query","name")
        for attempt in range(5):
            if not plan(ips, rules()):
                break
            time.sleep(5)
        else:
            raise SystemExit("Required rules not verified. No cleanup attempted.")
        for ip in sorted(obsolete):
            # Recheck both the live address lists and the rule before each deletion.
            if targets() != ips:
                raise SystemExit("Outbound addresses changed. Stopping cleanup; rerun preview.")
            live = rules()
            if plan(ips, live) or ip not in stale(ips, live):
                raise SystemExit("Firewall changed during synchronization. Rerun preview.")
            remove(ip)
            report(f"Deleted {name(ip)} (restore as single IP {ip} if needed).")
        for attempt in range(5):
            live = rules()
            if not plan(ips, live) and not stale(ips, live):
                if targets() != ips:
                    raise SystemExit("App addresses changed. Rerun preview.")
                report(f"Verified {len(ips)} targeted addresses; removed {len(obsolete)} stale rules.")
                return
            time.sleep(5)
        raise SystemExit("Final firewall verification failed. Review rules and rerun preview.")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["preview", "apply"])
    run(parser.parse_args().mode)
