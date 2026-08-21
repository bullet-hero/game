"""Pull and push the localization Google Sheet from outside Unity.

WHY THIS EXISTS SEPARATELY FROM UNITY'S OWN GOOGLE SHEETS PLUGIN
----------------------------------------------------------------
Unity's plugin (UnityEditor.Localization.Plugins.Google) authenticates with an API key, which is
read-only, or with interactive OAuth, which opens a browser and waits for a human to click Allow.
Neither works for an automated writer. A service account does, and Google is happy for one sheet to
be reachable by both: the Editor keeps using OAuth through its own Push/Pull buttons, this script
uses the service account, and the sheet is simply shared with both identities.

So the sheet is the shared surface, and neither side is the other's source of truth:

    Google Sheet  <--- OAuth ---->  Unity (Localization Tables window: Push / Pull)
          ^
          '------- service account ----->  this script (pull / push)

COLUMN LAYOUT
-------------
It matches Unity's default Google mapping so the same sheet works from both sides: column A is the
key, then one column per locale in project order. Row 1 is the header.

    A: Key    B: English(en)    C: Russian(ru)

KEY IDENTITY, AND THE ONE THING TO GET RIGHT
--------------------------------------------
Unity's Google KeyColumn renames an entry in place only when it can recover that entry's numeric id;
without one it matches on the key NAME and adds a new entry for a name it does not recognise. So
turn on the key column's "store id in note" option in the Google Sheets extension before the first
push. Otherwise renaming a key in the sheet silently creates a second entry and orphans the first -
the same failure mode the CSV round trip avoids by carrying an Id column.

USAGE
-----
    python Localization/sheet_sync.py pull            # sheet  -> Localization/Strings.sheet.csv
    python Localization/sheet_sync.py push            # csv    -> sheet
    python Localization/sheet_sync.py pull --check    # report differences, write nothing

Credentials are read from the BH_SHEETS_CREDENTIALS environment variable, or --credentials.
KEEP THE KEY FILE OUT OF THE REPOSITORY - it is a password to the sheet.
"""
import argparse
import csv
import io
import os
import sys

SPREADSHEET_ID_ENV = "BH_SHEETS_ID"
CREDENTIALS_ENV = "BH_SHEETS_CREDENTIALS"

DEFAULT_SHEET_NAME = "Strings"
DEFAULT_CSV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Strings.sheet.csv")

SCOPES = ["https://www.googleapis.com/auth/spreadsheets"]


def _service(credentials_path):
    try:
        from google.oauth2 import service_account
        from googleapiclient.discovery import build
    except ImportError:
        sys.exit(
            "Missing dependencies. Create a virtual environment and install them there rather than\n"
            "into the system Python:\n"
            "    python -m venv Localization/.venv\n"
            "    Localization/.venv/Scripts/python -m pip install google-auth google-api-python-client\n"
            "    Localization/.venv/Scripts/python Localization/sheet_sync.py pull")

    if not credentials_path or not os.path.isfile(credentials_path):
        sys.exit("No service account key. Set %s or pass --credentials." % CREDENTIALS_ENV)

    creds = service_account.Credentials.from_service_account_file(credentials_path, scopes=SCOPES)
    return build("sheets", "v4", credentials=creds, cache_discovery=False)


def read_sheet(svc, spreadsheet_id, sheet_name):
    got = svc.spreadsheets().values().get(
        spreadsheetId=spreadsheet_id, range="%s!A:ZZ" % sheet_name).execute()
    rows = got.get("values", [])
    if not rows:
        sys.exit("Sheet '%s' is empty - push once before pulling." % sheet_name)

    width = max(len(r) for r in rows)
    return [r + [""] * (width - len(r)) for r in rows]


def write_csv(rows, path):
    with io.open(path, "w", encoding="utf-8-sig", newline="") as f:
        csv.writer(f, quoting=csv.QUOTE_ALL).writerows(rows)


def read_csv(path):
    if not os.path.isfile(path):
        sys.exit("No such file: %s" % path)
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        return [r for r in csv.reader(f)]


def cmd_pull(args, svc):
    rows = read_sheet(svc, args.spreadsheet, args.sheet)

    if args.check:
        if not os.path.isfile(args.csv):
            print("no local copy yet: %s" % args.csv)
            return
        local = read_csv(args.csv)
        remote_keys = {r[0]: r for r in rows[1:] if r and r[0]}
        local_keys = {r[0]: r for r in local[1:] if r and r[0]}

        only_remote = sorted(set(remote_keys) - set(local_keys))
        only_local = sorted(set(local_keys) - set(remote_keys))
        changed = sorted(k for k in set(remote_keys) & set(local_keys)
                         if remote_keys[k][1:] != local_keys[k][1:])

        print("sheet %d keys, local %d keys" % (len(remote_keys), len(local_keys)))
        print("only in sheet: %s" % (only_remote or "none"))
        print("only in local: %s" % (only_local or "none"))
        print("values differ:  %s" % (changed or "none"))
        return

    write_csv(rows, args.csv)
    print("pulled %d rows into %s" % (len(rows) - 1, args.csv))


def cmd_push(args, svc):
    rows = read_csv(args.csv)
    if not rows:
        sys.exit("Nothing to push.")

    # Clear first: without it a shorter table leaves the tail of the previous one behind, which
    # reads as entries that still exist.
    svc.spreadsheets().values().clear(
        spreadsheetId=args.spreadsheet, range="%s!A:ZZ" % args.sheet, body={}).execute()
    svc.spreadsheets().values().update(
        spreadsheetId=args.spreadsheet,
        range="%s!A1" % args.sheet,
        valueInputOption="RAW",
        body={"values": rows}).execute()
    print("pushed %d rows to sheet '%s'" % (len(rows) - 1, args.sheet))


def main():
    p = argparse.ArgumentParser(description=__doc__,
                                formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("action", choices=["pull", "push"])
    p.add_argument("--spreadsheet", default=os.environ.get(SPREADSHEET_ID_ENV),
                   help="Spreadsheet id (the long token in its URL). Default: $%s" % SPREADSHEET_ID_ENV)
    p.add_argument("--sheet", default=DEFAULT_SHEET_NAME, help="Tab name inside the spreadsheet.")
    p.add_argument("--csv", default=DEFAULT_CSV, help="Local file to read or write.")
    p.add_argument("--credentials", default=os.environ.get(CREDENTIALS_ENV),
                   help="Service account json key. Default: $%s" % CREDENTIALS_ENV)
    p.add_argument("--check", action="store_true", help="pull only: report differences, write nothing.")
    args = p.parse_args()

    if not args.spreadsheet:
        sys.exit("No spreadsheet id. Set %s or pass --spreadsheet." % SPREADSHEET_ID_ENV)

    svc = _service(args.credentials)
    (cmd_pull if args.action == "pull" else cmd_push)(args, svc)


if __name__ == "__main__":
    main()
