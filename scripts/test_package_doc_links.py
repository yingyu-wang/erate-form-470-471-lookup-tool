"""Exercise the desktop packagers with dummy publish files, not a real release."""
import pathlib
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[1]


class PackageDocLinks(unittest.TestCase):
    def test_mac_and_linux_archives_include_offline_guides(self):
        with tempfile.TemporaryDirectory() as folder:
            repo = pathlib.Path(folder) / "repo"
            repo.mkdir()
            for directory in ("docs", "Assets", "scripts", "LinuxDesktop", "MacDesktop"):
                target = repo / directory
                target.mkdir()
                if directory == "docs":
                    shutil.copytree(ROOT / directory, target, dirs_exist_ok=True)
            for name in ("LICENSE", "CONTRIBUTORS.md", "THIRD_PARTY_NOTICES.md",
                         "RELEASE_NOTES.md", "GITHUB_SETUP.md", "MACOS_README.md",
                         "Assets/ERateLookup.icns", "Assets/ERateLookup.png",
                         "scripts/package_mac.py", "scripts/package_linux.py",
                         "LinuxDesktop/ERateLookup.Linux.csproj", "LinuxDesktop/install-shortcut.py",
                         "MacDesktop/MacDesktop.csproj"):
                shutil.copy2(ROOT / name, repo / name)
            for rid, required in (("osx-x64", ("ERateLookup",)), ("linux-x64", (
                    "ERateLookup", "libcoreclr.so", "libSkiaSharp.so", "libe_sqlite3.so"))):
                binaries = repo / "publish" / rid / "bin"
                binaries.mkdir(parents=True)
                for name in required:
                    (binaries / name).write_bytes(b"fixture only")
            subprocess.run([sys.executable, str(repo / "scripts/package_mac.py"), "osx-x64"], check=True)
            subprocess.run([sys.executable, str(repo / "scripts/package_linux.py"), "linux-x64"], check=True)
            with zipfile.ZipFile(next(pathlib.Path(folder).glob("ERateLookup-v*-macos-x64.zip"))) as archive:
                self.assert_guides(set(archive.namelist()))
            with tarfile.open(next((repo / "artifacts").glob("*.tar.gz"))) as archive:
                paths = {"/".join(x.split("/")[1:]) for x in archive.getnames()}
                self.assert_guides(paths)

    def assert_guides(self, paths):
        for name in ("docs/CLI.md", "docs/ALERTS.md", "docs/PORTFOLIO_GUIDE.md",
                     "docs/RELEASE_CHECKLIST.md", "ALERTS.md", "PORTFOLIO_GUIDE.md",
                     "GITHUB_SETUP.md", "RELEASE_NOTES.md"):
            self.assertIn(name, paths)
        notes = (ROOT / "RELEASE_NOTES.md").read_text()
        for link in re.findall(r"\]\((docs/[^)]+)\)", notes.split("## v1.2.0", 1)[0]):
            self.assertIn(link.split("#", 1)[0], paths)


if __name__ == "__main__":
    unittest.main()
