import struct
import unittest

from check_signatures import (Signature, ban_ceiling, extract_signatures, find, is_banned, read_version,
                              text_section)


def make_pe(text: bytes, rva: int = 0x1000) -> bytes:
    """Build a minimal PE image with a single .text section and no optional header."""
    e_lfanew = 0x40
    header = bytearray(e_lfanew)
    header[0:2] = b"MZ"
    struct.pack_into("<I", header, 0x3C, e_lfanew)
    header += b"PE\0\0"
    # File header: machine, section count, timestamp, symbol table, symbol count, optional header size, flags.
    header += struct.pack("<HHIIIHH", 0x8664, 1, 0, 0, 0, 0, 0)
    raw_offset = len(header) + 40
    section = b".text\0\0\0" + struct.pack("<IIII", len(text), rva, len(text), raw_offset) + bytes(16)
    return bytes(header) + section + text


class ExtractSignaturesTests(unittest.TestCase):
    def test_attribute_is_essential(self):
        sigs = extract_signatures('[Signature("48 89 5C 24 ??")]\npublic static X Y;', "f.cs")
        self.assertEqual(sigs, [Signature("48 89 5C 24 ??", False, "f.cs:1")])

    def test_fallible_attribute_is_optional(self):
        src = '[Signature("E8 ?? ?? ?? ?? 66 89 06", Fallibility = Fallibility.Fallible)]'
        self.assertTrue(extract_signatures(src, "f.cs")[0].optional)

    def test_scantype_argument_is_ignored(self):
        src = '[Signature("48 8D 0D ?? ?? ?? ??", ScanType = ScanType.StaticAddress)]'
        self.assertEqual(extract_signatures(src, "f.cs")[0], Signature("48 8D 0D ?? ?? ?? ??", False, "f.cs:1"))

    def test_scanalltext_is_optional(self):
        src = 'var hits = SigScanner.ScanAllText("41 83 F8 ?? 0F 8D");'
        self.assertEqual(extract_signatures(src, "f.cs"), [Signature("41 83 F8 ?? 0F 8D", True, "f.cs:1")])

    def test_scantext_essential_tryscantext_optional(self):
        src = 'a = SigScanner.ScanText("41 83 F8 ??");\nif (!SigScanner.TryScanText("48 8D ?? 70", out p))'
        self.assertEqual([s.optional for s in extract_signatures(src, "f.cs")], [False, True])


class ScanTests(unittest.TestCase):
    def test_find_wildcards(self):
        self.assertEqual(find(b"\x00\x48\x8D\x77\x70\xBF\x0F\x00\x00\x00", "48 8D ?? 70 ?? ?? 00 00 00"), [1])

    def test_find_reports_every_match(self):
        self.assertEqual(find(b"\xAA\xBB\xAA\xBB", "AA BB"), [0, 2])

    def test_find_reports_overlapping_matches(self):
        self.assertEqual(find(b"\x01\x02\x01\x02\x01", "01 ?? 01"), [0, 2])

    def test_text_section(self):
        self.assertEqual(text_section(make_pe(b"\x90\xC3", rva=0x2000)), (0x2000, b"\x90\xC3"))


class VersionTests(unittest.TestCase):
    def test_read_version(self):
        self.assertEqual(read_version("<Version>3.0.0.0</Version>"), "3.0.0.0")

    def test_bans(self):
        banned = [{"Name": "Other", "AssemblyVersion": "9.9.9.9"}, {"Name": "QoLBar", "AssemblyVersion": "2.3.3.9"}]
        self.assertEqual(ban_ceiling(banned, "QoLBar"), "2.3.3.9")
        self.assertIsNone(ban_ceiling(banned[:1], "QoLBar"))
        self.assertTrue(is_banned("2.3.3.9", "2.3.3.9"))
        self.assertFalse(is_banned("2.3.3.10", "2.3.3.9"))
        self.assertFalse(is_banned("3.0.0.0", None))


if __name__ == "__main__":
    unittest.main()
