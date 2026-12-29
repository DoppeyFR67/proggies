# Notes: using the game's duty recorder (parked)

Checked on game version 2026.11.25. Nothing of this is built yet. Replays in the Proggies window do not need it.

- The server marks a duty as recordable with bit 0x40 of `ZoneInitPacket.Flags`. The game copies it to `ContentsReplayManager.Status` (CanRecord) in the function at 0x84b030, called while entering a duty.
- In such duties the game always records. The ready check only decides whether the file is kept (function at 0x849e00, second argument true).
- Playback needs an inn room, the same character, the same game build, format version 5 and a duty with `DutyRecorderAllowed` (few have it, no ultimate does).
- Files: header 0x68, chapter count and 64 chapters of 12 bytes (type, offset, ms), data from 0x36C as packets of opcode u16, length u16, ms u32, object u32, data.
- Idea: cut one short file per wipe out of the long one (zone-in packets, then from 15 s before the restart to the end of the pull) and add a chapter per mistake. No game code has to change for seeking.
- Ultimates send hidden names and data once (`LayoutWorld.RsvMap`, `RsfMap`). Without them playback crashes, so save them and put them back.
- Pause the pull recorder during playback, or fails are counted twice.
- `tools/check_patterns.py EXE patterns.json` tells after a patch whether byte patterns are still found exactly once.
