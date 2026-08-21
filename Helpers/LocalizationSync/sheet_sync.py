"""Pull and push the localization Google Sheet from outside Unity.

WHY THIS EXISTS ALONGSIDE UNITY'S OWN GOOGLE SHEETS PLUGIN
-----------------------------------------------------------
Unity's plugin (UnityEditor.Localization.Plugins.Google) authenticates with an API key, which is
read only, or with interactive OAuth, which opens a browser and waits for a human. Neither serves an
automated writer. This script talks to the same sheet with its own credentials, so the Editor and a
script can both work on it, natively, from either end:

    Google Sheet  <-- OAuth -->  Unity  (Localization Tables: Push / Pull)
          ^
          '------ this script ------>  pull / edit / push  <---->  Strings.csv  <--> Unity Import/Export

IT ADOPTS THE SHEET'S LAYOUT RATHER THAN IMPOSING ONE
------------------------------------------------------
The sheet is written by Unity's own Google mapping: column A is the key, then one column per locale.
This script reads the HEADER ROW and matches columns to the Unity csv by NAME, which works because
both exporters spell a locale the same way ("English(en)", "Russian(ru)"). Add a locale to the
project and neither side needs editing here.

THE KEY ID LIVES IN THE NOTE ON THE KEY CELL, AND THAT IS LOAD BEARING
-----------------------------------------------------------------------
Unity's Google KeyColumn renames an entry in place when it can recover that entry's numeric id, and
stores that id as a note on the key cell. Without it, a key edited in the sheet is matched by NAME
and an unrecognised name becomes a NEW entry, orphaning the old one - which would break the
`entry="Id(n)"` binding every uxml uses.

So this script carries the notes both ways: `pull` puts them in the csv's Id column, `push` writes
them back as notes. A row with no id is a new entry; Unity mints one on import.

CREDENTIALS
-----------
Read from BH_SHEETS_JSON_CREDENTIALS_PATH (or --credentials). Both kinds work:

  * SERVICE ACCOUNT json ("type": "service_account") - fully headless. Share the sheet with the
    account's client_email as an Editor.
  * OAUTH DESKTOP CLIENT json ("installed") - the same file Unity uses. Needs `auth` run ONCE at a
    machine with a browser; the refresh token is then cached in .token.json and later runs are
    headless. While the Google app is in Testing status that token expires after 7 days, so `auth`
    has to be repeated until the app is published.

USAGE
-----
    python sheet_sync.py auth     # once, OAuth only: opens a browser, caches the token
    python sheet_sync.py pull     # sheet -> csv   (always backs the csv up first)
    python sheet_sync.py push     # csv   -> sheet (values and key-id notes)
    python sheet_sync.py diff     # report differences, write nothing
"""
import argparse
import csv
import datetime
import io
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))

CREDENTIALS_ENV = "BH_SHEETS_JSON_CREDENTIALS_PATH"
SHEET_ID_ENV = "BH_SHEETS_ID"

DEFAULT_SHEET_ID = "1lDXgD5QF8peluFOFSmnFa5ec1lgwy63SDIsHON7biRA"
DEFAULT_TAB = "Strings"
DEFAULT_CSV = os.path.join(REPO, "Assets", "Addressables", "Strings", "Strings.csv")

TOKEN_PATH = os.path.join(HERE, ".token.json")
BACKUP_DIR = os.path.join(HERE, "Backups")

SCOPES = ["https://www.googleapis.com/auth/spreadsheets"]

KEY_COLUMN = "Key"
ID_COLUMN = "Id"
COMMENTS_SUFFIX = " Comments"


# --------------------------------------------------------------------------- auth

def _build():
    try:
        from googleapiclient.discovery import build
        return build
    except ImportError:
        sys.exit(
            "Dependencies are missing. Install them into the local virtualenv rather than the\n"
            "system Python:\n"
            "    python -m venv Helpers/LocalizationSync/.venv\n"
            "    Helpers/LocalizationSync/.venv/Scripts/python -m pip install -r "
            "Helpers/LocalizationSync/requirements.txt")


def _credentials_path(explicit):
    path = explicit or os.environ.get(CREDENTIALS_ENV)
    if not path:
        sys.exit("No credentials. Set %s or pass --credentials." % CREDENTIALS_ENV)
    if not os.path.isfile(path):
        sys.exit("Credentials file not found: %s" % path)
    return path


def _kind(path):
    import json
    data = json.load(io.open(path, encoding="utf-8"))
    if data.get("type") == "service_account":
        return "service_account"
    if "installed" in data or "web" in data:
        return "oauth"
    sys.exit("Unrecognised credentials file: %s" % path)


def _credentials(path, interactive):
    if _kind(path) == "service_account":
        from google.oauth2 import service_account
        return service_account.Credentials.from_service_account_file(path, scopes=SCOPES)

    from google.auth.transport.requests import Request
    from google.oauth2.credentials import Credentials
    from google_auth_oauthlib.flow import InstalledAppFlow

    here = os.path.relpath(__file__, REPO).replace("\\", "/")
    creds = Credentials.from_authorized_user_file(TOKEN_PATH, SCOPES) \
        if os.path.isfile(TOKEN_PATH) else None

    if creds and creds.valid:
        return creds

    if creds and creds.expired and creds.refresh_token and not interactive:
        try:
            creds.refresh(Request())
            io.open(TOKEN_PATH, "w", encoding="utf-8").write(creds.to_json())
            return creds
        except Exception as e:
            # A refresh token issued while the Google app is in Testing status dies after 7 days,
            # and it fails here rather than at the console - so name the command that fixes it.
            sys.exit("Cached token could not be refreshed (%s).\nRun: python %s auth" % (e, here))

    if not interactive:
        sys.exit("No usable cached token. Run this once at a machine with a browser:\n"
                 "    python %s auth" % here)

    creds = InstalledAppFlow.from_client_secrets_file(path, SCOPES).run_local_server(port=0)
    io.open(TOKEN_PATH, "w", encoding="utf-8").write(creds.to_json())
    print("Token cached in %s" % TOKEN_PATH)
    return creds


def _service(args, interactive=False):
    build = _build()
    return build("sheets", "v4",
                 credentials=_credentials(_credentials_path(args.credentials), interactive),
                 cache_discovery=False)


# --------------------------------------------------------------------------- sheet io

def _tab_id(svc, sheet_id, tab):
    meta = svc.spreadsheets().get(spreadsheetId=sheet_id, fields="sheets(properties(sheetId,title))").execute()
    for sh in meta["sheets"]:
        if sh["properties"]["title"] == tab:
            return sh["properties"]["sheetId"]
    sys.exit("No tab named '%s' in the spreadsheet." % tab)


def sheet_read(svc, sheet_id, tab):
    """Returns (header, rows, ids) where ids[i] is the note on row i's key cell."""
    got = svc.spreadsheets().values().get(spreadsheetId=sheet_id, range="%s!A:ZZ" % tab).execute()
    values = got.get("values", [])
    if not values:
        sys.exit("Tab '%s' is empty - push once before pulling." % tab)

    # The API truncates trailing empty cells, so pad to a rectangle before indexing by column.
    width = max(len(r) for r in values)
    values = [r + [""] * (width - len(r)) for r in values]

    notes = svc.spreadsheets().get(
        spreadsheetId=sheet_id, ranges=["%s!A:A" % tab],
        fields="sheets(data(rowData(values(note))))").execute()
    row_data = notes["sheets"][0].get("data", [{}])[0].get("rowData", [])

    ids = []
    for i in range(len(values)):
        note = ""
        if i < len(row_data):
            cells = row_data[i].get("values", [])
            if cells:
                note = cells[0].get("note") or ""
        ids.append(note.strip())

    return values[0], values[1:], ids[1:]


def sheet_write(svc, sheet_id, tab, header, rows, ids):
    tab_id = _tab_id(svc, sheet_id, tab)

    # Clear first: without it a shorter table leaves the tail of the previous one behind, and those
    # leftovers read as entries that still exist.
    svc.spreadsheets().values().clear(
        spreadsheetId=sheet_id, range="%s!A:ZZ" % tab, body={}).execute()
    svc.spreadsheets().values().update(
        spreadsheetId=sheet_id, range="%s!A1" % tab,
        valueInputOption="RAW", body={"values": [header] + rows}).execute()

    # Notes are not values, so they need their own write - and they must be written for EVERY row,
    # including the empty ones, or a cleared row keeps the note of whatever used to sit there.
    svc.spreadsheets().batchUpdate(spreadsheetId=sheet_id, body={"requests": [{
        "updateCells": {
            "range": {"sheetId": tab_id, "startRowIndex": 1, "startColumnIndex": 0, "endColumnIndex": 1},
            "rows": [{"values": [{"note": i or None}]} for i in ids],
            "fields": "note",
        }}]}).execute()


# --------------------------------------------------------------------------- csv io

def read_csv(path):
    if not os.path.isfile(path):
        sys.exit("No such file: %s" % path)
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        rows = [r for r in csv.reader(f)]
    if not rows:
        sys.exit("Empty csv: %s" % path)
    return rows[0], rows[1:]


def write_csv(header, rows, path):
    with io.open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f, quoting=csv.QUOTE_ALL)
        w.writerow(header)
        w.writerows(rows)


def backup(path):
    """Copy the csv aside before a pull overwrites it. Every pull, no exceptions."""
    if not os.path.isfile(path):
        return None
    os.makedirs(BACKUP_DIR, exist_ok=True)
    stamp = datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
    dst = os.path.join(BACKUP_DIR, "Strings-%s.csv" % stamp)
    shutil.copy2(path, dst)
    return dst


def locales_of(header):
    """Locale column names, i.e. everything that is not the key, the id, or a comments column."""
    return [h for h in header
            if h and h != KEY_COLUMN and h != ID_COLUMN and not h.endswith(COMMENTS_SUFFIX)]


# --------------------------------------------------------------------------- commands

def cmd_auth(args):
    _service(args, interactive=True)
    print("Authorised.")


def cmd_pull(args):
    svc = _service(args)
    s_header, s_rows, s_ids = sheet_read(svc, args.sheet_id, args.tab)

    # The csv keeps ITS OWN header - the one Unity's importer expects - and the sheet only supplies
    # values for the columns the two share. A comments column the sheet does not carry is preserved
    # from the existing csv rather than blanked.
    c_header, c_rows = read_csv(args.csv)
    existing = {r[0]: r for r in c_rows if r}

    s_index = {name: i for i, name in enumerate(s_header)}
    if KEY_COLUMN not in s_index:
        sys.exit("The sheet's first row has no '%s' column." % KEY_COLUMN)

    shared = [name for name in locales_of(c_header) if name in s_index]
    out = []
    for row, entry_id in zip(s_rows, s_ids):
        key = row[s_index[KEY_COLUMN]].strip()
        if not key:
            continue

        merged = list(existing.get(key, [""] * len(c_header)))
        merged += [""] * (len(c_header) - len(merged))
        merged[0] = key
        if ID_COLUMN in c_header:
            merged[c_header.index(ID_COLUMN)] = entry_id
        for name in shared:
            merged[c_header.index(name)] = row[s_index[name]]
        out.append(merged)

    saved = backup(args.csv)
    write_csv(c_header, out, args.csv)

    print("pulled %d rows (%s) -> %s"
          % (len(out), ", ".join(shared), os.path.relpath(args.csv, REPO)))
    if saved:
        print("previous copy kept at %s" % os.path.relpath(saved, REPO).replace("\\", "/"))


def cmd_push(args):
    svc = _service(args)
    c_header, c_rows = read_csv(args.csv)
    if not c_rows:
        sys.exit("Refusing to push an empty table.")

    locales = locales_of(c_header)
    header = [KEY_COLUMN] + locales
    has_id = ID_COLUMN in c_header

    rows, ids = [], []
    for r in c_rows:
        if not r or not r[0].strip():
            continue
        rows.append([r[0]] + [r[c_header.index(name)] for name in locales])
        ids.append(r[c_header.index(ID_COLUMN)].strip() if has_id else "")

    sheet_write(svc, args.sheet_id, args.tab, header, rows, ids)
    print("pushed %d rows (%s) -> tab '%s'" % (len(rows), ", ".join(locales), args.tab))


def cmd_diff(args):
    svc = _service(args)
    s_header, s_rows, _ = sheet_read(svc, args.sheet_id, args.tab)
    c_header, c_rows = read_csv(args.csv)

    s_index = {name: i for i, name in enumerate(s_header)}
    shared = [name for name in locales_of(c_header) if name in s_index]

    remote = {r[s_index[KEY_COLUMN]]: [r[s_index[n]] for n in shared] for r in s_rows if r[s_index[KEY_COLUMN]]}
    local = {r[0]: [r[c_header.index(n)] for n in shared] for r in c_rows if r and r[0]}

    only_remote = sorted(set(remote) - set(local))
    only_local = sorted(set(local) - set(remote))
    changed = sorted(k for k in set(remote) & set(local) if remote[k] != local[k])

    print("sheet %d keys, csv %d keys, comparing: %s" % (len(remote), len(local), ", ".join(shared)))
    print("only in sheet: %s" % (only_remote or "none"))
    print("only in csv:   %s" % (only_local or "none"))
    print("values differ: %s" % (changed if changed else "none"))


def main():
    p = argparse.ArgumentParser(description=__doc__,
                                formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("action", choices=["auth", "pull", "push", "diff"])
    p.add_argument("--sheet-id", default=os.environ.get(SHEET_ID_ENV, DEFAULT_SHEET_ID))
    p.add_argument("--tab", default=DEFAULT_TAB)
    p.add_argument("--csv", default=DEFAULT_CSV)
    p.add_argument("--credentials", default=None)
    args = p.parse_args()

    {"auth": cmd_auth, "pull": cmd_pull, "push": cmd_push, "diff": cmd_diff}[args.action](args)


if __name__ == "__main__":
    main()
