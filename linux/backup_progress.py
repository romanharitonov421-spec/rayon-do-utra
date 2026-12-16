"""Make an atomic backup of the server's live SQLite database."""

import argparse
import os
from pathlib import Path
import sqlite3
import tempfile
import time


def backup(source, destination):
    source, destination = source.resolve(), destination.resolve()
    if not source.is_file() or source == destination:
        raise ValueError("Use an existing sv.db and a distinct backup path.")

    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=destination.parent, delete=False) as pending:
        temporary = Path(pending.name)
    try:
        deadline = time.monotonic() + 30

        def check_deadline(status, remaining, total):
            if time.monotonic() > deadline:
                raise TimeoutError("SQLite backup did not finish within 30 seconds.")

        origin = sqlite3.connect(source.as_uri() + "?mode=ro", uri=True)
        try:
            copy = sqlite3.connect(temporary)
            try:
                origin.backup(copy, pages=64, progress=check_deadline, sleep=0.1)
                if copy.execute("PRAGMA quick_check").fetchone() != ("ok",):
                    raise ValueError("The SQLite backup failed its integrity check.")
            finally:
                copy.close()
        finally:
            origin.close()
        os.replace(temporary, destination)
    finally:
        temporary.unlink(missing_ok=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    backup(args.source, args.destination)
