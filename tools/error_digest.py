"""Daily error digest: groups yesterday's warnings and errors of the app from Cloud Logging (JSON from
`gcloud logging read --format json`) and writes a Markdown report. Exit code 0 always; prints the report to stdout
and "ALERT=1" / "ALERT=0" to the file given by --flag, so the workflow knows whether to open an issue.

  python3 tools/error_digest.py logs.json --flag out.txt [--warnings-limit 100]
"""
import argparse, json, re, sys
from collections import OrderedDict

def text_of(e):
    if isinstance(e.get("jsonPayload"), dict):
        return str(e["jsonPayload"].get("message") or json.dumps(e["jsonPayload"], ensure_ascii=False))
    return str(e.get("textPayload") or (e.get("protoPayload") or {}).get("status", {}).get("message") or "")

def key_of(message):
    first = message.strip().splitlines()[0] if message.strip() else "(empty)"
    # the same problem with other airports, dates or numbers is one group
    first = re.sub(r"\b[A-Z]{3}-[A-Z]{3}\b", "XXX-XXX", first)
    first = re.sub(r"\d{4}-\d{2}(-\d{2})?(T[\d:.]+Z?)?", "<date>", first)
    first = re.sub(r"\b\d+\b", "<n>", first)
    return first[:200]

def digest(entries, warnings_limit):
    groups = OrderedDict()
    for e in sorted(entries, key=lambda x: x.get("timestamp", "")):
        sev = e.get("severity", "DEFAULT")
        msg = text_of(e)
        k = (sev, key_of(msg))
        g = groups.setdefault(k, {"count": 0, "first": e.get("timestamp", ""), "last": "", "sample": msg})
        g["count"] += 1
        g["last"] = e.get("timestamp", "")
    errors = sum(g["count"] for (s, _), g in groups.items() if s in ("ERROR", "CRITICAL", "ALERT", "EMERGENCY"))
    warnings = sum(g["count"] for (s, _), g in groups.items() if s == "WARNING")
    alert = errors > 0 or warnings > warnings_limit
    lines = [f"**Errors:** {errors} · **Warnings:** {warnings} (an issue opens on any error or more than {warnings_limit} warnings)", ""]
    order = {"EMERGENCY": 0, "ALERT": 0, "CRITICAL": 0, "ERROR": 1, "WARNING": 2}
    for (sev, k), g in sorted(groups.items(), key=lambda x: (order.get(x[0][0], 3), -x[1]["count"])):
        lines.append(f"- **{sev}** ×{g['count']} – `{k}` (first {g['first'][:16].replace('T', ' ')}, last {g['last'][:16].replace('T', ' ')} UTC)")
        if sev in ("ERROR", "CRITICAL", "ALERT", "EMERGENCY"):
            sample = "\n".join(g["sample"].splitlines()[:25]).replace("```", "'''")
            lines += ["  <details><summary>details</summary>", "", "  ```", *("  " + l for l in sample.splitlines()), "  ```", "  </details>"]
    if not groups:
        lines.append("Nothing logged at warning level or above.")
    return "\n".join(lines), alert

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("logs"); p.add_argument("--flag", required=True); p.add_argument("--warnings-limit", type=int, default=100)
    a = p.parse_args()
    with open(a.logs, encoding="utf-8") as f:
        raw = f.read().strip()
    entries = json.loads(raw) if raw else []
    report, alert = digest(entries, a.warnings_limit)
    sys.stdout.reconfigure(encoding="utf-8")
    print(report)
    with open(a.flag, "w", encoding="utf-8") as f:
        f.write(f"ALERT={1 if alert else 0}\n")
