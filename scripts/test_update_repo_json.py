import unittest

from update_repo_json import build_entry, changelog_section

MANIFEST = {"Author": "UnknownX, Neprena", "Name": "QoL Bar", "InternalName": "QoLBar",
            "AssemblyVersion": "3.0.0.0", "Punchline": "p", "Description": "d", "DalamudApiLevel": 15,
            "IconUrl": "https://raw.githubusercontent.com/Neprena/QoLBar/master/images/icon.png",
            "CategoryTags": ["UI", "utility"]}


class ChangelogTests(unittest.TestCase):
    def test_changelog_section(self):
        md = "# Changelog\n\n## 3.1.0.0\n- b\n\n## 3.0.0.0\n- a\n"
        self.assertEqual(changelog_section(md, "3.0.0.0"), "- a")
        self.assertEqual(changelog_section(md, "3.1.0.0"), "- b")
        with self.assertRaises(KeyError):
            changelog_section(md, "9.9.9.9")


class EntryTests(unittest.TestCase):
    def test_build_entry(self):
        e = build_entry(MANIFEST, "Neprena/QoLBar", "- a", 1790000000)
        link = "https://github.com/Neprena/QoLBar/releases/download/v3.0.0.0/latest.zip"
        self.assertEqual((e["DownloadLinkInstall"], e["DownloadLinkUpdate"], e["DownloadLinkTesting"]), (link, link, link))
        self.assertEqual(e["AssemblyVersion"], "3.0.0.0")
        self.assertEqual(e["InternalName"], "QoLBar")
        self.assertEqual(e["DalamudApiLevel"], 15)
        self.assertEqual(e["RepoUrl"], "https://github.com/Neprena/QoLBar")
        self.assertEqual(e["ApplicableVersion"], "any")
        self.assertEqual((e["Changelog"], e["LastUpdate"]), ("- a", 1790000000))


if __name__ == "__main__":
    unittest.main()
