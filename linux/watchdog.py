"""Restart an active server once if its Lua heartbeat stalls."""

from pathlib import Path
import subprocess
import time

UNIT = "rayon-do-utra.service"
HEARTBEAT = Path("/srv/rayon-do-utra/garrysmod/data/rdu/heartbeat.txt")
ATTEMPT = Path("/run/rayon-do-utra-watchdog.attempt")


def main():
    if subprocess.run(
        ["systemctl", "is-active", "--quiet", UNIT], check=False, timeout=10
    ).returncode:
        return

    entered = subprocess.check_output(
        ["systemctl", "show", UNIT, "--property=ActiveEnterTimestampMonotonic", "--value"],
        text=True,
        timeout=10,
    )
    started = int(entered) / 1_000_000
    if not started or time.monotonic() - started < 180:
        return

    try:
        age = time.time() - HEARTBEAT.stat().st_mtime
    except FileNotFoundError:
        age = float("inf")

    if age <= 120:
        ATTEMPT.unlink(missing_ok=True)
        return

    try:
        ATTEMPT.touch(exist_ok=False)
    except FileExistsError:
        print("Heartbeat still stale after a restart. Check the server journal.", flush=True)
        return

    print(f"Heartbeat age {age:.0f}s. Requesting one game server restart.", flush=True)
    subprocess.run(["systemctl", "try-restart", "--no-block", UNIT], check=True, timeout=10)


if __name__ == "__main__":
    main()
