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

# Only extend network access for observed SQL 40615 addresses still listed by Azure.
observed = {"20.215.88.194"}

def targets():
    site = az("webapp","show","-n",app,"--query",
              "{active:outboundIpAddresses,possible:possibleOutboundIpAddresses}")
    active = parse_ips(site.get("active"))
    possible = parse_ips(site.get("possible"))
    if observed - (active | possible):
        raise SystemExit("Observed SQL source no longer listed by Azure. Review observed IPs before applying.")
    extra = (observed & possible) - active
    print(f"Current IPv4: {len(active)} | Possible: {len(possible)} | Confirmed extra: {sorted(extra)}")
    return sorted(active | extra)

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

def run(mode):
    if mode == "preview":
        resources = az("resource","list","--query","[].name")
        if app not in resources or server not in resources:
            print("Firewall preview deferred until App Service and SQL server exist.")
            return
    ips = targets()
    rows = rules()
    missing = plan(ips, rows)
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
        def report(msg):
            print(msg, flush=True)
            print(msg, file=summary, flush=True)
        report(f"### {app} → {server} (server-wide SQL firewall)")
        report(f"Target IPv4: {len(ips)} | Already exact: {len(ips)-len(missing)} | To add: {len(missing)} | Existing rules: {len(rows)}")
        for r in rows:
            if r["startIpAddress"] == "0.0.0.0" and r["endIpAddress"] == "0.0.0.0":
                report("**Warning:** Allow Azure services is already enabled. Review manually.")
            if r["name"].lower().startswith(prefix) and r["startIpAddress"] not in ips:
                report("Review old rule (left unchanged): " + str(ipaddress.IPv4Address(r["startIpAddress"])))
        for ip in missing:
            report(f"- Add single IP: {ip}")
        if not missing:
            report("No additions needed.")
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
                if targets() != ips:
                    raise SystemExit("App addresses changed. Preview again.")
                report(f"Verified all {len(ips)} targeted addresses.")
                return
            time.sleep(5)
        raise SystemExit("Rules not yet verified. Preview again before retrying.")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["preview", "apply"])
    run(parser.parse_args().mode)
