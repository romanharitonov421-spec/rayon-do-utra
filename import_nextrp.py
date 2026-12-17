"""Offline inspection of NextRP packages and conversion of two exported JSON tables.

No Lua interpreter, DLL loader, network connection or database credentials are used.
"""
import argparse
from collections import Counter
import json
import os
from pathlib import Path, PurePosixPath
import re
from zipfile import ZipFile

ROOT = "starwarsrp/gamemode/"
ROLES = {"cadet": 0, "1st": 0, "17st": 0, "medic_test": 2, "shadow": 3, "VK": 0}
# A legacy rank is a career floor. Management privileges are never inferred from it.
RANKS = {
    "CAD": 1, "RCT": 1, "TRP": 1, "PVT": 2, "PFC": 2, "CPL": 3, "JSG": 3,
    "SGT": 4, "SSG": 5, "JLT": 6, "LT": 6, "SLT": 6, "CPT": 7, "MAJ": 7,
    "LCL": 7, "COL": 7, "CC": 7, "SCC": 7, "MC": 7, "VK": 7, "RC": 2,
    "GEN": 7, "17st": 2, "VAIRO": 5, "MED": 2,
}
FLAGS = ["HEV", "MED", "ARF", "ARC", "RC", "JET", "CMD"]
SAFE_NAME = re.compile(r"[a-zA-Z0-9а-яА-ЯёЁ ._\-]{1,32}")


def inventory(mode, addons, binaries):
    report = {}
    for kind, location in (("mode", mode), ("addons", addons), ("bin", binaries)):
        with ZipFile(location) as package:
            contents = [e for e in package.infolist() if not e.is_dir()]
            if len(contents) > 40000:
                raise ValueError("Слишком много файлов")
            paths = [PurePosixPath(e.filename.replace("\\", "/")) for e in contents]
            if any(p.is_absolute() or ".." in p.parts or ":" in p.parts[0] for p in paths):
                raise ValueError("Неожиданный путь внутри архива")
            if len(set(paths)) != len(paths):
                raise ValueError("Повторяющийся путь в архиве")
            stats = {"files": len(paths), "lua": sum(p.suffix == ".lua" for p in paths),
                     "native": sum(p.suffix in (".dll", ".so") for p in paths)}
            report[kind] = stats
            if kind == "addons":
                stats["packages"] = len({p.parts[1] for p in paths if len(p.parts) >= 3})
            if kind != "mode":
                continue
            modules = Counter(p.parts[3] for p in paths if len(p.parts) >= 5 and
                              p.parts[:3] == ("starwarsrp", "gamemode", "modules") and
                              re.fullmatch(r"[a-z_]{1,30}", p.parts[3]))
            stats["modules"] = dict(sorted(modules.items()))
            info = package.getinfo(ROOT + "config/sh_jobs.lua")
            if info.file_size > 1_000_000 or info.flag_bits & 1:
                raise ValueError("Не удалось прочитать таблицу должностей")
            src = package.read(info).decode("utf-8-sig")
            src = re.sub(r"--[^\n]*", "", src)
            units = {}
            blocks = re.split(r"(?m)^\s*TEAM_\w+\s*=\s*NextRP\.createJob\s*\(", src)
            for block in blocks[1:]:
                found = re.search(r"""(?m)^\s*id\s*=\s*['"]([a-zA-Z0-9_]{1,24})['"]""", block)
                if not found or found[1] in units:
                    raise ValueError("Неполный или повторяющийся профиль")
                parts = re.split(r"(?m)^\s*flags\s*=\s*\{", block, maxsplit=1)
                pattern = r"""(?m)^\s*\[['"]([a-zA-Z0-9_]{1,24})['"]\]\s*=\s*\{"""
                units[found[1]] = {"ranks": re.findall(pattern, parts[0]),
                                   "flags": re.findall(pattern, parts[1]) if len(parts) == 2 else []}
            if not units:
                raise ValueError("Таблица NextRP не обнаружена")
            stats["units"] = units
            stats["rank_count"] = sum(len(v["ranks"]) for v in units.values())
            stats["unmapped"] = sorted({n for k, v in units.items() if k != "admin"
                                        for n in v["ranks"] if n not in RANKS})
    return report


def integer(value, low=0, high=2_147_483_646):
    if not re.fullmatch(r"[0-9]{1,20}", str(value)) or not low <= int(value) <= high:
        raise ValueError("Некорректное целое значение")
    return int(value)


def steam_id(row):
    # Older installs use STEAM_X:Y:Z. Prefer the actual account field.
    raw = str(row.get("steam_id", "")).strip()
    match = re.fullmatch(r"STEAM_[01]:([01]):([0-9]{1,10})", raw)
    base = 76561197960265728
    if match:
        raw = str(base + 2 * int(match[2]) + int(match[1]))
    if not raw:
        raw = str(row.get("community_id", ""))
    return str(integer(raw, base + 1, base + 2 ** 32 - 1))


def convert(players, characters):
    if not isinstance(players, list) or not isinstance(characters, list):
        raise ValueError("Нужны два JSON-массива строк")
    owners = {}
    accounts = set()
    for i, row in enumerate(players, 1):
        try:
            account = steam_id(row)
            uid = integer(row["id"], 1)
            if uid in owners or account in accounts:
                raise ValueError("Повтор учётной записи")
            accounts.add(account)
            owners[uid] = (account, integer(row.get("char_slots") or 1, 1, 12))
        except (ValueError, KeyError, TypeError) as err:
            raise ValueError(f"Проверьте строку игроков {i}") from err
    save = dict(Version=8, Revision=0, Next=1, People={}, Reserves={}, Slots={},
                Service=dict(Closed=[5, 6], History=[]), Officers=[])
    serials, ids = set(), set()
    for i, row in enumerate(characters, 1):
        try:
            account, cap = owners[integer(row["player_id"], 1)]
            cid = integer(row["character_id"], 1, 2_147_483_645)
            match = re.fullmatch(r"([0-9]{1,4})-([0-9]{1,10})", str(row["rpid"]))
            if not match:
                raise ValueError("Неполный личный номер")
            number = (integer(match[1], 1, 9999), integer(match[2], 1))
            if number in serials or cid in ids:
                raise ValueError("Повтор личного номера")
            serials.add(number)
            ids.add(cid)
            unit, rank = row["team_id"], row["rank"]
            job, floor = ROLES[unit], RANKS[rank]
            nickname = (row.get("character_nickname") or row.get("character_name") or "").strip()
            if not SAFE_NAME.fullmatch(nickname):
                raise ValueError("Проверьте позывной")
            flags = row.get("flag") or {}
            if isinstance(flags, str):
                flags = json.loads(flags) or {}
            if not isinstance(flags, dict) or set(flags) - set(FLAGS):
                raise ValueError("Неизвестный флаг")
            allowed = {"1st": FLAGS, "17st": ["RC", "CMD"], "shadow": ["MED", "CMD"]}
            if set(flags) - set(allowed.get(unit, [])):
                raise ValueError("Флаги вне профиля")
            if any(type(x) is not bool for x in flags.values()):
                raise ValueError("Флаги должны быть логическими")
            patches = sum(1 << n for n, f in enumerate(FLAGS) if flags.get(f))
            record = dict(Id=cid, Name=nickname, Face=1, Batch=number[0], Serial=number[1],
                          PriorRank=floor, PriorXp=integer(row.get("exp") or 0),
                          Origin=f"{unit} / {rank}", Grade=max(4, floor), Job=job,
                          Balance=integer(row.get("money") or 0), Patches=patches, Grants=[],
                          Formation=unit)
            if account in save["People"]:
                reserve = save["Reserves"].setdefault(account, [])
                if len(reserve) + 1 >= cap:
                    raise ValueError("Больше персонажей, чем мест")
                reserve.append(record)
            else:
                save["People"][account] = record
                save["Slots"][account] = cap
            save["Next"] = max(save["Next"], cid + 1)
        except (ValueError, TypeError, KeyError, AttributeError) as err:
            raise ValueError(f"Проверьте строку персонажей {i}. Служебные записи admin нужно исключить") from err
    if not ids:
        raise ValueError("Нет персонажей для импорта")
    return save


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    audit = sub.add_parser("audit")
    for item in ["mode", "addons", "binaries"]:
        audit.add_argument(item, type=Path)
    migrate = sub.add_parser("convert")
    for item in ["players", "characters", "output"]:
        migrate.add_argument(item, type=Path)
    args = parser.parse_args()
    if args.action == "audit":
        result = inventory(args.mode, args.addons, args.binaries)
        print(json.dumps(result, indent=2, ensure_ascii=False))
        return
    save = convert(json.loads(args.players.read_text("utf-8-sig")),
                   json.loads(args.characters.read_text("utf-8-sig")))
    body = json.dumps(save, ensure_ascii=False, indent=2)
    if args.output.suffix.lower() != ".json":
        parser.error("Укажите новый файл .json в закрытой папке вне репозитория")
    fd = os.open(args.output, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as file:
        file.write(body)
    print("Учётных записей", len(save["People"]), "• права управления не импортировались")


if __name__ == "__main__":
    main()
