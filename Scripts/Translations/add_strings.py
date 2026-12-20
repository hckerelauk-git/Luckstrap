"""Append new keys to Strings.resx, Strings.zh-CN.resx and Strings.Designer.cs.

Usage: python add_strings.py <repo-root> <json-file>

The JSON maps resource key -> [english, simplified chinese].
Keys that already exist in a file are skipped, so the script is safe to re-run.
Line endings and the UTF-8 BOM of the original files are preserved.
"""

import json
import os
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


def add_to_resx(path: str, entries: dict, index: int) -> int:
    text, newline, bom = read_raw(path)

    additions = []
    for key, values in entries.items():
        if f'<data name="{key}"' in text:
            continue
        value = saxutils.escape(values[index], {'"': "&quot;"})
        additions.append(
            f'  <data name="{key}" xml:space="preserve">\n'
            f'    <value>{value}</value>\n'
            f'  </data>\n'
        )

    if additions:
        marker = "</root>"
        pos = text.rfind(marker)
        text = text[:pos] + "".join(additions) + text[pos:]
        write_raw(path, text, newline, bom)

    return len(additions)


def add_to_designer(path: str, entries: dict) -> int:
    text, newline, bom = read_raw(path)

    additions = []
    for key, values in entries.items():
        name = key.replace(".", "_")
        if f"public static string {name} {{" in text:
            continue
        summary = saxutils.escape(values[0]).replace("\n", " ")
        additions.append(
            "        /// <summary>\n"
            f"        ///   Looks up a localized string similar to {summary}\n"
            "        /// </summary>\n"
            f"        public static string {name} {{\n"
            "            get {\n"
            f'                return ResourceManager.GetString("{key}", resourceCulture);\n'
            "            }\n"
            "        }\n"
        )

    if additions:
        # 插在类结束的大括号之前（文件末尾是 "    }\n}"）
        idx = text.rstrip().rfind("\n    }\n}")
        if idx == -1:
            raise SystemExit("could not find class closing brace in " + path)
        text = text[:idx + 1] + "".join(additions) + text[idx + 1:]
        write_raw(path, text, newline, bom)

    return len(additions)


def main() -> None:
    root = sys.argv[1]
    with open(sys.argv[2], "r", encoding="utf-8") as f:
        entries = json.load(f)

    res = os.path.join(root, "Bloxstrap", "Resources")
    print("neutral  +", add_to_resx(os.path.join(res, "Strings.resx"), entries, 0))
    print("zh-CN    +", add_to_resx(os.path.join(res, "Strings.zh-CN.resx"), entries, 1))
    print("designer +", add_to_designer(os.path.join(res, "Strings.Designer.cs"), entries))


if __name__ == "__main__":
    main()
