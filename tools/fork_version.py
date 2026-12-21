"""Stable upstream versions and four-component Windows releases."""
import re
import subprocess
import sys
import xml.etree.ElementTree as ET


def parse(tag, count):
    parts = tag.removeprefix("v").split(".")
    if not tag.startswith("v") or len(parts) != count:
        return None
    if not all(re.fullmatch(r"0|[1-9][0-9]{0,4}", n) for n in parts):
        return None
    version = tuple(map(int, parts))
    if max(version) > 65534 or (count == 4 and version[-1] == 0):
        return None
    return version


def format_tag(version):
    return "v" + ".".join(map(str, version))


def next_version(base, tags):
    previous = [v for tag in tags if (v := parse(tag, 4)) and v[:3] == base]
    revision = max((v[-1] for v in previous), default=0) + 1
    if revision > 65534:
        raise ValueError("Revision exceeds the Windows assembly limit")
    return (*base, revision)


def project_version():
    project = ET.parse("src/POE2Radar.Overlay/POE2Radar.Overlay.csproj")
    base = project.findtext("PropertyGroup/Version")
    revision = project.findtext("PropertyGroup/ForkRevision")
    version = parse(f"v{base}.{revision}", 4)
    if not version:
        raise ValueError("Invalid project version")
    return version


def validate(tag, version, tags):
    if parse(tag, 4) != version:
        raise ValueError(f"Expected {format_tag(version)}, got {tag}")
    prior = [v for t in tags if t != tag and (v := parse(t, 4))]
    if prior and version <= max(prior):
        raise ValueError("Refusing to publish an older tag")
    expected = next_version(version[:3], [t for t in tags if t != tag])
    if version != expected:
        raise ValueError(f"Next tag must be {format_tag(expected)}")


if __name__ == "__main__":
    version = project_version()
    tags = subprocess.check_output(["git", "tag", "--list", "v*"], text=True).splitlines()
    if sys.argv[1:] == ["next"]:
        print(format_tag(next_version(version[:3], tags)))
    elif len(sys.argv) == 3 and sys.argv[1] == "verify":
        validate(sys.argv[2], version, tags)
        print(format_tag(version))
    elif not sys.argv[1:]:
        print(format_tag(version))
    else:
        raise SystemExit("usage: fork_version.py [next | verify vX.Y.Z.N]")
