"""Optional Linux supervisor. Point the first argument at the game's private Data directory."""
import json
from pathlib import Path
import subprocess
import sys
import time


def backup(folder, dest):
    candidates = []
    for name in ("rayon-a.json", "rayon-b.json"):
        try:
            raw = (folder / name).read_bytes()
            data = json.loads(raw)
            if data["Version"] == 8 and isinstance(data["People"], dict):
                candidates.append((int(data["Revision"]), raw))
        except (ValueError, KeyError, OSError, TypeError):
            continue
    if not candidates:
        return
    dest.mkdir(mode=0o700, parents=True, exist_ok=True)
    rev, raw = max(candidates)
    target = dest / f"rayon-{rev:020d}.json"
    if not target.exists():
        temp = target.with_suffix(".tmp")
        temp.write_bytes(raw)
        temp.chmod(0o600)
        temp.replace(target)
    for old in sorted(dest.glob("rayon-"+"[0-9]"*20+".json"))[:-48]:
        old.unlink()


def supervise(folder, dest):
    pulse = folder / "rayon-heartbeat.txt"
    proc = subprocess.Popen(["bash", str(Path(__file__).with_name("launch.sh")), *sys.argv[3:]])
    started = time.monotonic()
    due = started
    try:
        while proc.poll() is None:
            now = time.monotonic()
            if now-started > 240 and (not pulse.exists() or time.time()-pulse.stat().st_mtime > 100):
                raise SystemExit("Гарнизон не отвечает. Проверьте путь, журнал и загрузку сервера.")
            if now >= due:
                backup(folder, dest)
                due = now+1800
            time.sleep(10)
        return proc.returncode
    finally:
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=20)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait()
        backup(folder, dest)


if __name__ == "__main__":
    raise SystemExit(supervise(Path(sys.argv[1]), Path(sys.argv[2])))
