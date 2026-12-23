// node render.js <out-dir> <shots.json> : draws the saved pictures with the real art and fonts.
const fs = require('fs'), path = require('path'), { chromium } = require('playwright');
(async () => {
  const [dir, file] = process.argv.slice(2), repo = path.resolve(__dirname, '../..');
  const shots = JSON.parse(fs.readFileSync(path.join(dir, file)));
  const [width, height] = file.match(/-(\d+)x(\d+)\.json/).slice(1).map(Number);
  const b = await chromium.launch(), page = await b.newPage({ viewport: { width, height } });
  fs.writeFileSync(path.join(dir, 'blank.html'), '<meta charset=utf8>');
  await page.goto('file://' + path.resolve(dir, 'blank.html'));
  for (const [name, items] of Object.entries(shots)) {
    const data = {};
    for (const n of new Set(items.map(i => i.art).filter(Boolean))) data[n] = 'data:image/png;base64,' + fs.readFileSync(`${repo}/Assets/Resources/Art/${n}.png`, 'base64');
    const fonts = {}; for (const n of ['Cairo-SemiBold', 'Cairo-ExtraBold']) fonts[n] = 'data:font/ttf;base64,' + fs.readFileSync(`${repo}/Assets/Resources/Fonts/${n}.ttf`, 'base64');
    await page.evaluate(async ({ items, data, fonts, width, height }) => {
      for (const n in fonts) if (!document.fonts.check(`10px ${n}`) || ![...document.fonts].some(f => f.family === n)) document.fonts.add(await new FontFace(n, `url(${fonts[n]})`).load());
      const img = {}; await Promise.all(Object.keys(data).map(n => new Promise(r => { img[n] = new Image(); img[n].onload = r; img[n].src = data[n]; })));
      document.body.style.margin = 0; document.body.innerHTML = `<canvas width=${width} height=${height}>`;
      const g = document.querySelector('canvas').getContext('2d'); g.imageSmoothingQuality = 'high'; g.fillStyle = '#F2F6FC'; g.fillRect(0, 0, width, height);
      const tint = (im, c) => { const k = document.createElement('canvas'); k.width = im.width; k.height = im.height; const q = k.getContext('2d'); q.drawImage(im, 0, 0); if (c[0] + c[1] + c[2] < 764) { q.globalCompositeOperation = 'multiply'; q.fillStyle = `rgb(${c.slice(0, 3)})`; q.fillRect(0, 0, k.width, k.height); q.globalCompositeOperation = 'destination-in'; q.drawImage(im, 0, 0); } return k; };
      for (const i of items) {
        g.save(); if (i.clip) { g.beginPath(); g.rect(i.clip[0], i.clip[1], i.clip[2] - i.clip[0], i.clip[3] - i.clip[1]); g.clip(); }
        g.setTransform(...i.m); g.globalAlpha = i.c[3]; const { w, h } = i;
        if (i.text) {
          g.font = `${i.size}px ${i.font}`; g.fillStyle = `rgb(${i.c.slice(0, 3)})`; g.fontKerning = 'none'; g.textBaseline = 'alphabetic';
          if (i.arc) { // bend it in thin upright slices, centred on its real shape
            const s = '\u202D' + i.text, q = g.measureText(s), tw = Math.ceil(q.width) + 8, up = q.actualBoundingBoxAscent, dn = q.actualBoundingBoxDescent, k = document.createElement('canvas'), K = 3;
            k.width = tw * K; k.height = (up + dn + 8) * K; const o = k.getContext('2d'); o.scale(K, K); o.font = g.font; o.fontKerning = 'none'; o.fillStyle = g.fillStyle; o.shadowColor = 'rgba(10,33,102,.75)'; o.shadowOffsetY = 2.5 * K; o.fillText(s, 4, up + 4);
            for (let x = 0; x < tw; x++) { const a = (x + .5 - tw / 2) / i.arc; g.save(); g.translate(Math.sin(a) * i.arc, i.arc - Math.cos(a) * i.arc); g.rotate(a); g.drawImage(k, x * K, 0, K, k.height, -.7, -(up + dn + 8) / 2, 1.4, up + dn + 8); g.restore(); }
            g.restore(); continue;
          }
          const L = i.text.split('\n'), lh = i.size * 1.874 * .8, a = i.align.slice(6);
          L.forEach((s, n) => { s = '\u202D' + s; const tw = g.measureText(s).width; g.fillText(s, a === 'Left' ? -w / 2 : a === 'Right' ? w / 2 - tw : -tw / 2, (n - (L.length - 1) / 2) * lh + i.size * .366); });
        } else if (i.mesh) { // a bent picture: draw it triangle by triangle
          const im = tint(img[i.art], i.c), W = im.width, H = im.height;
          for (let t = 0; t < i.tris.length; t += 3) {
            const [A, B, C] = [0, 1, 2].map(k => i.mesh[i.tris[t + k]]), al = (A[4] + B[4] + C[4]) / 3; if (al <= 0) continue;
            const u0 = A[2] * W, v0 = A[3] * H, u1 = B[2] * W - u0, v1 = B[3] * H - v0, u2 = C[2] * W - u0, v2 = C[3] * H - v0, D = u1 * v2 - u2 * v1;
            const a = ((B[0] - A[0]) * v2 - (C[0] - A[0]) * v1) / D, b = ((B[1] - A[1]) * v2 - (C[1] - A[1]) * v1) / D, c = ((C[0] - A[0]) * u1 - (B[0] - A[0]) * u2) / D, d = ((C[1] - A[1]) * u1 - (B[1] - A[1]) * u2) / D;
            const mx = (A[0] + B[0] + C[0]) / 3, my = (A[1] + B[1] + C[1]) / 3, g1 = p => { const dx = p[0] - mx, dy = p[1] - my, l = Math.hypot(dx, dy) || 1; return [p[0] + dx / l * .6, p[1] + dy / l * .6]; };
            g.save(); g.globalAlpha = i.c[3] * al; g.beginPath(); [A, B, C].map(g1).forEach((p, k) => k ? g.lineTo(...p) : g.moveTo(...p)); g.closePath(); g.clip();
            g.transform(a, b, c, d, A[0] - a * u0 - c * v0, A[1] - b * u0 - d * v0); g.drawImage(im, 0, 0); g.restore();
          }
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
    }, { items, data, fonts, width, height });
    await page.screenshot({ path: path.join(dir, file.replace('shots-', '').replace('.json', '') + '-' + name + '.png') });
  }
  await b.close();
})();
