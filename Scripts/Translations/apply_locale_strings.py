"""Insert (or update) locale strings from a JSON map into Strings.<locale>.resx.

Usage: python apply_locale_strings.py <repo-root> <json-file>

JSON shape: { "<locale>": { "<key>": "<value>", ... }, ... }
Keys missing from a locale file are appended; keys that exist get their value
replaced only when the new value differs. Line endings and BOM are preserved.
"""

import json
import os
import re
import sys
import xml.sax.saxutils as saxutils


def read_raw(path: str):
    with open(path, "rb") as f:
        raw = f.read()
    bom = raw.startswith(b"\xef\xbb\xbf")
    text = raw.decode("utf-8-sig")
    newline = "\r\n" if "\r\n" in text else "\n"
    return text.replace("\r\n", "\n"), newline, bom


def write_raw(path: str, text: str, newline: str, bom: bool) -> None:
    data = text.replace("\n", newline).encode("utf-8")
    if bom:
        data = b"\xef\xbb\xbf" + data
    with open(path, "wb") as f:
        f.write(data)


def apply(path: str, entries: dict) -> tuple:
    text, newline, bom = read_raw(path)
    added = updated = 0

    for key, value in entries.items():
        escaped = saxutils.escape(value, {'"': "&quot;"})
        pattern = re.compile(
            r'(<data name="' + re.escape(key) + r'"[^>]*>\n    <value>)(.*?)(</value>)', re.S)

        if pattern.search(text):
            match = pattern.search(text)
            if match.group(2) != escaped:
                text = text[:match.start(2)] + escaped + text[match.end(2):]
                updated += 1
            continue

        if f'<data name="{key}"' in text:
            # 条目存在但结构不标准（比如带 comment），不硬改
            print(f"  skip {key}: unexpected layout")
            continue

        entry = (
            f'  <data name="{key}" xml:space="preserve">\n'
            f"    <value>{escaped}</value>\n"
            f"  </data>\n"
        )
        pos = text.rfind("</root>")
        text = text[:pos] + entry + text[pos:]
        added += 1

    if added or updated:
        write_raw(path, text, newline, bom)

    return added, updated


def main() -> None:
    root = sys.argv[1]
    with open(sys.argv[2], "r", encoding="utf-8") as f:
        data = json.load(f)

    res = os.path.join(root, "Bloxstrap", "Resources")
    for locale, entries in data.items():
        path = os.path.join(res, f"Strings.{locale}.resx")
        if not os.path.exists(path):
            print(f"{locale}: no resx, skipped")
            continue
        added, updated = apply(path, entries)
        print(f"{locale}: +{added} added, ~{updated} updated")


if __name__ == "__main__":
    main()
