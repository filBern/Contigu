// Builds the itch.io page kit (cover, banner, background, icon, key-art screenshots) from the game's own art, in the notebook style (ruled paper, ink, crayon).
// Usage: NODE_PATH=$(npm root -g) node build_itch.js   (needs Playwright + Chromium)
const { chromium } = require('playwright');
const path = require('path');
const fs = require('fs');
const os = require('os');

const ROOT = path.resolve(__dirname, '../..');
const R = 'file://' + ROOT + '/Assets/Resources/';
const OUT = path.join(__dirname, 'out');
const FONT = 'file://' + ROOT + '/Assets/Resources/Colorful_UI/colorful/font/Digitalt.ttf';
const HAND = 'file://' + ROOT + '/Assets/Resources/Font/PatrickHand-Regular.ttf';

const BASE_CSS = `
@font-face { font-family: Digitalt; src: url('${FONT}'); }
@font-face { font-family: Hand; src: url('${HAND}'); }
* { box-sizing: border-box; margin: 0; padding: 0; }
body { width: 100vw; height: 100vh; overflow: hidden; font-family: Digitalt, 'Arial Black', sans-serif; color: #2a2420; position: relative; background: #ecdfc3; }
.abs { position: absolute; }
.bg { position: absolute; inset: 0; background-size: cover; background-position: center; }
.title-shadow { filter: drop-shadow(0 4px 0 rgba(42,36,32,.16)); }
.tag { font-family: Hand, cursive; font-style: normal; color: #2a2420; }
.tile { position: absolute; filter: drop-shadow(0 4px 0 rgba(42,36,32,.2)); }
.pill { position: absolute; padding: .25em .8em; border-radius: 999px; border: 4px solid #2a2420; font-weight: 900; }
`;
const bg = (name, dim = 0) => `<div class="bg" style="background-image:url('${R}Backgrounds/${name}.png')"></div><div class="bg" style="background:radial-gradient(ellipse at 50% 45%,rgba(255,247,232,0) 55%,rgba(120,90,50,.20) 100%)"></div>`;
const T = { poppy: 'Tiles/Ember.png', iris: 'Tiles/Frost.png', sun: 'Tiles/Gold.png', fern: 'Tiles/Moss.png', empty: 'Tiles/Empty.png' };
const tile = (k, x, y, s, rot = 0) => `<img class="tile" src="${R}${T[k]}" style="left:${x}px;top:${y}px;width:${s}px;height:${s}px;transform:rotate(${rot}deg)">`;
const sprig = (mood, x, y, s) => `<img class="abs" src="${R}Characters/Sprig_${mood}.png" style="left:${x}px;top:${y}px;width:${s}px;height:${s}px;filter:drop-shadow(0 5px 0 rgba(42,36,32,.18))">`;
const logo = (x, y, w) => `<img class="abs title-shadow" src="${R}Title/LastBloom.png" style="left:${x}px;top:${y}px;width:${w}px">`;
const icon = (cat, name, x, y, s, rot = 0) => `<img class="abs" src="${R}Icons/${cat}/${name}.png" style="left:${x}px;top:${y}px;width:${s}px;height:${s}px;transform:rotate(${rot}deg);filter:drop-shadow(0 4px 0 rgba(42,36,32,.18))">`;
const enemy = (name, x, y, s, flip = false) => `<img class="abs" src="${R}Enemies/${name}.png" style="left:${x}px;top:${y}px;width:${s}px;height:${s}px;${flip ? 'transform:scaleX(-1);' : ''}filter:drop-shadow(0 5px 0 rgba(42,36,32,.18))">`;
const ground = (h, color = '#e4d3a8') => `<div class="abs" style="left:0;right:0;bottom:0;height:${h}px;background:repeating-linear-gradient(115deg,rgba(42,36,32,.16) 0 2px,transparent 2px 15px),${color};border-top:5px solid #2a2420;border-radius:55% 55% 0 0 / 22px 22px 0 0"></div>`;
const tagline = 'The last garden still blooms, at the edge of ruin.';

const fert = ['Chaine','Couronne','Faucheur','Jardinier','MultQuatre','Prisme','Saisons','Haie','Combo','Tirelire','Forteresse','Pourfendeur'];
const pages = {};

pages['cover-630x500'] = { w: 630, h: 500, scales: [1, 2], html: `
${bg('Spring', 0.15)}
${ground(70)}
${logo(35, 40, 560)}
<div class="abs tag" style="left:0;right:0;top:215px;text-align:center;font-size:27px;color:#2a2420">A garden-puzzle roguelike</div>
${sprig('Cheer', 20, 262, 170)}
${tile('poppy', 215, 296, 100, -5)}${tile('iris', 322, 308, 100, 4)}${tile('sun', 430, 296, 100, -3)}
${tile('fern', 268, 190, 0)}
<div class="abs tag" style="left:0;right:0;bottom:12px;text-align:center;font-size:19px;color:#2a2420">${tagline}</div>
` };

pages['banner-1920x500'] = { w: 1920, h: 500, scales: [1], html: `
${bg('Spring', 0.1)}
${ground(64)}
${logo(120, 60, 880)}
<div class="abs tag" style="left:140px;top:318px;font-size:44px;color:#2a2420">A garden-puzzle roguelike</div>
<div class="abs tag" style="left:140px;top:376px;font-size:30px;color:#2a2420">${tagline}</div>
${sprig('Cheer', 1090, 195, 250)}
${tile('poppy', 1360, 110, 150, -6)}${tile('iris', 1520, 180, 150, 5)}${tile('sun', 1360, 270, 150, 4)}${tile('fern', 1520, 340, 150, -4)}
` };

pages['background-1920x1080'] = { w: 1920, h: 1080, scales: [1], html: `
<div class="bg" style="background-image:url('${R}Backgrounds/Spring.png');filter:blur(1px)"></div>

` };

pages['icon-512'] = { w: 512, h: 512, scales: [1], html: `
<div class="bg" style="background:radial-gradient(circle at 50% 38%,#fff7e8 0%,#ecdfc3 75%)"></div>
<div class="abs" style="inset:26px;border-radius:84px;border:10px solid #2a2420;box-shadow:0 0 0 8px #e8a82e inset"></div>
${sprig('Happy', 76, 66, 360)}
` };

// ---- key-art screenshots (1280x800), built from the game's art — illustrations, not captures
const caption = (head, sub) => `
<div class="abs title-shadow" style="left:0;right:0;top:34px;text-align:center;font-size:62px;color:#2a2420;letter-spacing:1px">${head}</div>
<div class="abs tag" style="left:0;right:0;top:112px;text-align:center;font-size:34px;color:#2a2420">${sub}</div>`;

const CELL = 92;
function board(x, y, cells) {
  let h = `<div class="abs" style="left:${x - 22}px;top:${y - 22}px;width:${CELL * 6 + 44}px;height:${CELL * 6 + 44}px;background:#fff7e8;border:6px solid #2a2420;border-radius:26px;box-shadow:0 8px 0 rgba(42,36,32,.18)"></div>`;
  for (let r = 0; r < 6; r++) for (let c = 0; c < 6; c++) {
    h += `<img class="abs" src="${R}${T.empty}" style="left:${x + c * CELL}px;top:${y + r * CELL}px;width:${CELL - 4}px;height:${CELL - 4}px;opacity:.95">`;
  }
  for (const [c, r, k] of cells) h += `<img class="abs" src="${R}${T[k]}" style="left:${x + c * CELL}px;top:${y + r * CELL}px;width:${CELL - 4}px;height:${CELL - 4}px;filter:drop-shadow(0 3px 0 rgba(42,36,32,.2))">`;
  return h;
}
const popup = (txt, x, y, color = '#e8a82e', size = 54, rot = -6) => `<div class="abs title-shadow" style="left:${x}px;top:${y}px;font-size:${size}px;color:${color};transform:rotate(${rot}deg);-webkit-text-stroke:3px #2a2420;paint-order:stroke fill">${txt}</div>`;

pages['screenshot-1-place-and-chain'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Spring', 0.45)}
${caption('Plant seeds. Chain colors.', 'Connect groups of one color and harvest whole lines.')}
${board(120, 205, [
  [0,0,'poppy'],[1,0,'poppy'],[2,0,'iris'],[3,0,'iris'],[4,0,'sun'],[5,0,'fern'],
  [0,1,'poppy'],[1,1,'iris'],[2,1,'iris'],[3,1,'sun'],[4,1,'sun'],[5,1,'fern'],
  [0,2,'sun'],[1,2,'sun'],[2,2,'fern'],[3,2,'fern'],[4,2,'poppy'],[5,2,'poppy'],
  [0,3,'fern'],[1,3,'fern'],[2,3,'poppy'],[3,3,'poppy'],[4,3,'iris'],[5,3,'iris'],
  [0,4,'iris'],[1,4,'poppy'],[2,4,'sun'],[3,4,'sun'],[4,4,'fern'],[5,4,'sun']
])}
<div class="abs" style="left:790px;top:205px;width:370px;height:560px;background:#fff7e8;border:6px solid #2a2420;border-radius:26px;box-shadow:0 8px 0 rgba(42,36,32,.18)"></div>
<div class="abs" style="left:822px;top:236px;width:306px;height:150px;background:#ecdfc3;border:5px solid #2a2420;border-radius:20px;color:#2a2420;text-align:center">
  <div style="font-size:30px;margin-top:14px;opacity:.65">SCORE</div><div style="font-size:60px;margin-top:2px">1,240 × 8</div></div>
${tile('poppy', 840, 430, 90)}${tile('poppy', 934, 430, 90)}${tile('poppy', 840, 524, 90)}
${tile('iris', 1040, 430, 90)}${tile('iris', 1040, 524, 90)}
${tile('sun', 840, 646, 90)}${tile('sun', 934, 646, 90)}${tile('sun', 1028, 646, 90)}
${popup('+36', 330, 160, '#e8a82e', 76, -8)}
${popup('x8', 600, 430, '#e84d45', 96, 8)}
${sprig('Cheer', 36, 18, 130)}${sprig('Happy', 1120, 18, 130)}
` };

pages['screenshot-2-fertilizers'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Summer', 0.45)}
${caption('Grow a build of fertilizers.', 'Over a hundred fertilizers and sprout upgrades. Stack Mult, bend the rules.')}
${fert.map((n, i) => icon('Fertilizers', n, 150 + (i % 4) * 255, 190 + Math.floor(i / 4) * 195, 185, (i % 2 ? 4 : -4))).join('')}
${popup('x2', 50, 215, '#e84d45', 96, -10)}${popup('+4 Mult', 1010, 175, '#e8a82e', 60, 8)}
` };

pages['screenshot-3-pests'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Autumn', 0.5)}
${caption('Pests strike back.', 'Locks, poison and thieves fight on the board. No two runs meet them in the same order.')}
${['Locker','Poisoner','Thief','Blightmoth','Leech'].map((n, i) => enemy(n, 65 + i * 240, 215, 215, i % 2 === 1)).join('')}
${enemy('HeavyLocker', 300, 450, 300)}${enemy('ColorHater', 680, 450, 300, true)}
${popup('BOSS', 560, 700, '#e84d45', 84, -4)}
` };

pages['screenshot-4-seasons'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Winter', 0.55)}
${caption('Six seasons, six challenges.', 'Harsher weather, fewer colors, tighter budgets. Earn Stars to unlock each one.')}
${['Spring','Summer','Autumn','Winter','Orchard','Greenhouse'].map((n, i) => {
  const x = 95 + (i % 3) * 385, y = 215 + Math.floor(i / 3) * 285;
  return `<div class="abs" style="left:${x}px;top:${y}px;width:350px;height:250px;border-radius:26px;border:6px solid #2a2420;background-image:url('${R}Backgrounds/${n}.png');background-size:cover;background-position:center;box-shadow:0 8px 0 rgba(42,36,32,.18)"></div>
  <div class="abs" style="left:${x}px;top:${y + 170}px;width:350px;height:80px;border-radius:0 0 24px 24px;background:rgba(255,247,232,.92);border-top:4px solid #2a2420;color:#2a2420;text-align:center;font-size:44px;line-height:78px">${n.toUpperCase()}</div>
  ${icon('Challenges', n, x + 95, y + 18, 160)}`;
}).join('')}
` };

const sceneCard = (scene, title, x, y, rot, extra = '') => `<div class="abs" style="left:${x}px;top:${y}px;width:340px;height:430px;background:#e8d9ae;border:5px solid #2a2420;border-radius:18px;transform:rotate(${rot}deg);box-shadow:0 8px 0 rgba(42,36,32,.18)">
  <img class="abs" src="${R}Scenes/${scene}.png" style="left:30px;top:20px;width:280px;height:280px">
  <div class="abs" style="left:0;right:0;bottom:22px;text-align:center;font-family:Hand;font-size:34px;color:#2a2420">${title}</div>${extra}</div>`;
pages['screenshot-6-cards'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Autumn')}
${caption('The garden asks. You answer.', 'Swipe a card left or right: each side gives something and costs something. No luck.')}
${sceneCard('Event_08', 'The Old Well', 150, 260, -9)}
${sceneCard('Event_14', 'The Garden Gnome', 800, 260, 8)}
${sceneCard('Event_06', "A Crow's Bargain", 470, 235, -3, `<div class="abs" style="left:10px;right:10px;top:10px;height:150px;border-radius:12px;background:rgba(255,247,232,.97);border:3px solid #2a2420;text-align:center;font-family:Hand;color:#2a2420"><div style="font-size:34px;margin-top:6px">Feed the crow</div><div style="font-size:24px;color:#1a6b38;margin-top:8px">+ Enemies have 15% less HP</div><div style="font-size:24px;color:#b8322a;margin-top:4px">- Lose 5 Pollen</div></div>`)}
${popup('swipe', 380, 700, '#e84d45', 52, -3)}${popup('swipe', 760, 700, '#3f8f3a', 52, 3)}
` };

pages['screenshot-5-touch'] = { w: 1280, h: 800, scales: [1], html: `
${bg('Orchard', 0.45)}
${caption('Made for touch.', 'One finger, no hover, no menus to fight. Plays in your browser, on iPad or desktop.')}
${sprig('Happy', 70, 230, 400)}
<div class="abs title-shadow" style="left:520px;top:240px;width:700px;font-size:44px;line-height:1.5">
  <div>1  Drag a seed onto the garden</div>
  <div style="color:#2a2420">2  Chain colors, harvest lines</div>
  <div style="color:#3f8f3a">3  Shuffle when you are stuck</div>
  <div style="color:#e84d45">4  Earn Stars, unlock seasons</div>
</div>
${tile('poppy', 540, 590, 120, -6)}${tile('iris', 690, 606, 120, 5)}${tile('sun', 840, 590, 120, -4)}${tile('fern', 990, 606, 120, 6)}
` };



// Page background that frames the game embed: art on both sides, a calm dark column in the middle (itch's content column, ~1000px).
pages['background-embed-1920x1080'] = { w: 1920, h: 1080, scales: [1], html: `
<div class="bg" style="background-image:url('${R}Backgrounds/Spring.png');background-size:cover"></div>

<!-- the calm column: the embed and the text sit here -->
<div class="abs" style="left:420px;right:420px;top:0;bottom:0;background:linear-gradient(90deg,rgba(255,247,232,0) 0%,rgba(255,247,232,.82) 14%,rgba(255,247,232,.82) 86%,rgba(255,247,232,0) 100%)"></div>
${ground(120)}
<!-- left: wordmark, Sprig and flowers -->
${logo(30, 90, 400)}
${sprig('Cheer', 70, 330, 300)}
${tile('poppy', 40, 680, 140, -6)}${tile('iris', 190, 720, 140, 5)}${tile('sun', 100, 840, 140, 3)}
<!-- right: tiles and two pests peeking -->
${tile('fern', 1740, 150, 150, 6)}${tile('poppy', 1590, 230, 150, -5)}${tile('iris', 1700, 360, 150, 4)}
${enemy('Thief', 1540, 520, 250, true)}${enemy('Leech', 1690, 760, 200)}
` };


// The picture behind the embed itself (what the visitor sees in the 980x620 frame before the game launches). The centre-bottom stays clear: itch puts its launch button there.
pages['embed-background-980x620'] = { w: 980, h: 620, scales: [1, 2], html: `
${bg('Spring', 0.12)}
${ground(70)}
${logo(145, 38, 690)}
<div class="abs tag" style="left:0;right:0;top:232px;text-align:center;font-size:34px;color:#2a2420">A garden-puzzle roguelike</div>
${sprig('Cheer', 40, 300, 260)}
${tile('poppy', 700, 290, 120, -6)}${tile('iris', 815, 330, 120, 5)}${tile('sun', 740, 420, 120, 3)}
<div class="abs" style="left:290px;right:290px;top:400px;height:130px;border-radius:40px;background:radial-gradient(ellipse,rgba(255,247,232,.7),rgba(255,247,232,0) 70%)"></div>
<div class="abs tag" style="left:0;right:0;bottom:14px;text-align:center;font-size:22px;color:#2a2420">${tagline}</div>
` };

// ---- how the finished page is arranged (a layout guide, not a copy of itch.io's own UI)
const SHOTS = { 6: 'screenshot-6-cards', 1: 'screenshot-1-place-and-chain', 2: 'screenshot-2-fertilizers', 3: 'screenshot-3-pests', 4: 'screenshot-4-seasons', 5: 'screenshot-5-touch' };
const shot = (n, w) => `<img src="file://${OUT}/${SHOTS[n]}.png" style="width:${w}px;border-radius:14px;border:4px solid #2a2420;box-shadow:0 6px 0 rgba(42,36,32,.18)">`;
pages['page-layout-guide'] = { w: 1400, h: 2600, scales: [1], html: `
<style>
  body { background:#ecdfc3 url('${R}Backgrounds/Spring.png') center top / cover no-repeat; font-family: Arial, sans-serif; }
  .col { position:absolute; left:100px; width:1200px; }
  .num { position:absolute; width:46px; height:46px; border-radius:50%; background:#e8a82e; color:#2a2420; border:4px solid #2a2420; font:900 26px/38px Digitalt, Arial; text-align:center; z-index:5 }
  .note { position:absolute; width:300px; font:22px/1.3 Hand, cursive; color:#2a2420; text-shadow:0 2px 0 #000 }
  h2 { font-family: Digitalt; font-size:44px; color:#2a2420; margin:0 0 12px; letter-spacing:1px }
  p, li { font-size:23px; line-height:1.5; color:#2a2420 }
  ul { margin:8px 0 0 28px }
</style>

<div class="col" style="top:30px"><img src="file://${OUT}/banner-1920x500.png" style="width:1200px;border-radius:0 0 18px 18px;border:4px solid #2a2420"></div>
<div class="num" style="left:52px;top:130px">1</div><div class="note" style="left:1310px;top:60px;width:80px"></div>
<div class="col" style="top:340px;height:640px">
  <div class="abs" style="left:0;top:0;width:880px;height:550px;background:#fff7e8;border:4px solid #2a2420;border-radius:16px;text-align:center;line-height:550px;font:44px Digitalt;color:#2a2420">▶ CLICK TO LAUNCH IN FULLSCREEN</div>
  <div class="abs" style="left:0;top:560px;width:880px;color:#2a2420;font:20px Arial;opacity:.8;text-align:center">Game embed — viewport 1280×800, mobile friendly, landscape</div>
  <div class="abs" style="left:910px;top:0;width:290px;background:#fff7e8;border:4px solid #2a2420;border-radius:14px;padding:18px;font:20px/1.6 Arial;color:#2a2420">
    <img src="file://${OUT}/cover-630x500@2x.png" style="width:100%;border-radius:10px;margin-bottom:12px">
    <b>Status:</b> In development<br><b>Platforms:</b> HTML5<br><b>Genre:</b> Puzzle<br><b>Made with:</b> Unity<br><b>Tags:</b> puzzle, roguelike, deckbuilder, cute, touch-friendly<br><b>Input:</b> Touchscreen, mouse
  </div>
</div>
<div class="num" style="left:52px;top:350px">2</div><div class="num" style="left:1005px;top:350px">3</div>
<div class="col" style="top:1010px">
  <h2>LASTBLOOM</h2>
  <p><i>The last garden still blooms, at the edge of ruin.</i></p>
  <p>A block-placing puzzle with the run structure of a deckbuilding roguelike. Drop flower seeds on a small garden, connect groups of one color, harvest lines, and turn every placement into damage against the pests.</p>
</div>
<div class="num" style="left:52px;top:1020px">4</div>
<div class="col" style="top:1300px">${shot(1, 1200)}</div>
<div class="num" style="left:52px;top:1310px">5</div>
<div class="col" style="top:2090px">
  <h2>What you do</h2>
  <ul><li>Plant seeds, chain colors, harvest lines</li><li>Build a bag of seeds and a rack of fertilizers</li><li>Beat 12 rounds, a boss every four, drawn differently every run</li><li>Unlock six seasons</li></ul>
</div>
<div class="num" style="left:52px;top:2100px">6</div>
<div class="col" style="top:2380px;display:flex;gap:16px">${shot(2, 290)}${shot(3, 290)}${shot(4, 290)}${shot(5, 290)}</div>
<div class="num" style="left:52px;top:2390px">7</div>
` };

(async () => {
  const browser = await chromium.launch();
  const only = process.argv[2];
  for (const [name, p] of Object.entries(pages)) {
    if (only && !name.includes(only)) continue;
    for (const scale of p.scales) {
      const page = await browser.newPage({ viewport: { width: p.w, height: p.h }, deviceScaleFactor: scale });
      // Loaded from a real file: a page set with setContent cannot read the file:// art and fonts.
      const htmlFile = path.join(os.tmpdir(), 'itch_' + name + '.html');
      fs.writeFileSync(htmlFile, `<html><head><meta charset="utf-8"><style>${BASE_CSS}</style></head><body>${p.html}</body></html>`);
      await page.goto('file://' + htmlFile);
      await page.evaluate(() => document.fonts.ready);
      await page.waitForTimeout(400);
      const file = scale === 1 ? name : `${name}@${scale}x`;
      await page.screenshot({ path: path.join(OUT, file + '.png'), clip: { x: 0, y: 0, width: p.w, height: p.h } });
      await page.close();
      console.log('wrote', file);
    }
  }
  await browser.close();
})();
