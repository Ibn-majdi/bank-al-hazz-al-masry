// node render.js <out-dir> <shots.json> : draws the saved pictures with the real art and fonts.
const fs = require('fs'), path = require('path'), { chromium } = require('playwright');
(async () => {
  const [dir, file] = process.argv.slice(2), repo = path.resolve(__dirname, '../..');
  const shots = JSON.parse(fs.readFileSync(path.join(dir, file)));
  const height = +file.match(/-(\d+)\.json/)[1];
  const b = await chromium.launch(), page = await b.newPage({ viewport: { width: 1080, height } });
  fs.writeFileSync(path.join(dir, 'blank.html'), '<meta charset=utf8>');
  await page.goto('file://' + path.resolve(dir, 'blank.html'));
  for (const [name, items] of Object.entries(shots)) {
    const data = {};
    for (const n of new Set(items.map(i => i.art).filter(Boolean))) data[n] = 'data:image/png;base64,' + fs.readFileSync(`${repo}/Assets/Resources/Art/${n}.png`, 'base64');
    const fonts = {}; for (const n of ['Cairo-SemiBold', 'Cairo-ExtraBold']) fonts[n] = 'data:font/ttf;base64,' + fs.readFileSync(`${repo}/Assets/Resources/Fonts/${n}.ttf`, 'base64');
    await page.evaluate(async ({ items, data, fonts, height }) => {
      for (const n in fonts) if (!document.fonts.check(`10px ${n}`) || ![...document.fonts].some(f => f.family === n)) document.fonts.add(await new FontFace(n, `url(${fonts[n]})`).load());
      const img = {}; await Promise.all(Object.keys(data).map(n => new Promise(r => { img[n] = new Image(); img[n].onload = r; img[n].src = data[n]; })));
      document.body.style.margin = 0; document.body.innerHTML = `<canvas width=1080 height=${height}>`;
      const g = document.querySelector('canvas').getContext('2d'); g.imageSmoothingQuality = 'high'; g.fillStyle = '#F2F6FC'; g.fillRect(0, 0, 1080, height);
      const tint = (im, c) => { const k = document.createElement('canvas'); k.width = im.width; k.height = im.height; const q = k.getContext('2d'); q.drawImage(im, 0, 0); if (c[0] + c[1] + c[2] < 764) { q.globalCompositeOperation = 'multiply'; q.fillStyle = `rgb(${c.slice(0, 3)})`; q.fillRect(0, 0, k.width, k.height); q.globalCompositeOperation = 'destination-in'; q.drawImage(im, 0, 0); } return k; };
      for (const i of items) {
        g.save(); if (i.clip) { g.beginPath(); g.rect(i.clip[0], i.clip[1], i.clip[2] - i.clip[0], i.clip[3] - i.clip[1]); g.clip(); }
        g.setTransform(...i.m); g.globalAlpha = i.c[3]; const { w, h } = i;
        if (i.text) {
          g.font = `${i.size}px ${i.font}`; g.fillStyle = `rgb(${i.c.slice(0, 3)})`; g.fontKerning = 'none'; g.textBaseline = 'alphabetic';
          const L = i.text.split('\n'), lh = i.size * 1.874 * .8, a = i.align.slice(6);
          L.forEach((s, n) => { s = '\u202D' + s; const tw = g.measureText(s).width; g.fillText(s, a === 'Left' ? -w / 2 : a === 'Right' ? w / 2 - tw : -tw / 2, (n - (L.length - 1) / 2) * lh + i.size * .366); });
        } else if (!i.art) { g.fillStyle = `rgb(${i.c.slice(0, 3)})`; g.fillRect(-w / 2, -h / 2, w, h); }
        else {
          const im = tint(img[i.art], i.c), W = im.width, H = im.height;
          if (i.slice) { const B = i.border, sx = Math.min(i.slice, w / 2), sy = Math.min(i.slice, h / 2), X = [0, B, W - B, W], Y = [0, B, H - B, H], x = [-w / 2, -w / 2 + sx, w / 2 - sx, w / 2], y = [-h / 2, -h / 2 + sy, h / 2 - sy, h / 2];
            const o = document.createElement('canvas'); o.width = Math.ceil(w); o.height = Math.ceil(h); const q = o.getContext('2d');
            for (let r = 0; r < 3; r++) for (let c = 0; c < 3; c++) if (x[c + 1] > x[c] && y[r + 1] > y[r]) q.drawImage(im, X[c], Y[r], X[c + 1] - X[c], Y[r + 1] - Y[r], Math.round(x[c] + w / 2), Math.round(y[r] + h / 2), Math.round(x[c + 1] + w / 2) - Math.round(x[c] + w / 2), Math.round(y[r + 1] + h / 2) - Math.round(y[r] + h / 2));
            g.drawImage(o, -w / 2, -h / 2, w, h); }
          else { const k = i.fit ? Math.min(w / W, h / H) : 0, dw = i.fit ? W * k : w, dh = i.fit ? H * k : h; g.drawImage(im, -dw / 2, -dh / 2, dw, dh); }
        }
        g.restore();
      }
    }, { items, data, fonts, height });
    await page.screenshot({ path: path.join(dir, file.replace('shots-', '').replace('.json', '') + '-' + name + '.png') });
  }
  await b.close();
})();
