#!/usr/bin/env python3
"""Builds setup.res for Retro95-Setup.exe: the program icon plus a manifest saying the installer runs as
the normal user (Windows otherwise asks for administrator rights for anything named "setup")."""
import struct, sys

def entry(rtype, name, data, flags=0x1030, lang=0x0409):
    hdr = struct.pack('<HH', 0xFFFF, rtype) + struct.pack('<HH', 0xFFFF, name)
    hdr += struct.pack('<IHHII', 0, flags, lang, 0, 0)
    out = struct.pack('<II', len(data), 8 + len(hdr)) + hdr + data
    return out + b'\0' * ((4 - len(out) % 4) % 4)

def main(ico_path, manifest_path, out_path):
    ico = open(ico_path, 'rb').read()
    _, _, count = struct.unpack_from('<HHH', ico, 0)
    res = entry(0, 0, b'', flags=0, lang=0)          # the empty first entry every .res starts with
    group = struct.pack('<HHH', 0, 1, count)
    for i in range(count):
        w, h, colors, rsv, planes, bits, size, offset = struct.unpack_from('<BBBBHHII', ico, 6 + i * 16)
        res += entry(3, i + 1, ico[offset:offset + size], flags=0x1010)            # RT_ICON
        group += struct.pack('<BBBBHHIH', w, h, colors, rsv, planes, bits, size, i + 1)
    res += entry(14, 1, group)                                                      # RT_GROUP_ICON
    res += entry(24, 1, open(manifest_path, 'rb').read(), flags=0x0030)             # RT_MANIFEST
    open(out_path, 'wb').write(res)

if __name__ == '__main__':
    main(*sys.argv[1:4])
