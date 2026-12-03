"""Exit 0 when a small uncompressed BMP (a shrunk simulator screenshot) is blank in its app area, else 1.

Used by tools/ios-sim-lib.sh. Blank: the rows between 10 % and 90 % of the height (below the status bar, above the
home indicator) have almost no variation in brightness, as in a frame the app has not drawn yet.
Usage: python3 png-blank.py small.bmp
"""
import statistics
import struct
import sys


def app_area_brightness(path):
    data = open(path, "rb").read()
    if data[:2] != b"BM":
        raise ValueError("not a BMP file")
    offset = struct.unpack_from("<I", data, 10)[0]
    width, height = struct.unpack_from("<ii", data, 18)
    bits, compression = struct.unpack_from("<HI", data, 28)
    if bits not in (24, 32) or compression not in (0, 3):
        raise ValueError(f"unsupported BMP: {bits} bits, compression {compression}")
    step = bits // 8
    stride = (width * step + 3) & ~3
    rows = abs(height)
    values = []
    for stored in range(rows):
        top = rows - 1 - stored if height > 0 else stored  # positive height: rows are stored bottom-up
        if not 0.1 * rows <= top <= 0.9 * rows:
            continue
        start = offset + stored * stride
        for x in range(width):
            b, g, r = data[start + x * step:start + x * step + 3]
            values.append(0.299 * r + 0.587 * g + 0.114 * b)
    return values


def main():
    values = app_area_brightness(sys.argv[1])
    return 0 if statistics.pstdev(values) < 4 else 1


if __name__ == "__main__":
    sys.exit(main())
