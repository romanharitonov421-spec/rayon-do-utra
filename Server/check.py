"""Non-destructive preflight. Does not launch Steam or execute any downloaded modules."""
import argparse
import json
import os
from pathlib import Path
import platform
import sys


def check(project, server, flags):
    failures = []
    bp = json.loads((project / "Rayon.sbproj").read_text(encoding="utf-8-sig"))
    scene_path = project / "Assets" / bp["Metadata"]["StartupScene"]
    if not scene_path.is_file():
        failures.append("Не найдена стартовая сцена")
    else:
        scene = json.loads(scene_path.read_text(encoding="utf-8-sig"))
        hosts = [component for obj in scene["GameObjects"] if obj.get("Enabled")
                 for component in obj.get("Components", [])
                 if component["__type"] == "Rayon.GarrisonHost" and component.get("__enabled")]
        if len(hosts) != 1:
            failures.append("Нужен один активный компонент Rayon.GarrisonHost")
    for module in ["Host", "Terminal", "Characters", "Clearance", "Medical", "Skiff", "Radio",
                   "DressCode", "Decorations", "InsigniaArt", "UniformMenu"]:
        if not (project / "Code" / (module + ".cs")).is_file():
            failures.append("Нет исходника " + module)
    if flags is not None:
        missing = sorted({"sse4_2", "popcnt"} - set(flags))
        if missing:
            failures.append("Процессор не поддерживает " + ", ".join(missing))
    if server is None:
        failures.append("Задайте SBOX_DIR с путём к s&box Dedicated Server")
    else:
        for name in ["sbox-server", "bin/dotnet", "bin/managed/Sandbox.Engine.dll"]:
            if not (server / name).exists():
                failures.append("Не найден файл или каталог сервера " + name)
        if (server / "sbox-server").exists() and not os.access(server / "sbox-server", os.X_OK):
            failures.append("Нет разрешения на запуск sbox-server")
        if not (Path.home() / ".steam/sdk64/steamclient.so").exists():
            failures.append("Не найден SteamCMD steamclient.so в ~/.steam/sdk64")
    return failures


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--server", type=Path, default=os.getenv("SBOX_DIR"))
    parsed = args.parse_args()
    flags = None
    if platform.machine() == "x86_64" and Path("/proc/cpuinfo").exists():
        flags = next((line.split(":", 1)[1].split() for line in Path("/proc/cpuinfo").read_text().splitlines()
                      if line.startswith("flags")), None)
    root = Path(__file__).resolve().parents[1]
    result = check(root, parsed.server, flags)
    for reason in result:
        print("Проверка • " + reason)
    if result:
        return 2
    print("Основные файлы и инструкции CPU проверены. Готовность сцены подтвердит только запуск движка.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
