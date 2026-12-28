"""check_sdk.py - compares our copy of the game's telemetry schema (bridge/proto) with the newest Star Citizen SDK release.

Prints what was added, removed or changed. Reads only: our copy is updated by hand, see agents/versions-and-schema.md.
.github/workflows/sdk-watch.yml runs it every day with --issue.

Run:  python tools/check_sdk.py                compare and print
      python tools/check_sdk.py --issue        also open an issue on GitHub, once per SDK release (needs gh)
Needs: pip install grpcio-tools
Ends with 0 when the comparison worked, whatever it found, and 1 when it could not be made.
"""
import json
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import urllib.request

from google.protobuf import descriptor_pb2
from grpc_tools import protoc

ROOT = pathlib.Path(__file__).resolve().parent.parent
OURS = ROOT / "bridge" / "proto"
REPO = "cig-oss/starcitizen-sdk"
# Where the SDK keeps its schema. If it moves, the check fails: better a red run than silence.
THEIRS = "crates/sc-telemetry-proto/proto/"
MAX_LINES = 200  # an issue has a size limit; the rest is one command away
KINDS = {number: name[5:].lower() for name, number in descriptor_pb2.FieldDescriptorProto.Type.items()}


def fetch(url):
    """The bytes at that address. A token, when there is one, only raises GitHub's limit on requests."""
    headers = {"User-Agent": "sc-telemetry-sdk-check"}
    token = os.environ.get("GH_TOKEN")
    if token and url.startswith("https://api.github.com/"):
        headers["Authorization"] = "Bearer " + token
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30) as answer:
        return answer.read()


def newest_release():
    tag = json.loads(fetch(f"https://api.github.com/repos/{REPO}/releases/latest"))["tag_name"]
    # The tag goes into addresses and into the issue: accept only what a version looks like.
    if not re.fullmatch(r"[A-Za-z0-9._-]+", tag):
        raise ValueError("unexpected release name: %r" % tag)
    return tag


def download(tag, folder):
    """Every .proto file of that release, under the same paths as in bridge/proto."""
    tree = json.loads(fetch(f"https://api.github.com/repos/{REPO}/git/trees/{tag}?recursive=1"))
    if tree.get("truncated"):
        raise ValueError("GitHub gave only a part of the SDK's file list")
    names = [entry["path"][len(THEIRS):] for entry in tree["tree"]
             if entry["path"].startswith(THEIRS) and entry["path"].endswith(".proto")]
    if not names:
        raise ValueError("no schema in %s any more: did the SDK move it?" % THEIRS)
    for name in names:
        target = (folder / name).resolve()
        # A path from outside must stay inside our temporary folder.
        if not target.is_relative_to(folder.resolve()):
            raise ValueError("unexpected path: %r" % name)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(fetch(f"https://raw.githubusercontent.com/{REPO}/{tag}/{THEIRS}{name}"))


def texts(folder):
    """Each file's text, comments included, without the line endings that differ between Windows and the SDK."""
    return {path.relative_to(folder).as_posix(): path.read_text(encoding="utf-8").splitlines()
            for path in sorted(folder.rglob("*.proto"))}


def surface(folder):
    """The schema as {name: description}: one entry per message, field, enum value and call."""
    with tempfile.TemporaryDirectory() as work:
        out = os.path.join(work, "schema.bin")
        files = [path.relative_to(folder).as_posix() for path in sorted(folder.rglob("*.proto"))]
        # protoc's own shared files (google/protobuf/...) come with grpcio-tools.
        shared = os.path.join(os.path.dirname(protoc.__file__), "_proto")
        if protoc.main(["protoc", "-I", str(folder), "-I", shared, "--descriptor_set_out", out] + files) != 0:
            raise ValueError("protoc could not read the schema")
        schema = descriptor_pb2.FileDescriptorSet.FromString(pathlib.Path(out).read_bytes())
    found = {}

    def enum(prefix, entry):
        found[prefix + entry.name] = "enum"
        for value in entry.value:
            found[f"{prefix}{entry.name}.{value.name}"] = f"value {value.number}"

    def message(prefix, entry):
        name = prefix + entry.name
        found[name] = "message"
        for field in entry.field:
            kind = field.type_name.lstrip(".") or KINDS[field.type]
            if field.label == field.LABEL_REPEATED:
                kind = "list of " + kind
            elif field.proto3_optional:
                kind = "optional " + kind
            found[f"{name}.{field.name}"] = f"{kind}, number {field.number}"
        for inner in entry.nested_type:
            message(name + ".", inner)
        for inner in entry.enum_type:
            enum(name + ".", inner)

    for file in schema.file:
        prefix = file.package + "."
        for entry in file.message_type:
            message(prefix, entry)
        for entry in file.enum_type:
            enum(prefix, entry)
        for service in file.service:
            for call in service.method:
                found[f"{prefix}{service.name}.{call.name}"] = f"call, {call.input_type.lstrip('.')} to {call.output_type.lstrip('.')}"
    return found


def compare(ours, theirs):
    """Three lists of lines: added, removed, changed."""
    return ([f"{name}: {theirs[name]}" for name in theirs if name not in ours],
            [f"{name}: {ours[name]}" for name in ours if name not in theirs],
            [f"{name}: {ours[name]} -> {theirs[name]}" for name in ours if name in theirs and ours[name] != theirs[name]])


def report(tag, added, removed, changed):
    """The issue's text."""
    # Removed or changed data can break users' dashboards: those come first.
    parts = [(title, lines) for title, lines in (("Removed", removed), ("Changed", changed), ("Added", added)) if lines]
    if removed or changed:
        verdict = "**Can break users' dashboards.** Keep our property names working: `agents/versions-and-schema.md`."
    elif added:
        verdict = "New data only: nothing breaks. Next middle version (0.x.0), see `agents/versions-and-schema.md`."
    else:
        verdict = "Only comments changed. Read them: a unit or a meaning may have changed with the same field."
    text = [f"The telemetry schema of the Star Citizen SDK [{tag}](https://github.com/{REPO}/releases/tag/{tag}) differs from our copy in `bridge/proto`.",
            "", verdict]
    for title, lines in parts:
        rest = len(lines) - MAX_LINES
        shown = lines[:MAX_LINES] + ([f"... and {rest} more: python tools/check_sdk.py"] if rest > 0 else [])
        text += ["", f"### {title} ({len(lines)})", "", "```text"] + shown + ["```"]
    text += ["", "Opened by `.github/workflows/sdk-watch.yml`. A field in the schema is not yet a field in the game: record a flight to check."]
    return "\n".join(text)


def open_issue(tag, body):
    """One issue per SDK release, closed ones counted: closing it is an answer."""
    title = f"Game SDK {tag}: the telemetry schema changed"
    known = subprocess.run(["gh", "issue", "list", "--state", "all", "--limit", "1000", "--json", "title"],
                           check=True, capture_output=True, encoding="utf-8").stdout
    if any(issue["title"] == title for issue in json.loads(known)):
        print("already reported:", title)
        return
    subprocess.run(["gh", "issue", "create", "--title", title, "--body-file", "-"], check=True, input=body, encoding="utf-8")


def main():
    try:
        tag = newest_release()
        with tempfile.TemporaryDirectory() as work:
            folder = pathlib.Path(work)
            download(tag, folder)
            if texts(folder) == texts(OURS):
                print(f"{tag}: same schema as ours")
                return 0
            body = report(tag, *compare(surface(OURS), surface(folder)))
    except (OSError, ValueError, KeyError) as problem:
        print("check_sdk: could not compare:", problem, file=sys.stderr)
        return 1
    print(body)
    if "--issue" in sys.argv[1:]:
        open_issue(tag, body)
    return 0


if __name__ == "__main__":
    sys.exit(main())
