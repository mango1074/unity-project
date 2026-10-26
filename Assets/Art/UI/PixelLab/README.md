# PixelLab UI skins

Generated through PixelLab MCP on 2026-10-08 (5 Pixflux generations).
Used only by the UI in `Assets/Scenes/정은기.unity`. Existing appliance and food icons are preserved.
PNG imports use Point filtering, uncompressed textures, no mipmaps, and Full Rect sprites.
Window/button/inset use 9-slice borders (18/7/10 pixels). Keep the original PNGs if adjusting the theme.

## Generation briefs

- `window.png` — 96×96 cozy cooking RPG window, walnut wood frame, brass corner studs, blank warm parchment center, front-on pixel art, no text. Job `9f9591e2-3474-41bf-b6df-bb64dd31c209`.
- `button.png` — 64×32 blank honey-gold wooden button, walnut outline, stepped corners, front-on pixel art, no text. Job `d5b47bc3-9a66-470d-9df9-9037e208cc51`.
- `inset.png` — 48×48 recessed ivory parchment panel, narrow chestnut outline, flat empty center, no text. Job `abfe02b8-f63a-4b55-88b4-e3549246d0ff`.
- `cutting-board.png` — 96×64 top-down oak cutting board with right-side handle and juice groove, empty center, transparent, no food or knife. Job `5ec02f11-0a3d-4130-a6a5-3bba87c5bdaf`.
- `knife.png` — 64×32 horizontal top-down silver chef knife pointing left, walnut handle on right, transparent. Job `51c06b69-8f18-492e-b832-549ff75095e0`.

`PixelWindowTheme` stores shared sprite references on each window. Its Apply command only skins decorative images; the stat view also uses it for runtime-created tabs and skill buttons. Layout sizes and cooking rules remain independent of the theme.
