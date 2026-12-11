#!/usr/bin/env python3
"""Neue Version für den Workflow «Release» (VS-01, VS-02, VS-05).

Erhöht VERSION um die gewählte Stufe, schreibt die Änderungen seit dem letzten Tag nach
web/public/aenderungen.json («Was ist neu») und gibt Version und Release Notes für GitHub aus.

  python3 tools/release/release.py patch|minor|major [--notes datei]
"""
import argparse
import datetime
import json
import pathlib
import subprocess
import sys

WURZEL = pathlib.Path(__file__).resolve().parents[2]
VERSION = WURZEL / "VERSION"
AENDERUNGEN = WURZEL / "web" / "public" / "aenderungen.json"
MAX_PUNKTE = 40


def git(*args: str) -> str:
    return subprocess.run(["git", *args], cwd=WURZEL, check=True, capture_output=True, text=True).stdout.strip()


def erhoehen(version: str, stufe: str) -> str:
    major, minor, patch = (int(x) for x in version.split("."))
    if stufe == "major":
        return f"{major + 1}.0.0"
    if stufe == "minor":
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def punkte() -> list[str]:
    try:
        letzter = git("describe", "--tags", "--abbrev=0", "--match", "v*")
        bereich = [f"{letzter}..HEAD"]
    except subprocess.CalledProcessError:
        bereich = ["HEAD"]
    zeilen = git("log", "--no-merges", "--format=%s", *bereich).splitlines()
    # Interne Commits (Abhängigkeiten, Formatierung) gehören nicht in «Was ist neu».
    weg = ("Bump ", "build(deps)", "chore", "Merge ", "Format")
    gesehen: list[str] = []
    for z in zeilen:
        z = z.strip()
        if z and not z.startswith(weg) and z not in gesehen:
            gesehen.append(z)
    return gesehen[:MAX_PUNKTE]


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("stufe", choices=["patch", "minor", "major"])
    p.add_argument("--notes", type=pathlib.Path)
    a = p.parse_args()

    alt = VERSION.read_text(encoding="utf-8").strip()
    neu = erhoehen(alt, a.stufe)
    liste = punkte()

    eintraege = json.loads(AENDERUNGEN.read_text(encoding="utf-8")) if AENDERUNGEN.exists() else []
    eintraege.insert(0, {"version": neu, "datum": datetime.date.today().isoformat(), "punkte": liste})
    AENDERUNGEN.write_text(json.dumps(eintraege, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    VERSION.write_text(neu + "\n", encoding="utf-8")

    if a.notes:
        a.notes.write_text("\n".join(f"- {x}" for x in liste) + "\n", encoding="utf-8")
    print(neu)
    return 0


if __name__ == "__main__":
    sys.exit(main())
