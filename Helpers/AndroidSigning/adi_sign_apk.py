"""Build the "proof of ownership" APK Google's Android developer verification asks for.

WHAT GOOGLE ACTUALLY CHECKS
---------------------------
Two things, and nothing else: that the APK contains `assets/adi-registration.properties` holding the
account snippet, and that the APK is signed by the private key behind the certificate fingerprint
shown in the console. The binary is never distributed and never installed - so it does not have to be
a shippable build, and it does not have to run.

WHY THIS PATCHES AN EXISTING APK INSTEAD OF BUILDING ONE
--------------------------------------------------------
A release rebuild of this project is IL2CPP + ARM64 and costs tens of minutes, for a file whose only
job is to carry 26 bytes and a signature. Any APK already signed with the right key answers the
question, so this takes one off the shelf, adds the entry, and re-signs it - about a minute.

Re-signing is mandatory rather than optional: adding an entry invalidates the v1 manifest digests and
moves every offset the v2/v3 signature covers. The old META-INF/ signature files are therefore dropped
on the way through, and apksigner writes fresh ones.

THE PASSWORD IS NEVER TOUCHED BY THIS SCRIPT
--------------------------------------------
apksigner is spawned with the console attached and prompts for the keystore and key passwords itself.
Nothing is passed on the command line (which lands in shell history), read from a file, or held in a
variable here.

STRIPPING IS ABOUT THE UPLOAD LIMIT, NOT ABOUT SPEED
-----------------------------------------------------
A shipped Bullet Hero APK is ~130 MB, which the console may refuse. `--strip assets` and
`--strip max` drop payload the verifier never looks at (level data, il2cpp resources, the native
libraries) while leaving AndroidManifest.xml, resources.arsc, res/ and classes*.dex intact, so the
result is still a well-formed, correctly signed APK - it simply would not run.

USAGE
-----
    python adi_sign_apk.py                      # asks for everything it needs
    python adi_sign_apk.py --apk "Build/Android/BH ANDROID FREE RELEASE v0.5.3.apk" \
                           --snippet CY7... --strip assets

Run `--help` for the rest. Requires nothing but a stock Python 3.8+; zipalign and apksigner are
found inside the installed Unity Android module.
"""

import argparse
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
import zlib
from pathlib import Path

# The ONE thing here that Google owns and could change: where the snippet goes and what it is called.
# Everything else in this script is Android mechanics (zip layout, alignment, APK signature schemes),
# which move on the platform's schedule, not the console's. It is a --entry-name override rather than
# a constant to edit for exactly that reason.
ENTRY_NAME = "assets/adi-registration.properties"

# Suffixes this script itself produces. They are kept out of the pick list because an interrupted run
# leaves a TRUNCATED .unsigned.apk behind, and feeding one back in fails deep inside zlib rather than
# saying what it is.
OWN_OUTPUT_SUFFIXES = (".unsigned.apk", ".aligned.apk", "-ownership.apk")

# Everything the verifier does not read. AndroidManifest.xml, resources.arsc, res/ and classes*.dex
# are never in here: dropping those makes the file stop being an APK, which is a different thing from
# making it not run.
STRIP_PREFIXES = {
    "assets": ("assets/",),
    "max": ("assets/", "lib/"),
}

# Unity ships the Android SDK inside the editor install; these are the roots worth sweeping when
# neither --build-tools nor an ANDROID_* environment variable says otherwise.
UNITY_EDITOR_ROOTS = (
    r"C:\Unity\Editor",
    r"C:\Program Files\Unity\Hub\Editor",
    r"D:\Unity\Editor",
    r"D:\Program Files\Unity\Hub\Editor",
    "/Applications/Unity/Hub/Editor",
    "~/Unity/Hub/Editor",
    "~/Applications/Unity/Hub/Editor",
)

# A standalone SDK install, for a machine with no Unity Android module. These are the locations the
# SDK manager and Android Studio use by default.
STANDALONE_SDK_ROOTS = (
    r"%LOCALAPPDATA%\Android\Sdk",
    "~/Android/Sdk",
    "~/Library/Android/sdk",
)

ANDROID_PLAYER_SUFFIX = Path("Editor/Data/PlaybackEngines/AndroidPlayer/SDK/build-tools")


def log(message):
    print(message, flush=True)


def fail(message):
    print("ERROR: " + message, file=sys.stderr, flush=True)
    sys.exit(1)


# --------------------------------------------------------------------------------------------------
# Tooling discovery


def _version_key(name):
    return tuple(int(part) if part.isdigit() else 0 for part in re.split(r"[.\-]", name)[:3])


def _build_tools_candidates():
    for env in ("ANDROID_SDK_ROOT", "ANDROID_HOME", "ANDROID_SDK"):
        root = os.environ.get(env)
        if root:
            yield Path(root) / "build-tools"

    for editor_root in UNITY_EDITOR_ROOTS:
        root = Path(os.path.expandvars(editor_root)).expanduser()
        if not root.is_dir():
            continue
        for version_dir in root.iterdir():
            candidate = version_dir / ANDROID_PLAYER_SUFFIX
            if candidate.is_dir():
                yield candidate

    for sdk_root in STANDALONE_SDK_ROOTS:
        yield Path(os.path.expandvars(sdk_root)).expanduser() / "build-tools"


def _tool(build_tools, stem):
    for name in (stem + ".bat", stem + ".exe", stem):
        path = build_tools / name
        if path.is_file():
            return path
    return None


def resolve_build_tools(explicit):
    if explicit:
        path = Path(explicit)
        if not _tool(path, "zipalign") or not _tool(path, "apksigner"):
            fail("no zipalign/apksigner in " + str(path))
        return path

    found = []
    for parent in _build_tools_candidates():
        if not parent.is_dir():
            continue
        for version_dir in parent.iterdir():
            if _tool(version_dir, "zipalign") and _tool(version_dir, "apksigner"):
                found.append(version_dir)

    if not found:
        fail("could not find Android build-tools; pass --build-tools <dir>")

    found.sort(key=lambda p: _version_key(p.name))
    chosen = found[-1]
    log("build-tools: " + str(chosen))
    return chosen


def run_tool(path, args, capture=False):
    # A .bat is not an executable image on Windows - CreateProcess cannot start one, so it goes
    # through cmd. Everything else is spawned directly.
    command = ["cmd", "/c", str(path)] if path.suffix.lower() == ".bat" else [str(path)]
    command += [str(a) for a in args]
    if capture:
        # errors="replace" rather than a codec guess: a certificate DN carries whatever bytes the
        # signer typed, and the console codepage on a localized Windows is not UTF-8. Everything this
        # script reads back out (a digest, a return code) is ASCII regardless.
        return subprocess.run(command, capture_output=True, text=True,
                              encoding="utf-8", errors="replace")
    return subprocess.run(command)


# --------------------------------------------------------------------------------------------------
# Inputs


def pick_apk(explicit, repo_root):
    if explicit:
        path = Path(explicit).expanduser()
        if not path.is_file():
            fail("no such APK: " + str(path))
        return path

    search_dirs = [repo_root / "Build" / "Android", repo_root / "Build", Path.cwd()]
    seen = {}
    for directory in search_dirs:
        if not directory.is_dir():
            continue
        for apk in sorted(directory.glob("*.apk")):
            if apk.name.endswith(OWN_OUTPUT_SUFFIXES):
                continue
            seen.setdefault(apk.resolve(), apk)

    candidates = sorted(seen.values(), key=lambda p: p.stat().st_mtime, reverse=True)
    if not candidates:
        fail("no .apk found in Build/Android; pass --apk <path>")

    log("")
    log("Pick the APK to base the ownership build on:")
    for index, apk in enumerate(candidates, 1):
        log("  %2d) %-60s %6.1f MB" % (index, apk.name, apk.stat().st_size / 1048576))
    log("")

    while True:
        answer = input("number [1]: ").strip() or "1"
        if answer.isdigit() and 1 <= int(answer) <= len(candidates):
            return candidates[int(answer) - 1]
        log("not a listed number")


def read_snippet(args):
    if args.snippet_file:
        raw = Path(args.snippet_file).read_bytes()
        text = raw.decode("utf-8-sig")
    elif args.snippet:
        text = args.snippet
    else:
        log("")
        log("Paste the snippet from the Play Console (a single identifier, e.g. CY7NQXD...):")
        text = input("snippet: ")

    snippet = text.strip()
    if not snippet:
        fail("empty snippet")
    if "\n" in snippet or "\r" in snippet:
        fail("snippet must be a single line")
    # A WARNING rather than a rejection: the shape of the snippet is Google's to change, and a script
    # that refuses a new-but-valid identifier is worse than one that packs an odd-looking string the
    # console then rejects. Unattended runs still fail closed - nobody is there to read the warning.
    if not re.fullmatch(r"[A-Za-z0-9_=+/.:-]+", snippet):
        log("WARNING: this does not look like an account identifier: " + repr(snippet))
        if not sys.stdin.isatty():
            fail("refusing to guess in a non-interactive run; re-run by hand to confirm it")
        if input("pack it anyway? [y/N]: ").strip().lower() not in ("y", "yes"):
            sys.exit(1)
    if "=" in snippet:
        log("NOTE: as of this writing the file holds a bare identifier, not key=value")
    return snippet


def ask_path(prompt, default):
    # Quotes are stripped because a path dragged in from Explorer, or copied out of this guide, comes
    # wrapped in them - and a keystore path with quotes in it does not exist.
    if default:
        answer = input("%s [%s]: " % (prompt, default)).strip().strip('"')
        return answer or default
    while True:
        answer = input(prompt + ": ").strip().strip('"')
        if answer:
            return answer


# --------------------------------------------------------------------------------------------------
# Repack


def repack(src_apk, out_apk, snippet, strip, entry_name=ENTRY_NAME):
    prefixes = STRIP_PREFIXES.get(strip, ())
    dropped_signature = 0
    dropped_payload = 0
    kept = 0

    try:
        probe = zipfile.ZipFile(src_apk)
    except zipfile.BadZipFile as error:
        fail("%s is not a readable zip (%s)" % (src_apk.name, error))
        return
    with probe as zin:
        if "AndroidManifest.xml" not in zin.namelist():
            fail(src_apk.name + " has no AndroidManifest.xml - that is not an APK")

    with zipfile.ZipFile(src_apk) as zin, zipfile.ZipFile(out_apk, "w", allowZip64=True) as zout:
        if any(info.filename == entry_name for info in zin.infolist()):
            log("NOTE: source APK already carries " + entry_name + " - replacing it")

        for info in zin.infolist():
            name = info.filename
            if name == entry_name:
                continue
            # The old signature covers offsets this repack changes; apksigner writes a new one.
            if name.startswith("META-INF/") and name.upper().endswith((".SF", ".RSA", ".DSA", ".EC", "MANIFEST.MF")):
                dropped_signature += 1
                continue
            if prefixes and name.startswith(prefixes):
                dropped_payload += 1
                continue

            # compress_type is carried over deliberately: resources.arsc and the .so files are STORED
            # and page-aligned, and re-deflating them would undo what zipalign is about to redo.
            target = zipfile.ZipInfo(name, date_time=info.date_time)
            target.compress_type = info.compress_type
            target.external_attr = info.external_attr
            target.internal_attr = info.internal_attr
            target.create_system = info.create_system

            # Streamed rather than read whole: a single libil2cpp.so runs to hundreds of megabytes.
            try:
                with zin.open(info) as source, zout.open(target, "w", force_zip64=True) as sink:
                    shutil.copyfileobj(source, sink, length=1 << 20)
            except (zlib.error, zipfile.BadZipFile, EOFError) as error:
                fail("%s is damaged - entry %s could not be read (%s).\n"
                     "       A truncated file left behind by an interrupted run looks exactly like "
                     "this; rebuild it or pick another APK."
                     % (src_apk.name, name, error))
            kept += 1

        entry = zipfile.ZipInfo(entry_name, date_time=(1980, 1, 1, 0, 0, 0))
        entry.compress_type = zipfile.ZIP_DEFLATED
        entry.external_attr = 0o644 << 16
        zout.writestr(entry, snippet.encode("utf-8"))

    log("repacked: %d entries kept, %d signature files dropped, %d payload entries stripped"
        % (kept, dropped_signature, dropped_payload))


def align(build_tools, unsigned, aligned):
    zipalign = _tool(build_tools, "zipalign")
    # -P 16 is what Android 15 devices want of uncompressed .so files; older build-tools only know
    # -p (4 KB), so that is the fallback rather than an error.
    result = run_tool(zipalign, ["-f", "-P", "16", "4", unsigned, aligned], capture=True)
    if result.returncode != 0:
        log("zipalign -P 16 unavailable, falling back to -p")
        result = run_tool(zipalign, ["-f", "-p", "4", unsigned, aligned], capture=True)
        if result.returncode != 0:
            fail("zipalign failed:\n" + (result.stderr or result.stdout))
    log("aligned")


def sign(build_tools, aligned, signed, keystore, alias):
    apksigner = _tool(build_tools, "apksigner")
    log("")
    log("apksigner will ask for the keystore password, then the key password.")
    log("(if the key password is the same as the keystore's, press Enter)")
    log("")
    result = run_tool(apksigner, [
        "sign",
        "--ks", keystore,
        "--ks-key-alias", alias,
        "--out", signed,
        aligned,
    ])
    if result.returncode != 0:
        fail("apksigner failed (wrong password, or wrong alias for this keystore)")


# --------------------------------------------------------------------------------------------------
# Verify


def normalize_fingerprint(text):
    return re.sub(r"[^0-9a-f]", "", text.lower())


def verify(build_tools, signed, snippet, expected, entry_name=ENTRY_NAME):
    apksigner = _tool(build_tools, "apksigner")
    result = run_tool(apksigner, ["verify", "--print-certs", signed], capture=True)
    if result.returncode != 0:
        fail("apksigner verify failed:\n" + (result.stderr or result.stdout))

    digests = re.findall(r"SHA-256 digest:\s*([0-9a-fA-F]{64})", result.stdout)
    if not digests:
        fail("no certificate digest in apksigner output:\n" + result.stdout)
    digest = digests[0].lower()

    with zipfile.ZipFile(signed) as z:
        try:
            payload = z.read(entry_name)
        except KeyError:
            fail(entry_name + " is missing from the signed APK")

    log("")
    log("=" * 78)
    log("signed APK : " + str(signed))
    log("size       : %.1f MB" % (signed.stat().st_size / 1048576))
    log("entry      : %s = %s" % (entry_name, repr(payload.decode("utf-8", "replace"))))
    log("cert SHA256: " + digest)

    ok = payload == snippet.encode("utf-8")
    if not ok:
        log("MISMATCH   : the packed entry is not the snippet that was given")

    if expected:
        want = normalize_fingerprint(expected)
        if want == digest:
            log("fingerprint: MATCHES the expected certificate")
        else:
            ok = False
            log("fingerprint: MISMATCH - expected " + want)
            log("             the APK was signed with a different key than the console lists")
    else:
        log("fingerprint: compare this against the console yourself (--expect-sha256 checks it)")

    log("=" * 78)
    return ok


# --------------------------------------------------------------------------------------------------


def main():
    repo_root = Path(__file__).resolve().parents[2]

    parser = argparse.ArgumentParser(
        description="Add adi-registration.properties to an APK and re-sign it for Google's "
                    "package ownership check. Anything not passed is asked for.")
    parser.add_argument("--apk", help="APK to base the build on (default: pick from Build/Android)")
    parser.add_argument("--snippet", help="account snippet from the Play Console")
    parser.add_argument("--snippet-file", help="file holding the snippet instead of --snippet")
    parser.add_argument("--keystore", help="keystore holding the release key")
    parser.add_argument("--alias", help="key alias inside the keystore")
    parser.add_argument("--out", help="output APK (default: <workdir>/<name>-ownership.apk)")
    parser.add_argument("--workdir", help="scratch directory (default: a temp dir, removed after)")
    parser.add_argument("--strip", choices=("none", "assets", "max"), default="none",
                        help="drop payload to shrink the upload: assets/ , or assets/ and lib/")
    parser.add_argument("--expect-sha256", help="certificate fingerprint the console shows; checked "
                                                "after signing (colons optional)")
    parser.add_argument("--entry-name", default=ENTRY_NAME,
                        help="path of the registration file inside the APK; override if Google "
                             "moves or renames it (default: %(default)s)")
    parser.add_argument("--build-tools", help="Android build-tools directory (auto-detected)")
    parser.add_argument("--keep-temp", action="store_true", help="keep the intermediate APKs")
    args = parser.parse_args()

    build_tools = resolve_build_tools(args.build_tools)
    apk = pick_apk(args.apk, repo_root)
    log("source APK : %s (%.1f MB)" % (apk, apk.stat().st_size / 1048576))

    snippet = read_snippet(args)

    keystore = args.keystore or ask_path("keystore path", None)
    keystore_path = Path(keystore).expanduser()
    if not keystore_path.is_file():
        fail("no such keystore: " + str(keystore_path))
    alias = args.alias or ask_path("key alias", None)

    out = Path(args.out).expanduser() if args.out else apk.parent / (apk.stem + "-ownership.apk")
    out.parent.mkdir(parents=True, exist_ok=True)

    # The scratch files go to the system temp directory rather than beside the APK, and they are
    # removed even when a run dies or is interrupted. Both matter for the same reason: a half-written
    # .unsigned.apk sitting in Build/Android is a broken zip that looks like an ordinary build.
    workdir = Path(args.workdir).expanduser() if args.workdir else Path(tempfile.mkdtemp(prefix="adi-"))
    workdir.mkdir(parents=True, exist_ok=True)
    unsigned = workdir / (out.stem + ".unsigned.apk")
    aligned = workdir / (out.stem + ".aligned.apk")
    for stale in (unsigned, aligned, out):
        if stale.exists():
            stale.unlink()

    try:
        log("")
        repack(apk, unsigned, snippet, args.strip, args.entry_name)
        align(build_tools, unsigned, aligned)
        sign(build_tools, aligned, out, keystore_path, alias)
        ok = verify(build_tools, out, snippet, args.expect_sha256, args.entry_name)
    finally:
        if not args.keep_temp:
            for temp in (unsigned, aligned):
                temp.unlink(missing_ok=True)
            if args.workdir is None:
                shutil.rmtree(workdir, ignore_errors=True)
        else:
            log("kept: " + str(workdir))

    if not ok:
        sys.exit(2)
    log("")
    log("Upload this file in the Play Console's package ownership step.")


if __name__ == "__main__":
    main()
