// UI kit sprite specs. Every value is copied from the mockups in design/screens/.
// Sizes are in design px (the 390x844 artboard). bake.mjs renders each one at 3x.
//
// A spec:
//   name     sprite file name (no extension)
//   w, h     element size in design px (border box)
//   style    CSS for the element (box-shadow goes in `shadows`, not here)
//   shadows  [{x, y, blur, spread, color, inset}]; outer ones widen the sprite's margins
//   inner    optional HTML placed inside the element
//   slice    9-slice borders in design px, measured from the element's edges
//            (bake.mjs adds the shadow margins). Omit for a plain (non-sliced) sprite.

export const NAVY = '#17325C';

const GLOSS = (alpha = 0.75, height = '30%', inset = '8%') =>
  `<div style="position:absolute;left:${inset};right:${inset};top:3px;height:${height};border-radius:999px;` +
  `background:linear-gradient(180deg,rgba(255,255,255,${alpha}),rgba(255,255,255,0))"></div>`;

// Vertical slices: keep almost all of the height in the top/bottom borders so the vertical
// gradient is preserved; only a 2px band in the middle stretches.
const vslice = (h) => { const t = Math.floor(h / 2) - 1; return { t, b: h - t - 2 }; };

// Glossy "chunky" button bodies: no outline (the mockups' navy border was dropped), vertical
// gradient, darker inner bottom edge, a solid 3D edge below in a darker shade of the button's
// own colour, optional soft shadow. `edge` is also the label shadow colour (KitFactory.ButtonEdge).
const BUTTON_COLORS = {
  green:  { grad: ['#7CF06A', '#3DDC6A', '#2BBF55'], inset: '#23A247', edge: '#1C9A44', topInset: true },
  yellow: { grad: ['#FFE98A', '#FFC83D', '#F2A500'], inset: '#D48A00', edge: '#C07800', gloss: 0.75 },
  red:    { grad: ['#FFA8A0', '#FF6F6F', '#E9505E'], inset: '#C83A4C', edge: '#B02E42', gloss: 0.75 },
  purple: { grad: ['#C3A2FF', '#9566EC', '#7446D6'], inset: '#5E33B8', edge: '#4E28A0', gloss: 0.7 },
  blue:   { grad: ['#8FD8FF', '#3FB2F0', '#2392D6'], inset: '#1A78B5', edge: '#13659C', gloss: 0.75 },
};

function button(color, size) {
  const c = BUTTON_COLORS[color];
  // big: Play / Continue / boosters / Postcards (h78). medium: moves card, result chips, back (h54-58).
  const s = size === 'big'
    ? { h: 78, r: 22, inset: 9, drop: 9, soft: { y: 16, blur: 18, a: 0.35 }, glossH: '30%' }
    : { h: 56, r: 18, inset: 7, drop: 6, soft: null, glossH: '28%' };
  const shadows = [];
  if (c.topInset) shadows.push({ inset: true, x: 0, y: 5, blur: 0, color: 'rgba(255,255,255,0.5)' });
  shadows.push({ inset: true, x: 0, y: -s.inset, blur: 0, color: c.inset });
  shadows.push({ x: 0, y: s.drop, blur: 0, color: c.edge });
  if (s.soft) shadows.push({ x: 0, y: s.soft.y, blur: s.soft.blur, color: `rgba(23,50,92,${s.soft.a})` });
  return {
    name: `btn_${size}_${color}`,
    w: 100, h: s.h,
    style: `border-radius:${s.r}px;` +
      `background:linear-gradient(180deg,${c.grad[0]} 0%,${c.grad[1]} 55%,${c.grad[2]} 100%)`,
    shadows,
    inner: c.gloss ? GLOSS(c.gloss, s.glossH) : '',
    slice: { l: s.r + 4, r: s.r + 4, ...vslice(s.h) },
  };
}

// Pill with a navy border (tags, badges, map tabs, "Tap anywhere to start").
function outlinedPill(name, bg, drop) {
  const shadows = drop ? [{ x: 0, y: 4, blur: 0, color: NAVY }] : [];
  return {
    name, w: 60, h: 28,
    style: `border:3px solid ${NAVY};border-radius:14px;background:${bg}`,
    shadows,
    slice: { l: 14, r: 14, t: 13, b: 13 },
  };
}

// Icons: SVG markup from the mockups, rendered at `size` design px (bigger than shown, so
// they stay sharp when scaled down). Single-colour ones are drawn white and tinted in Unity.
function icon(name, viewBox, body, size = 48) {
  return {
    name: `icon_${name}`, w: size, h: size, style: '',
    inner: `<svg width="${size}" height="${size}" viewBox="${viewBox}" style="display:block">${body}</svg>`,
  };
}

export const SPRITES = [
  ...['green', 'yellow', 'red', 'purple', 'blue'].flatMap((c) => [button(c, 'big'), button(c, 'medium')]),

  // White card: board frame (G2), streak card (G3), postcard grid (G5).
  {
    name: 'card_white', w: 120, h: 120,
    style: `border:4px solid ${NAVY};border-radius:24px;background:#FFFFFF`,
    shadows: [
      { inset: true, x: 0, y: -6, blur: 0, color: '#E3ECF5' },
      { x: 0, y: 8, blur: 0, color: NAVY },
      { x: 0, y: 18, blur: 24, color: 'rgba(23,50,92,0.35)' },
    ],
    slice: { l: 28, r: 28, t: 28, b: 28 },
  },
  // Navy panel: next-map progress bar (G5).
  {
    name: 'panel_navy', w: 120, h: 82,
    style: `border:4px solid ${NAVY};border-radius:22px;background:${NAVY}`,
    shadows: [
      { x: 0, y: 8, blur: 0, color: '#0E2240' },
      { x: 0, y: 16, blur: 20, color: 'rgba(23,50,92,0.35)' },
    ],
    slice: { l: 26, r: 26, t: 26, b: 26 },
  },
  // Plain white pill with soft shadow: coins / map pills (G1), level pill (G2).
  {
    name: 'pill_white', w: 80, h: 40,
    style: 'border-radius:20px;background:#FFFFFF',
    shadows: [{ x: 0, y: 4, blur: 12, color: 'rgba(23,50,92,0.2)' }],
    slice: { l: 20, r: 20, t: 19, b: 19 },
  },
  outlinedPill('pill_outlined_white_drop', '#FFFFFF', true),
  outlinedPill('pill_outlined_blue_drop', '#8FD8FF', true),
  outlinedPill('pill_outlined_purple_drop', '#C3A2FF', true),
  outlinedPill('pill_outlined_white', '#FFFFFF', false),
  outlinedPill('pill_outlined_red', '#FF6F6F', false),
  outlinedPill('pill_outlined_green', '#3DDC6A', false),
  outlinedPill('pill_outlined_yellow', '#FFC83D', false),
  outlinedPill('pill_outlined_grey', '#C9D3DE', false),

  // Round icon holder on booster buttons (G2).
  {
    name: 'circle_icon_cream', w: 40, h: 40,
    style: `border-radius:50%;border:3px solid ${NAVY};background:radial-gradient(circle at 40% 35%,#FFFFFF 0 45%,#FFF4D0 100%)`,
  },
  // Coin (G1 coin pill, G3 coin chip).
  {
    name: 'coin', w: 30, h: 30,
    style: 'border-radius:50%;background:radial-gradient(circle at 40% 35%,#FFF1A8 0 20%,#FFC83D 50%,#F0A400 100%)',
    shadows: [{ inset: true, x: 0, y: -2, blur: 0, color: 'rgba(0,0,0,0.12)' }],
  },
  // One split-flap letter tile (G1 departures board). The letter is TMP text on top.
  {
    name: 'flap_tile', w: 11, h: 20,
    style: 'border-radius:2px;background:linear-gradient(180deg,#2C2F36 0 50%,#1E2025 50% 100%)',
    inner: '<div style="position:absolute;left:0;right:0;top:10px;height:1px;background:#050506"></div>',
  },
  // The departures board's bigger tile (main menu rows).
  {
    name: 'flap_tile_big', w: 19, h: 30,
    style: 'border-radius:3px;background:linear-gradient(180deg,#2C2F36 0 50%,#1E2025 50% 100%)',
    inner: '<div style="position:absolute;left:0;right:0;top:15px;height:1px;background:#050506"></div>',
  },

  // Full-screen tint over the map art, stretched to the screen (vertical gradient only).
  // In game (G2, G2a).
  {
    name: 'overlay_play', w: 8, h: 211,
    style: 'background:linear-gradient(180deg,rgba(160,215,255,0.55) 0%,rgba(160,215,255,0.15) 40%,rgba(10,30,60,0.3) 100%)',
  },

  // Streak intro (G2a): tilted red ribbon across the screen. Stretched horizontally only.
  {
    name: 'ribbon_red', w: 120, h: 160,
    style: `border-top:4px solid ${NAVY};border-bottom:4px solid ${NAVY};` +
      'background:linear-gradient(180deg,#FF9A6B 0%,#FF6F6F 55%,#E9505E 100%)',
    shadows: [
      { inset: true, x: 0, y: -8, blur: 0, color: '#C83A4C' },
      { x: 0, y: 8, blur: 0, color: NAVY },
      { x: 0, y: 18, blur: 30, color: 'rgba(0,0,0,0.45)' },
    ],
    inner: GLOSS(0.55, '22%', '0%'),
    slice: { l: 2, r: 2, ...vslice(160) },
  },
  // Earned streak reward (G2a): glowing gold coin-button; icon, "+20" and check badge on top.
  {
    name: 'reward_gold', w: 62, h: 62,
    style: `border-radius:50%;border:4px solid ${NAVY};` +
      'background:linear-gradient(180deg,#FFE98A 0%,#FFC83D 55%,#F2A500 100%)',
    shadows: [
      { inset: true, x: 0, y: -6, blur: 0, color: '#D48A00' },
      { x: 0, y: 5, blur: 0, color: NAVY },
      { x: 0, y: 0, blur: 20, spread: 6, color: 'rgba(255,233,138,0.8)' },
    ],
    inner: GLOSS(0.8, '30%', '14%'),
  },
  // Locked streak reward (G2a): dashed ring on a dim disc; lock icon on top.
  {
    name: 'reward_locked', w: 62, h: 62,
    style: 'border-radius:50%;border:3px dashed rgba(255,255,255,0.9);background:rgba(23,50,92,0.35)',
  },
  // Green check badge on an earned reward (G2a).
  {
    name: 'badge_check', w: 24, h: 24,
    style: `border-radius:50%;border:3px solid ${NAVY};background:#3DDC6A;display:flex;align-items:center;justify-content:center`,
    inner: '<svg width="12" height="12" viewBox="0 0 24 24" style="display:block"><path d="M5 12.5l4.5 4.5L19 7.5" fill="none" stroke="#FFFFFF" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/></svg>',
  },
  // Reward token flying from the ribbon to its booster / the moves card (G2a).
  {
    name: 'token_gold', w: 34, h: 34,
    style: `border-radius:50%;border:3px solid ${NAVY};background:#FFC83D`,
    shadows: [{ x: 0, y: 0, blur: 16, spread: 6, color: 'rgba(255,233,138,0.85)' }],
  },

  // ── Departures (G1/G4) ──
  {
    name: 'overlay_menu', w: 8, h: 211,
    style: 'background:linear-gradient(180deg,rgba(160,215,255,0.55) 0%,rgba(160,215,255,0.1) 35%,rgba(160,215,255,0) 60%,rgba(10,30,60,0.25) 100%)',
  },
  // Brushed-metal board frame, and the black face inside it.
  {
    name: 'board_frame', w: 80, h: 80,
    style: 'border-radius:12px;background:linear-gradient(180deg,#E3E7EC 0%,#B7BEC8 50%,#9AA2AD 100%)',
    shadows: [
      { inset: true, x: 0, y: 1, blur: 0, color: '#FFFFFF' },
      { x: 0, y: 14, blur: 30, color: 'rgba(23,50,92,0.4)' },
    ],
    slice: { l: 14, r: 14, t: 14, b: 14 },
  },
  {
    name: 'board_face', w: 40, h: 40,
    style: 'border-radius:7px;background:#0D0F12',
    shadows: [{ inset: true, x: 0, y: 2, blur: 6, color: 'rgba(0,0,0,0.8)' }],
    slice: { l: 10, r: 10, t: 10, b: 10 },
  },
  { name: 'board_row', w: 20, h: 26, style: 'border-radius:3px;background:#16181C', slice: { l: 4, r: 4, t: 4, b: 4 } },
  // The two rods the board hangs from.
  { name: 'board_hanger', w: 6, h: 30, style: 'border-radius:2px;background:linear-gradient(90deg,#8E959F,#DDE1E7,#8E959F)' },
  // Status dots on the rows, and the landing lights. Each set shares its margins (a clear
  // shadow pads the plain ones) so the view can swap sprites on one Image.
  ...[['dot_green', '#4BE36A', 6], ['dot_yellow', '#FFC83D', 8], ['dot_grey', '#3A3E46', 0]].map(([name, c, glow]) => ({
    name, w: 8, h: 8, style: `border-radius:50%;background:${c}`,
    shadows: [{ x: 0, y: 0, blur: 8, color: 'rgba(0,0,0,0)' }, ...(glow ? [{ x: 0, y: 0, blur: glow, color: c }] : [])],
  })),
  {
    name: 'light_on', w: 14, h: 14,
    style: 'border-radius:50%;background:radial-gradient(circle at 35% 35%,#B8FFC4,#4BE36A 55%)',
    shadows: [{ x: 0, y: 0, blur: 8, color: '#4BE36A' }],
  },
  {
    name: 'light_off', w: 14, h: 14, style: 'border-radius:50%;background:radial-gradient(circle at 35% 35%,#4A4F58,#24272D 60%)',
    shadows: [{ x: 0, y: 0, blur: 8, color: 'rgba(0,0,0,0)' }],
  },
  // Red count badge (new postcards).
  { name: 'badge_red', w: 26, h: 26, style: `border-radius:50%;border:3px solid ${NAVY};background:#FF6F6F` },

  // ── Postcards collection (G5) ──
  // Small postcard in the grid (collected), and the dashed next-stop / locked slots.
  {
    name: 'card_mini', w: 60, h: 60,
    style: `border:3px solid ${NAVY};border-radius:10px;background:#FFFFFF`,
    shadows: [{ x: 0, y: 4, blur: 0, color: NAVY }],
    slice: { l: 13, r: 13, t: 13, b: 13 },
  },
  ...[['card_dashed_red', '#FF6F6F', '#FFF1EF'], ['card_dashed_grey', '#B9C8D8', '#F3F7FB']].map(([name, line, bg]) => ({
    name, w: 104, h: 96,
    style: `border:3px dashed ${line};border-radius:10px;background:${bg}`,
    slice: { l: 14, r: 14, t: 14, b: 14 },
  })),
  ...[['stamp_mini_red', '#FF6F6F'], ['stamp_mini_blue', '#3FB2F0']].map(([name, bg]) => ({
    name, w: 16, h: 18,
    style: `background:${bg};border:2px dashed #FFFFFF`,
    shadows: [{ x: 0, y: 0, blur: 0, spread: 2, color: NAVY }],
  })),
  // Selected map tab: chunky yellow pill, 44 high.
  {
    name: 'tab_yellow', w: 80, h: 44,
    style: `border:4px solid ${NAVY};border-radius:22px;background:linear-gradient(180deg,#FFE98A 0%,#FFC83D 55%,#F2A500 100%)`,
    shadows: [
      { inset: true, x: 0, y: -5, blur: 0, color: '#D48A00' },
      { x: 0, y: 5, blur: 0, color: NAVY },
    ],
    slice: { l: 22, r: 22, ...vslice(44) },
  },
  // Next-map panel: yellow tile with a white rim, and the progress bar.
  {
    name: 'tile_yellow', w: 48, h: 48,
    style: 'border:3px solid #FFFFFF;border-radius:14px;background:linear-gradient(180deg,#FFE98A 0%,#FFC83D 55%,#F2A500 100%)',
  },
  {
    name: 'progress_track', w: 40, h: 16,
    style: 'border:3px solid #FFFFFF;border-radius:999px;background:#2A4A7A',
    slice: { l: 8, r: 8, ...vslice(16) },
  },
  {
    name: 'progress_fill', w: 20, h: 10,
    style: 'border-radius:999px;background:linear-gradient(180deg,#7CF06A,#3DDC6A 60%,#2BBF55)',
    slice: { l: 5, r: 5, ...vslice(10) },
  },

  // ── Postcard collected (G3) ──
  // Slowly turning light rays behind the screen (900px across in the mockup; drawn scaled up).
  {
    name: 'sunburst', w: 450, h: 450,
    style: 'border-radius:50%;background:repeating-conic-gradient(from 0deg,rgba(255,255,255,0.16) 0deg 9deg,rgba(255,255,255,0) 9deg 18deg)',
  },
  // The postcard: white card, smaller radius than card_white, no inner bottom edge.
  {
    name: 'card_postcard', w: 120, h: 120,
    style: `border:4px solid ${NAVY};border-radius:16px;background:#FFFFFF`,
    shadows: [
      { x: 0, y: 8, blur: 0, color: NAVY },
      { x: 0, y: 20, blur: 26, color: 'rgba(23,50,92,0.4)' },
    ],
    slice: { l: 20, r: 20, t: 20, b: 20 },
  },
  // Rounded-rect stencil for clipping the postcard photo to the card's inner corners.
  {
    name: 'mask_round12', w: 40, h: 40,
    style: 'border-radius:12px;background:#FFFFFF',
    slice: { l: 13, r: 13, t: 13, b: 13 },
  },
  // Postage stamp: red, white perforation-dashes, navy outline.
  {
    name: 'stamp_red', w: 52, h: 60,
    style: 'background:#FF6F6F;border:3px dashed #FFFFFF',
    shadows: [{ x: 0, y: 0, blur: 0, spread: 3, color: NAVY }],
  },
  // Round postmark ("LEVEL 27" on top).
  {
    name: 'postmark', w: 50, h: 50,
    style: 'border-radius:50%;border:2px solid rgba(23,50,92,0.6)',
  },
  // Streak card nodes (G3): earned (no glow), newly unlocked (glow + rays), locked (light).
  {
    name: 'reward_gold_small', w: 54, h: 54,
    style: `border-radius:50%;border:4px solid ${NAVY};background:linear-gradient(180deg,#FFE98A 0%,#FFC83D 55%,#F2A500 100%)`,
    shadows: [
      { inset: true, x: 0, y: -5, blur: 0, color: '#D48A00' },
      { x: 0, y: 4, blur: 0, color: NAVY },
    ],
  },
  {
    name: 'reward_gold_glow', w: 54, h: 54,
    style: `border-radius:50%;border:4px solid ${NAVY};background:linear-gradient(180deg,#FFE98A 0%,#FFC83D 55%,#F2A500 100%)`,
    shadows: [
      { inset: true, x: 0, y: -5, blur: 0, color: '#D48A00' },
      { x: 0, y: 4, blur: 0, color: NAVY },
      { x: 0, y: 0, blur: 22, spread: 8, color: 'rgba(255,233,138,0.9)' },
    ],
  },
  {
    name: 'reward_locked_light', w: 54, h: 54,
    style: 'border-radius:50%;border:3px dashed #9AACC0;background:#EEF3F8',
  },
  {
    name: 'rays_gold', w: 98, h: 98,
    style: 'border-radius:50%;background:repeating-conic-gradient(from 0deg,rgba(255,200,61,0.75) 0deg 10deg,rgba(255,200,61,0) 10deg 24deg)',
  },
  // Connector between streak nodes: grey until reached, then green.
  ...[['bar_grey', '#DCE4EE'], ['bar_green', '#3DDC6A']].map(([name, bg]) => ({
    name, w: 40, h: 8,
    style: `border-radius:999px;border:2px solid ${NAVY};background:${bg}`,
    slice: { l: 4, r: 4, t: 3, b: 3 },
  })),
  // Coin with a navy rim (coins chip, G3).
  {
    name: 'coin_outlined', w: 28, h: 28,
    style: `border-radius:50%;border:3px solid ${NAVY};background:radial-gradient(circle at 40% 35%,#FFFFFF 0 15%,#FFC83D 45%,#F0A400 100%)`,
  },

  icon('map', '0 0 24 24',
    '<path d="M2.5 5.5l6-2 7 2 6-2v15l-6 2-7-2-6 2z" fill="#BFE6FF" stroke="#2FA4E7" stroke-width="1.8" stroke-linejoin="round"/>' +
    '<path d="M8.5 3.5v15M15.5 5.5v15" stroke="#2FA4E7" stroke-width="1.5"/>'),
  icon('plane', '0 0 24 24',
    '<path d="M2.5 13.5l3-1 3 2 4-1.5-5-6 2.5-.8 7 5 4-1.4c1.2-.4 2.3.6 1.9 1.7-.2.5-.6.9-1.1 1.1L5.5 18z" fill="#FFFFFF"/>'),
  icon('lock', '0 0 24 24',
    '<rect x="5" y="11" width="14" height="10" rx="2.5" fill="#FFFFFF"/>' +
    '<path d="M8 11V8a4 4 0 0 1 8 0v3" fill="none" stroke="#FFFFFF" stroke-width="2.8"/>'),
  icon('lock_outline', '0 0 24 24',
    '<rect x="5" y="11" width="14" height="10" rx="2.5" fill="none" stroke="#FFFFFF" stroke-width="2.2"/>' +
    '<path d="M8 11V8a4 4 0 0 1 8 0v3" fill="none" stroke="#FFFFFF" stroke-width="2.2"/>'),
  icon('eye', '0 0 24 24',
    `<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" fill="#FFFFFF" stroke="${NAVY}" stroke-width="2" stroke-linejoin="round"/>` +
    `<circle cx="12" cy="12" r="3.6" fill="${NAVY}"/><circle cx="13.2" cy="10.8" r="1.1" fill="#FFFFFF"/>`),
  icon('free_move', '0 0 24 24',
    `<g fill="none" stroke="${NAVY}" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">` +
    '<path d="M12 3v18M3 12h18"/><path d="M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3"/>' +
    `<rect x="9" y="9" width="6" height="6" rx="1" fill="#FF6F6F" stroke="${NAVY}"/></g>`),
  icon('flame', '0 0 24 24',
    `<path d="M12 2c1 4 5 5.5 5 11a5 5 0 0 1-10 0c0-2.5 1.2-4 2.5-5 .2 1.6.9 2.6 2 3 .3-3.4-.7-6.2.5-9z" fill="#FFC83D" stroke="${NAVY}" stroke-width="1.8" stroke-linejoin="round"/>` +
    '<path d="M12 13c.8 1.5 2.5 2 2.5 4a2.5 2.5 0 0 1-5 0c0-1.2.8-2 1.5-2.5 0 .8.4 1.3 1 1.5 0-1.2-.3-2 0-3z" fill="#FF6F6F"/>'),
  icon('check', '0 0 24 24',
    '<path d="M5 12.5l4.5 4.5L19 7.5" fill="none" stroke="#FFFFFF" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>'),
  icon('chevron_left', '0 0 24 24',
    '<path d="M15 5l-7 7 7 7" fill="none" stroke="#FFFFFF" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>'),
  icon('plane_red', '0 0 24 24',
    `<path d="M2.5 13.5l3-1 3 2 4-1.5-5-6 2.5-.8 7 5 4-1.4c1.2-.4 2.3.6 1.9 1.7-.2.5-.6.9-1.1 1.1L5.5 18z" fill="#FF6F6F" stroke="${NAVY}" stroke-width="1.6" stroke-linejoin="round"/>`),
  icon('mountain', '0 0 30 26',
    `<path d="M2 24 L10 8 L15 15 L19 10 L28 24 Z" fill="#3DDC6A" stroke="${NAVY}" stroke-width="1.6" stroke-linejoin="round"/>` +
    `<circle cx="22" cy="6" r="3.5" fill="#FFC83D" stroke="${NAVY}" stroke-width="1.4"/>`),
  icon('postcards', '0 0 26 24',
    `<rect x="2" y="6" width="20" height="14" rx="1.5" fill="#FF8FA3" stroke="${NAVY}" stroke-width="1.6" transform="rotate(-8 12 13)"/>` +
    '<rect x="4" y="4" width="20" height="14" rx="1.5" fill="#FFFFFF" stroke="#2FA4E7" stroke-width="1.6"/>' +
    `<rect x="17" y="6.5" width="4.5" height="5" fill="#FF6B6B" stroke="${NAVY}" stroke-width="0.8"/>` +
    '<path d="M14 6.5v9M6.5 9h5M6.5 12h5M6.5 15h4" stroke="#2FA4E7" stroke-width="1.2" stroke-linecap="round"/>'),
];
