"""Prepare a PC ChineseMedia bundle from local UI source files and captions."""

import argparse
import hashlib
import json
import re
import struct
from pathlib import Path


OFFICIAL_EXECUTABLE_SHA256 = "c2843415fdfda5ebbc84f4d55c6cca044a7476436cf0cfdfccac83116beeb918"


def strings_after(executable, anchor):
    start = executable.index(anchor.encode("utf-8"))
    result = []
    for entry in re.finditer(rb"[^\0]+", executable[start:start + 16_000]):
        try:
            value = entry.group().decode("utf-8")
        except UnicodeDecodeError:
            continue
        if all(character.isprintable() or character == "\n" for character in value):
            result.append(value)
    return result


def official_messages(executable, original):
    if hashlib.sha256(executable).hexdigest() != OFFICIAL_EXECUTABLE_SHA256:
        raise ValueError("The UI offsets require the supported CUSA47999 eboot.bin revision")
    japanese = strings_after(executable, original[1])
    chinese = strings_after(executable, "进行声音设置")
    if chinese[2] != "调整背景音乐音量" or chinese[237] != "是否保存？":
        raise ValueError("Chinese message table does not match the expected indices")
    messages = [""] * len(original)
    for index in range(1, 238):
        source = index - 1 if index < 217 else index
        if original[index] == japanese[source] or index in {160, 182}:
            messages[index] = chinese[source]
    for index in (238, 239):
        messages[index] = chinese[index + 1]
    for index in range(244, 264):
        if original[index] == japanese[index - 1]:
            messages[index] = chinese[index - 1]
    for index, label in {
        146: "设置选项处的自动保存", 147: "关闭选项处的自动保存", 148: "开启选项处的自动保存",
        149: "设置场景开头的自动保存", 150: "关闭场景开头的自动保存", 151: "开启场景开头的自动保存",
        165: "分支图",
    }.items():
        messages[index] = label
    return messages


def fill_fallback(messages, original, fallback):
    format_id, count = struct.unpack_from("<II", fallback)
    table, = struct.unpack_from("<Q", fallback, 16)
    data = table + count * 8
    if format_id != 1 or count != len(original) or table < 24 or data > len(fallback):
        raise ValueError("Fallback message table does not match the UI catalog")
    for index in range(1, count):
        if messages[index]:
            continue
        offset, = struct.unpack_from("<Q", fallback, table + index * 8)
        if offset == 0:
            continue
        if not data <= offset < len(fallback):
            raise ValueError(f"Invalid fallback offset at message {index}")
        text = fallback[offset:fallback.index(b"\0", offset)].decode("utf-8")
        if text.strip() and text != original[index]:
            messages[index] = text.replace("西耶尔", "希耶尔").replace("阿尔奎德", "爱尔奎特")


def read_captions(path):
    cues = []
    previous_end = 0
    for number, row in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
        start, end, text = row.split("\t", 2)
        start, end = float(start), float(end)
        if not (previous_end <= start < end <= 384.5 and text.strip()):
            raise ValueError(f"Invalid or overlapping subtitle cue on line {number}")
        cues.append({"start": start, "end": end, "text": text.replace("\\n", "\n")})
        previous_end = end
    return cues


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("eboot", type=Path)
    parser.add_argument("ui_catalog", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--fallback", type=Path)
    parser.add_argument("--captions", type=Path)
    args = parser.parse_args()
    try:
        original = json.loads(args.ui_catalog.read_text(encoding="utf-8-sig"))["messages"]
        messages = official_messages(args.eboot.read_bytes(), original)
        if args.fallback:
            fill_fallback(messages, original, args.fallback.read_bytes())
        prologue = read_captions(args.captions) if args.captions else []
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps({"messages": messages, "prologue": prologue}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    except (OSError, struct.error, ValueError, IndexError, KeyError, TypeError) as error:
        parser.exit(1, f"Unable to generate Chinese presentation data: {error}\n")


if __name__ == "__main__":
    main()
