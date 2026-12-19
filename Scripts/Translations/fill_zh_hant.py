"""Fill missing zh-TW / zh-HK strings by converting the zh-CN ones.

Usage:
    python fill_zh_hant.py <repo-root> tw
    python fill_zh_hant.py <repo-root> hk

Uses the Windows LCMapStringW simplified->traditional mapping for the character
conversion, then applies a small vocabulary table for Taiwan/Hong Kong phrasing.
Only keys that exist in Strings.zh-CN.resx and are missing from the target file
are added; existing translations are never touched.
"""

import ctypes
import sys
import xml.etree.ElementTree as ET
import xml.sax.saxutils as saxutils

LCMAP_TRADITIONAL_CHINESE = 0x04000000
LOCALE_ZH_TW = 0x0404

_kt32 = ctypes.WinDLL("kernel32", use_last_error=True)


def to_traditional(text: str) -> str:
    """Character level simplified -> traditional conversion."""
    if not text:
        return text
    n = _kt32.LCMapStringW(LOCALE_ZH_TW, LCMAP_TRADITIONAL_CHINESE, text, -1, None, 0)
    buf = ctypes.create_unicode_buffer(n)
    _kt32.LCMapStringW(LOCALE_ZH_TW, LCMAP_TRADITIONAL_CHINESE, text, -1, buf, n)
    return buf.value


# 简繁一对一转换解决不了的词：台湾用语。按顺序替换，长词放前面
TW_TERMS = [
    ("后臺", "後臺"),
    ("後臺", "後臺"),
    ("復制", "複製"),
    ("復雜", "複雜"),
    ("重復", "重複"),
    ("賬號", "帳號"),
    ("賬戶", "帳戶"),
    ("賬", "帳"),
    ("注銷", "登出"),
    ("菜單", "選單"),
    ("布局", "佈局"),
    ("占用", "佔用"),
    ("其余", "其餘"),
    ("損毁", "損毀"),
    ("毁", "毀"),
    ("登錄態", "登入狀態"),
    ("登錄", "登入"),
    ("賬號", "帳號"),
    ("賬戶", "帳戶"),
    ("游戲", "遊戲"),
    ("服務器", "伺服器"),
    ("網絡", "網路"),
    ("鼠標", "滑鼠"),
    ("屏幕", "螢幕"),
    ("默認", "預設"),
    ("加載", "載入"),
    ("設置", "設定"),
    ("配置", "設定"),
    ("視頻", "影片"),
    ("音頻", "音訊"),
    ("信息", "訊息"),
    ("質量", "品質"),
    ("內存", "記憶體"),
    ("軟件", "軟體"),
    ("硬件", "硬體"),
    ("進程", "處理程序"),
    ("線程", "執行緒"),
    ("優先級", "優先順序"),
    ("鏈接", "連結"),
    ("快捷方式", "捷徑"),
    ("文件夾", "資料夾"),
    ("文件", "檔案"),
    ("窗口", "視窗"),
    ("硬盤", "硬碟"),
    ("緩存", "快取"),
    ("粘貼", "貼上"),
    ("剪貼板", "剪貼簿"),
    ("刷新", "重新整理"),
    ("搜索", "搜尋"),
    ("創建", "建立"),
    ("支持", "支援"),
    ("運行", "執行"),
    ("導入", "匯入"),
    ("導出", "匯出"),
    ("保存", "儲存"),
    ("應用", "套用"),
    ("日誌", "日誌"),
    ("日志", "日誌"),
    ("在線", "線上"),
    ("離線", "離線"),
    ("分辨率", "解析度"),
    ("字體", "字型"),
    ("文件太大", "檔案太大"),
    ("連接", "連線"),
    ("遠程", "遠端"),
    ("本地", "本機"),
    ("自定義", "自訂"),
    ("任務欄", "工作列"),
    ("任務管理器", "工作管理員"),
    ("這里有", "這裡有"),
    ("哪里", "哪裡"),
    ("那里", "那裡"),
    ("這里", "這裡"),
    ("里面", "裡面"),
    ("後台", "後臺"),
]

# 香港用语在台湾用语基础上再调整
HK_TERMS = [
    ("網路", "網絡"),
    ("軟體", "軟件"),
    ("硬體", "硬件"),
    ("處理程序", "程式"),
    ("螢幕", "螢幕"),
    ("訊息", "訊息"),
    ("資料夾", "資料夾"),
    ("檔案", "檔案"),
]

# 台湾用语表里没有、但香港也跟着简繁自动转出来的词
HK_FROM_CN = [
    ("網絡", "網絡"),
    ("軟件", "軟件"),
    ("硬件", "硬件"),
]


def convert(text: str, variant: str) -> str:
    result = to_traditional(text)

    # 偏旁一对多里，界面文案几乎只会是「後」的那个意思
    result = result.replace("后", "後")

    # 「里」在界面文案里都是「裡面」的意思（公里之类的度量词不会出现）
    result = result.replace("里", "裡")

    for src, dst in TW_TERMS:
        result = result.replace(src, dst)

    if variant == "hk":
        for src, dst in HK_TERMS:
            result = result.replace(src, dst)

    return result


def load_resx(path: str) -> dict:
    root = ET.parse(path).getroot()
    return {d.get("name"): (d.find("value").text or "") for d in root.findall("data")}


def add_entries(path: str, entries: dict) -> int:
    with open(path, "rb") as f:
        raw = f.read()

    bom = raw.startswith(b"\xef\xbb\xbf")
    text = raw.decode("utf-8-sig")
    newline = "\r\n" if "\r\n" in text else "\n"
    text = text.replace("\r\n", "\n")

    additions = []
    for key, value in entries.items():
        if f'<data name="{key}"' in text:
            continue
        escaped = saxutils.escape(value, {'"': "&quot;"})
        additions.append(
            f'  <data name="{key}" xml:space="preserve">\n'
            f"    <value>{escaped}</value>\n"
            f"  </data>\n"
        )

    if additions:
        pos = text.rfind("</root>")
        text = text[:pos] + "".join(additions) + text[pos:]
        data = text.replace("\n", newline).encode("utf-8")
        if bom:
            data = b"\xef\xbb\xbf" + data
        with open(path, "wb") as f:
            f.write(data)

    return len(additions)


def main() -> None:
    root = sys.argv[1]
    variant = sys.argv[2].lower()
    if variant not in ("tw", "hk"):
        raise SystemExit("variant must be tw or hk")

    res = f"{root}/Bloxstrap/Resources"
    cn = load_resx(f"{res}/Strings.zh-CN.resx")
    target_file = f"{res}/Strings.zh-TW.resx" if variant == "tw" else f"{res}/Strings.zh-HK.resx"
    target = load_resx(target_file)

    missing = {key: convert(value, variant) for key, value in cn.items() if key not in target}
    added = add_entries(target_file, missing)
    print(f"{variant}: missing {len(missing)}, added {added}")


if __name__ == "__main__":
    main()
