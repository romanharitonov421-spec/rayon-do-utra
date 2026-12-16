"""One-way, offline migration from the 0.7 Garry's Mod SQLite database."""
import argparse
from datetime import datetime, timezone
import json
from pathlib import Path
import sqlite3
import time


def convert(db, now):
    db.row_factory = sqlite3.Row
    db.execute("PRAGMA query_only=ON")
    db.execute("BEGIN")
    save = dict(Version=8, Revision=0, Next=1, People={}, Officers=[], Log=[],
                Lines=[0, 0, 0], Stock=[3, 3], Previous="", ShiftTime=0, Issues=[])
    state = db.execute("SELECT * FROM rdu_garrison WHERE id=1").fetchone()
    if state:
        save.update(Lines=[state[k] for k in ("escort", "relay", "rescue")],
                    Stock=[state["cells"], state["parts"]], Previous=state["previous"],
                    Log=[state["note"]] if state["note"] else [])
    if not all(-1 <= x <= 1 for x in save["Lines"]) or not all(0 <= x <= 6 for x in save["Stock"]):
        raise ValueError("Некорректный склад или состояние гарнизона")
    prefs = dict(db.execute("SELECT infoid,value FROM playerpdata WHERE infoid LIKE '%rdu_barracks]' OR infoid LIKE '%rdu_cabin_color]'"))
    for row in db.execute("SELECT * FROM rdu_service ORDER BY serial"):
        account, serial = row["account"], row["serial"]
        if not account.isdecimal() or int(account) <= 0 or serial <= 0:
            raise ValueError(f"Проверьте номер личного дела {serial}")
        def pref(key, default):
            return int(prefs.get(account + "[rdu_" + key + "]", default))
        def number(key):
            return int(row[key] or 0)
        soldier = dict(Id=serial, Name=row["callsign"], Face=row["appearance"],
                       Flights=number("flights"), Jobs=number("jobs_won"),
                       Routes=int(bool(number("platform"))) + 2 * bool(number("corridor")),
                       Grade=number("grade") or 4, Retry=number("retry"),
                       Seconds=number("paid_seconds"), Job=number("profession"),
                       Suit=number("uniform"), Badge=number("badge"),
                       Skill=[0]*7, Practice=[0]*7, Ledger=[], Owned=[],
                       Balance=0, LedgerVersion=0, Day=now//86400,
                       Light=pref("cabin_color", 1)-1, Bunk=pref("barracks", 0)==1)
        for job, points, skill in db.execute("SELECT job,points,skill FROM rdu_training WHERE serial=?", (serial,)):
            if not 1 <= job <= 6 or not 0 <= skill <= 3 or points < 0:
                raise ValueError(f"Проверьте профессию в деле {serial}")
            soldier["Skill"][job] = skill
            soldier["Practice"][job] = points
        for entry in db.execute("SELECT * FROM rdu_ledger WHERE recipient=? ORDER BY created DESC,spending DESC,id DESC", (serial,)):
            soldier["Balance"] += entry["amount"]
            if len(soldier["Ledger"]) < 16:
                date = datetime.fromtimestamp(entry["created"], timezone.utc)
                soldier["Ledger"].append(f"{date:%d.%m %H:%M}   {entry['amount']:+d}   {entry['description']}")
        soldier["Owned"] = [r[0] for r in db.execute("SELECT item FROM rdu_spending WHERE owner=? AND item IS NOT NULL", (serial,))]
        soldier["LastBonus"] = db.execute("SELECT coalesce(max(created),0) FROM rdu_credits WHERE issuer>0 AND recipient=?", (serial,)).fetchone()[0]
        soldier["Spent"] = db.execute("SELECT coalesce(sum(amount),0) FROM rdu_credits WHERE issuer=? AND created>=?", (serial, now-now%86400)).fetchone()[0]
        if not (0 <= soldier["Balance"] <= 2147483647 and 1 <= soldier["Face"] <= 4
                and 4 <= soldier["Grade"] <= 7 and 0 <= soldier["Job"] <= 6
                and 0 <= soldier["Suit"] <= 2 and soldier["Badge"] in (0, 3, 4, 5)
                and 0 <= soldier["Light"] <= 2 and soldier["Name"].strip()):
            raise ValueError(f"Проверьте баланс и личное дело {serial}")
        save["People"][account] = soldier
        if row["officer"]:
            save["Officers"].append(account)
        save["Next"] = max(save["Next"], serial+1)
    last = db.execute("SELECT seq FROM sqlite_sequence WHERE name='rdu_service'").fetchone()
    if last:
        save["Next"] = max(save["Next"], last[0]+1)
    return save


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("database", type=Path)
    parser.add_argument("output", type=Path, nargs="?", default=Path("rayon-a.json"))
    args = parser.parse_args()
    source = sqlite3.connect(args.database.resolve().as_uri()+"?mode=ro", uri=True)
    try:
        result = convert(source, int(time.time()))
    finally:
        source.close()
    raw = json.dumps(result, ensure_ascii=False, indent=2)
    with args.output.open("x", encoding="utf8") as dest:
        args.output.chmod(0o600)
        dest.write(raw)
    print("Личных дел перенесено —", len(result["People"]))
