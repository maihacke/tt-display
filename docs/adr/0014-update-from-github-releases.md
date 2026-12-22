# 0014 Update from the GitHub releases, started by the user

Date: 2026-12-22 - Status: accepted

**Context:** updating meant finding the release, unzipping it and running its setup. Releases are not signed. The tool
must stay small, and the part that drives the display runs all day with admin rights.
**Decision:** only the installed settings window asks GitHub, once when it opens, for the latest release. A button
appears if it is newer. After a question it downloads the zip, compares the SHA-256 GitHub reports and runs the
release's `setup.ps1`, which asks for admin rights. The transfer is done by `curl.exe` of Windows. Nothing is
downloaded or installed without a click; the display process never goes online.
**Consequences:** no network library in the program. Whoever can publish a release of the repository can get code run
as admin once the user confirms: the checksum only catches damaged downloads. Signing would be the way to change that.
