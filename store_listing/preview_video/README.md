# Store preview and launch videos

Separate video project outside the game code (owner 2026-12-04, same layout as
sandık's `store_listing/preview_video/`). Remotion and ffmpeg-static live only here;
never add them to the game. `store_listing/**` does not trigger a TestFlight build.

```bash
cd store_listing/preview_video
npm ci                                   # remotion, @remotion/cli, ffmpeg-static
export PATH="$(npm run -s ffmpeg-path):$PATH"   # Hyperframes needs a full ffmpeg; Remotion's is not enough
npx remotion studio                      # Remotion composition (once src/ exists)
npx hyperframes check && npx hyperframes render   # brag/Hyperframes composition
```

- Which job goes to which skill: root `CLAUDE.md` → "Video and image production".
- Visual identity comes from the game itself; skill palettes are not used.
- Never send real player data, account screens or raw recordings to HeyGen.
- Turkish voice-over: adapt sandikapp's `store_listing/preview_video/scripts/seslendir_ema.py`
  (EMA Lightning, local GPU) into `scripts/` here when needed; not installed yet.
- Renders (`out/`, `public/shots/`) are not committed.
