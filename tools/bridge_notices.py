"""bridge_notices.py - writes the licences of what SC-Telemetry-Bridge.exe carries inside it.

The .exe holds Python and the packages the bridge uses. Their licences ask that their texts travel with
every copy, so tools/build_bridge.ps1 runs this with the same Python that built the .exe.
Run:  python tools/bridge_notices.py <output file>
"""
import importlib.metadata as md
import os
import re
import sys

from packaging.requirements import Requirement  # installed with PyInstaller

HERE = os.path.dirname(os.path.abspath(__file__))
REQUIREMENTS = os.path.join(HERE, "..", "bridge", "requirements.txt")
PYINSTALLER_NOTE = (
    "Only PyInstaller's small start-up program (the bootloader) is inside the .exe. Its licence lets it be\n"
    "used to build and share programs under any licence: see the bootloader exception in the text below.\n"
)


def licence_texts(dist):
    """Every licence file the package ships, in its own words."""
    texts = []
    for f in dist.files or []:
        name = f.name.upper()
        if name.startswith(("LICENSE", "LICENCE", "COPYING", "NOTICE")) and "dist-info" in str(f):
            with open(f.locate(), encoding="utf-8", errors="replace") as text:
                texts.append(text.read().strip())
    return texts


def packages():
    """The bridge's packages (bridge/requirements.txt), PyInstaller, and what those packages need in turn on
    this computer. PyInstaller's own needs are left out: only its bootloader goes into the .exe."""
    with open(REQUIREMENTS, encoding="utf-8") as f:
        # Each line starts with a package name: "grpcio>=1.86.1" gives grpcio.
        direct = [re.match(r"[A-Za-z0-9_.\-]+", line).group(0) for line in f if line.strip() and not line.startswith("#")]
    names = direct + ["pyinstaller"]
    for name in direct:
        for line in md.distribution(name).requires or []:
            need = Requirement(line)
            # Skip what applies elsewhere (another system) or only to an optional extra.
            if need.marker is not None and not need.marker.evaluate({"extra": ""}):
                continue
            try:
                md.distribution(need.name)
            except md.PackageNotFoundError:
                continue
            if need.name.lower() not in (n.lower() for n in names):
                names.append(need.name)
    return names


def main(out_path):
    parts = [
        "SC-Telemetry-Bridge.exe: third-party notices",
        "",
        "The bridge's own code is GPL-3.0 with the extra permission described in README.md. The code generated",
        "from the game's schema is under the RSI Developer Terms: bridge/RSI-LICENSE.txt and RSI-NOTICE.txt.",
        "The .exe also carries the programs below, unchanged, each under its own licence.",
    ]
    py_licence = os.path.join(sys.base_prefix, "LICENSE.txt")
    parts += ["", "=" * 78, "Python %d.%d.%d (PSF License)" % sys.version_info[:3], "=" * 78]
    with open(py_licence, encoding="utf-8", errors="replace") as f:
        parts.append(f.read().strip())
    for name in packages():
        dist = md.distribution(name)
        meta = dist.metadata
        licence = meta.get("License-Expression") or (meta.get("License") or "").splitlines()[0]
        parts += ["", "=" * 78, "%s %s (%s)" % (meta["Name"], dist.version, licence), "=" * 78]
        if name == "pyinstaller":
            parts.append(PYINSTALLER_NOTE)
        texts = licence_texts(dist)
        if not texts:
            raise SystemExit("No licence file found for %s: the notices would be incomplete." % name)
        parts += texts
    with open(out_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(parts) + "\n")
    print("Wrote %s" % out_path)


if __name__ == "__main__":
    main(sys.argv[1])
