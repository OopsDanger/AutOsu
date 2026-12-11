# Modified tosu reader for AutOsu

Based on tosu 4.26.2 (upstream revision b21b4526d8db9ce124f5a8bf475ef5421837f5b7),
modified for AutOsu: physical stable layouts, pinned native lazer scene/navigation
capabilities, bounded reads, validated Mod defaults, same-screen song-select
verification, nullable tablet-device presence and a read-only pause/resume
capability (lazerResume). Handler enabled does not imply a connected tablet. No
device names or input reports are read. Unknown builds cannot enable the pinned
memory loops. Offsets are shipped and SHA-verified. Default update checks and
automatic log cleanup are disabled.

## Client pin history

- 2026.1005.0: original AutOsu pin.
- 2026-11-16: repinned to 2026.1115.0 (offsets table swapped, version literals
  updated, hardcoded field offsets re-checked and kept).
- 2026-11-17: repinned to 2026.1117.0. See below.

## Client pin: 2026.1115.0 -> 2026.1117.0 (2026-11-17)

- packages/tosu/src/assets/offsets.json replaced with the 2026.1117.0 table.
  OsuVersion=2026.1117.0, 70 keys. GameBaseVtable changed to 7937116340224.
- OFFSETS_SHA256 updated to
  21400f60b82cb87e6277e74cf5f7f366df0606807dd256eaf852b4638e65e788
  (same derivation the reader performs: sha256 of JSON.stringify(offsets)+"\n").
- PINNED_VERSION, the per-module supported-version literals in lazerScene,
  lazerResume, lazerNavigation, lazerModSettings and lazerTablet, and their
  fake-memory fixtures updated to 2026.1117.0.
- checkIfGameBase no longer hardcodes a second vtable copy. It used to require
  `expected===7902756601856` before comparing the read vtable, which rejected
  every candidate on 2026.1117.0 and left the reader unable to attach to the
  game ("Failed to resolve GameBase from 1 candidate"). The offsets table value
  is now the single source of truth; the table itself is still pinned by client
  version, SHA-256 and the GameBaseVtable field.
- The hardcoded field offsets inside lazerScene/lazerResume/lazerNavigation were
  re-checked against 2026.1117.0 and left unchanged.

## What was verified, and what was not

Verified on 2026-11-17 against a live lazer 2026.1117.0 (read-only observation):

- Reader fixtures: 91 fake-memory tests pass, 0 fail.
- Menu scene: memory patterns resolve in ~276 ms, detected version 2026.1117.0,
  resolution 1366x768 read, current beatmap title read.

Not yet re-observed on 2026.1117.0: the in-gameplay reads (lazerSceneStatus=
scene-read, lazerPlayfield transform, lazerResume at a real pause, layoutReady).
Those were verified on 2026.1115.0. Full application acceptance still needs a live
gameplay run.

## Build and source

Built on 2026-11-17 with Node.js 24.21.0 and pnpm 10.10.0. `pnpm install
--frozen-lockfile --ignore-scripts` was used because no C++ toolchain is available
on this machine; packages/tsprocess was compiled with `tsc` alone and the unchanged
upstream native addon was reused (tsprocess.node SHA-256
806517DFF3D10676783557155C70E20A2D961A8B7702DB1722678451A42617DF), as recorded in
BUILD-AUTOSU.md. Then `pnpm run compile:win`.

This executable is SHA-256
1D947EF34AC629995AB88764551566315B1D2F61AD3BEEEA2E36354DB9C207C7.
Previous builds: 2026.1115.0 =
146838978ACAD1CB148CBED2546E3453C20751E766EF0C0ACA8EB19F2B738016,
2026.1005.0 = D1264A26B05DCEB94F03E2D955355826295E8B1EAD2DB44B79AF5C9FE4055D98.

SOURCE.zip contains the corresponding modified monorepo source, lockfiles, the
native C++ sources, assets and BUILD-AUTOSU.md. Installed dependencies, built
binaries, private reports, account data and environment files are excluded.
Preserve upstream licenses and dependency notices when rebuilding.

Reader capability and successful packaging do not establish full application or
tablet-hardware acceptance.
