"""Выдача косметики владельцем сервера после ручной проверки поддержки."""
import argparse
import json
import os
from pathlib import Path
import tempfile

BASE = 76561197960265728
FINISHES = ("helios", "aurora", "pulsar")


def steam_id(value):
    if (len(value) != 17 or not value.isascii() or not value.isdecimal()
            or not BASE < int(value) < BASE + 2**32):
        raise ValueError("Нужен SteamID64 игрока")
    return value


def accounts(pairs):
    result = {}
    for key, items in pairs:
        if (steam_id(key) in result or not isinstance(items, list) or not items
                or any(item not in FINISHES for item in items) or len(items) != len(set(items))):
            raise ValueError("Проверьте записи в supporters.json")
        result[key] = items
    return result


def update(data, action, account, finish=None):
    """Replace the private file in one step. Concurrent updates must not overwrite each other."""
    steam_id(account)
    if action not in ("grant", "revoke", "status") or (action != "status" and finish not in FINISHES):
        raise ValueError("Нужна команда и допустимая отделка")
    path = data / "supporters.json"
    lock = data / ".supporters-lock"
    lock.mkdir()
    try:
        grants = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=accounts) if path.exists() else {}
        if not isinstance(grants, dict):
            raise ValueError("Нужен объект со списками отделки")
        current = grants.get(account, [])
        if action == "status" or (finish in current) == (action == "grant"):
            return current
        if action == "grant":
            grants[account] = current + [finish]
        else:
            current.remove(finish)
            if not current:
                del grants[account]
        with tempfile.NamedTemporaryFile(dir=data, prefix=".supporters-", mode="w", encoding="utf-8", delete=False) as out:
            temp = Path(out.name)
            try:
                json.dump(grants, out, sort_keys=True, indent=2)
                out.write("\n")
                out.flush()
                os.fsync(out.fileno())
                out.close()
                os.replace(temp, path)
            finally:
                temp.unlink(missing_ok=True)
        return grants.get(account, [])
    finally:
        lock.rmdir()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", type=Path, required=True, help="Закрытая папка FileSystem.Data этой игры")
    parser.add_argument("action", choices=("status", "grant", "revoke"))
    parser.add_argument("steam", help="SteamID64 игрока")
    parser.add_argument("finish", choices=FINISHES, nargs="?")
    args = parser.parse_args()
    if (args.action == "status") != (args.finish is None):
        parser.error("Укажите одну отделку для grant или revoke. Для status она не нужна.")
    try:
        items = update(args.data, args.action, args.steam, args.finish)
    except FileExistsError:
        parser.error("Файл занят. Проверьте, завершилась ли предыдущая выдача.")
    except (OSError, ValueError) as exc:
        parser.error(str(exc))
    print("Отделки аккаунта •", ", ".join(items) or "нет")


if __name__ == "__main__":
    main()
