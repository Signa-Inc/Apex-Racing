"""Перенос [SOLVE] (ladder, затем lag) или [FIT] (fit) из логов обоих режимов."""

import argparse
import re
from pathlib import Path


BOOK = Path(__file__).resolve().parents[2] / "Assets/Scripts/Runtime/Story/StoryBook.cs"
EVENT = re.compile(r'id = "([\w-]+)", ease = [^\r\n]+')
SOLVE = re.compile(r'\[SOLVE\]\s+\S+\s+([\w-]+)\s+(\w+):[^\r\n|]*\|\s*(\w+)=(-?\d+\.\d+)\b')
FIT = re.compile(r'\[FIT\] ([АР]) ([\w-]+) (\w+):[^\r\n|]*\| '
                 r'(hand|real)=(\d+\.\d+)->(\d+\.\d+) '
                 r'(lag|realLag)=(-?\d+\.\d+)->(-?\d+\.\d+) power=(\d+\.\d+)(?![\d.])')


def fields(row, phase):
    if phase == "fit":
        return ("hand", "lag", "real", "realLag") if "RaceKind.Circuit" in row else ()
    if phase == "lag":
        return () if "RaceKind.Drift" in row else ("lag", "realLag")
    if "RaceKind.Drift" in row:
        return ("skill",)
    if "RaceKind.Drag" in row:
        return ("start",) if "loan =" in row else ("power", "real")
    return ("hand", "real")


def fitted(log, rows):
    for mode, key, car, hand, old_hand, new_hand, lag, old_lag, new_lag, power in FIT.findall(log):
        if (hand, lag) != (("hand", "lag") if mode == "А" else ("real", "realLag")):
            raise ValueError(f"Другой режим: {key} {mode}")
        for field, old in ((hand, old_hand), (lag, old_lag), ("power", power)):
            found = re.search(rf"\b{field} = (-?[\d.]+)f", rows.get(key, ""))
            if not found or abs(float(found[1]) - float(old)) > 0.0000006:
                raise ValueError(f"Устаревший замер: {key} {field}")
        yield key, car, hand, new_hand
        yield key, car, lag, new_lag


def apply(book, phase, logs):
    rows = {m[1]: m[0] for m in EVENT.finditer(book) if not m[1].startswith("town-")}
    expected = {(key, field) for key, row in rows.items() for field in fields(row, phase)}
    values = {}
    for log in logs:
        results = fitted(log, rows) if phase == "fit" else SOLVE.findall(log)
        for key, car, field, value in results:
            pair = key, field
            if pair not in expected or f'mark = "{car}"' not in rows[key]:
                raise ValueError(f"Другая мерка или этап: {key} {car} {field}")
            if pair in values and values[pair] != value:
                raise ValueError(f"Разные результаты: {key} {field}")
            values[pair] = value
    missing = expected - values.keys()
    if not values or missing:
        raise ValueError(f"Неполный лог, не хватает {len(missing)} значений: {sorted(missing)[:5]}")

    def update(match):
        key, row = match[1], match[0]
        if key not in rows:
            return row
        for field in fields(row, phase):
            value = values[key, field].rstrip("0").rstrip(".")
            row, count = re.subn(rf"\b{field} = -?[\d.]+f", f"{field} = {value}f", row)
            if count != 1:
                raise ValueError(f"Не найдено единственное поле {key} {field}")
        return row

    return EVENT.sub(update, book), len(values)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("phase", choices=("ladder", "lag", "fit"))
    parser.add_argument("logs", type=Path, nargs="+")
    args = parser.parse_args()
    # Читаем байты, чтобы оставить BOM и переводы строк как есть.
    original = BOOK.read_bytes()
    try:
        result, count = apply(original.decode("utf-8"), args.phase,
                              (path.read_text(encoding="utf-8-sig", errors="replace") for path in args.logs))
    except ValueError as error:
        parser.error(str(error))
    if result.encode("utf-8") != original:
        temp = BOOK.with_suffix(".cs.tmp")
        with temp.open("xb") as file:
            file.write(result.encode("utf-8"))
        temp.replace(BOOK)
    print(f"{args.phase}: обработано {count} значений, {BOOK.name}")
