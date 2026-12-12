#!/usr/bin/env python3
import argparse
import pathlib
import re
import sys

NAMES = ["standard", "minimal", "ptc", "cordis"]

ROOT = pathlib.Path(__file__).resolve().parent.parent
RESOURCES = ROOT / "src" / "Dsh.Core" / "Resources" / "AgentProfiles"
OUT = ROOT / "src" / "Dsh.Core" / "AgentProfileYAML.cs"


def raw_literal(yaml):
  if not yaml.endswith("\n"):
    yaml += "\n"
  longest = max((len(m) for m in re.findall(r'"+', yaml)), default=0)
  quotes = '"' * max(3, longest + 1)
  return f"{quotes}\n{yaml}\n{quotes}"


def render():
  out = "\nnamespace Dsh;\n\npublic static class AgentProfileYAML {\n"
  for name in NAMES:
    yaml = (RESOURCES / f"{name}.patch.yml").read_text(encoding="utf-8")
    out += f"  public static string {name.capitalize()} =>\n{raw_literal(yaml)};\n\n"
  return out.rstrip("\n") + "\n\n}\n"


def main():
  parser = argparse.ArgumentParser()
  parser.add_argument("--check", action="store_true")
  args = parser.parse_args()

  missing = [n for n in NAMES if not (RESOURCES / f"{n}.patch.yml").exists()]
  if missing:
    print("missing presets: " + ", ".join(missing), file=sys.stderr)
    return 2

  want = render()
  have = OUT.read_text(encoding="utf-8") if OUT.exists() else ""

  if args.check:
    if want != have:
      print(f"{OUT.name} is out of date", file=sys.stderr)
      return 1
    return 0

  if want != have:
    OUT.write_text(want, encoding="utf-8")
    print(f"wrote {OUT.name}")
  return 0


if __name__ == "__main__":
  sys.exit(main())
