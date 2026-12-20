"""Check translation coverage for Bloxstrap/Resources/Strings.*.resx.

Usage:
    python check.py <repo-root>            # report only, fails on structural problems
    python check.py <repo-root> --strict   # also fail if any shipped locale is below 100%

Structural problems that always fail:
  - a locale file with empty values
  - a locale file with keys that do not exist in the neutral (English) file
  - zh-CN missing keys from the neutral file (it is maintained as a full mirror)
  - neutral keys without a matching property in Strings.Designer.cs
"""

import glob
import os
import sys
import xml.etree.ElementTree as ET


def load_resx(path: str):
    root = ET.parse(path).getroot()
    data = {}
    for node in root.findall("data"):
        value = node.find("value")
        data[node.get("name")] = (value.text or "") if value is not None else ""
    return data


def main() -> int:
    root = sys.argv[1]
    strict = "--strict" in sys.argv[2:]
    res_dir = os.path.join(root, "Bloxstrap", "Resources")

    neutral = load_resx(os.path.join(res_dir, "Strings.resx"))
    neutral_keys = set(neutral)
    problems = []

    designer_path = os.path.join(res_dir, "Strings.Designer.cs")
    with open(designer_path, "r", encoding="utf-8-sig") as f:
        designer = f.read()
    missing_props = sorted(k for k in neutral_keys if f"public static string {k.replace('.', '_')} {{" not in designer)
    if missing_props:
        problems.append(f"Strings.Designer.cs is missing {len(missing_props)} properties: {', '.join(missing_props[:10])}")

    empty_neutral = sorted(k for k, v in neutral.items() if not v.strip())
    if empty_neutral:
        problems.append(f"neutral has empty values: {', '.join(empty_neutral[:10])}")

    rows = []
    for path in sorted(glob.glob(os.path.join(res_dir, "Strings.*.resx"))):
        locale = os.path.basename(path)[len("Strings."):-len(".resx")]
        data = load_resx(path)

        empty = sorted(k for k, v in data.items() if not v.strip())
        extra = sorted(set(data) - neutral_keys)
        missing = sorted(neutral_keys - set(data))

        if empty:
            problems.append(f"{locale}: {len(empty)} empty values ({', '.join(empty[:5])})")
        if extra:
            problems.append(f"{locale}: {len(extra)} keys not in neutral ({', '.join(extra[:5])})")

        if locale == "zh-CN" and missing:
            problems.append(f"zh-CN: missing {len(missing)} keys ({', '.join(missing[:10])})")

        rows.append((locale, len(data), len(missing)))

    rows.sort(key=lambda r: (-r[1], r[0]))
    total = len(neutral_keys)
    print(f"neutral: {total} keys\n")
    print(f"{'locale':<8} {'keys':>5} {'missing':>8} {'coverage':>9}")
    for locale, count, missing in rows:
        coverage = (count / total * 100.0) if total else 0.0
        print(f"{locale:<8} {count:>5} {missing:>8} {coverage:>8.1f}%")

    if strict:
        for locale, count, missing in rows:
            if missing:
                problems.append(f"{locale}: {missing} keys still untranslated (strict mode)")

    print()
    if problems:
        print("FAILED:")
        for problem in problems:
            print("  - " + problem)
        return 1

    print("OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
