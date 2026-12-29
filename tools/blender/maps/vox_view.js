// Draws a voxel set the way the game does (VoxelSet.shader's shading, ported to WebGL2) in headless Chromium.
//   node vox_view.js layer <group.vox> <meta.json> <layer name> <out.png>   a cloud layer, alone, onto its quad
//   node vox_view.js frame <unity_dir> <sky.png> <out.png> tx,ty,zoom ...    game frames (1920 x 1080 each, out_N.png)
//   (VOX_LIGHTS="x,y,r,R,G,B,k;..." adds effect lights in world units, as the game passes them)
// .vox files are the game's mesh.bytes format (vox_export.py write_mesh).
const { chromium } = require('playwright');
const fs = require('fs'), zlib = require('zlib');

const PAGE = `<canvas id=c></canvas><script>
const VS = \`#version 300 es
in vec3 pos; in vec2 uv; in vec4 light; in vec4 alb;
uniform mat4 VP; out vec2 vuv; out vec3 vl; out vec4 va; out float vd; out vec3 wp;
void main() { vec4 p = VP * vec4(pos, 1.0); gl_Position = p; vd = p.w; vuv = uv; vl = light.rgb * light.rgb * 8.0; va = alb; wp = pos; }\`;
const FS = \`#version 300 es
precision highp float;
in vec2 vuv; in vec3 vl; in vec4 va; in float vd; in vec3 wp;
uniform float expo, fogk, d0, edge, nl, gain, toon; uniform vec3 fog, eye; uniform vec4 lp[16], lc[16]; out vec4 o;
vec3 toLin(vec3 c) { return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, step(c, vec3(0.04045))); }
vec3 toSrgb(vec3 c) { c = clamp(c, 0.0, 1.0); return mix(1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, c * 12.92, step(c, vec3(0.0031308))); }
vec3 tone(vec3 c) { const float k = 0.75; return mix(k + (1.0 - k) * (1.0 - exp(-(c - k) / (1.0 - k))), c, step(c, vec3(k))); }
void main() {
  vec2 e2 = min(vuv, 1.0 - vuv); float e = min(e2.x, e2.y);
  float fw = max(fwidth(vuv.x), fwidth(vuv.y));
  float rim = (1.0 - smoothstep(0.09 - fw, 0.09 + fw, e)) * (1.0 - smoothstep(0.12, 0.3, fw));
  vec3 a = toLin(va.rgb);
  vec3 v = normalize(eye - wp), n = normalize(cross(dFdx(wp), dFdy(wp))); n *= sign(dot(n, v));
  vec3 pool = vec3(0.0), sheen = vec3(0.0);
  for (int k = 0; k < 16; ++k) {
    if (k >= int(nl)) break;
    vec3 l = lp[k].xyz - wp; float dist = length(l); l /= max(dist, 1e-4);
    vec3 c = toLin(lc[k].rgb) * lc[k].a;
    float f = clamp(1.0 - (dist - lp[k].w) / 2.0, 0.0, 1.0), g = clamp(1.0 - (dist - lp[k].w) / 3.0, 0.0, 1.0);
    pool += c * (f * f * clamp(dot(n, l) * 0.5 + 0.5, 0.0, 1.0));
    float s = clamp(dot(reflect(-v, n), l), 0.0, 1.0); sheen += c * (s * s * s * s * g * g);
  }
  vec3 L = vl;
  if (toon > 0.0) { float l = max(dot(vl, vec3(0.3, 0.55, 0.15)), 1e-4); L = vl * exp2(floor(log2(l) * toon + 0.5) / toon) / l; rim = 0.0; }
  vec3 lit = a * (L * (1.0 + edge * rim) + va.a * 3.0 + min(pool, 0.6) * (3.0 * gain)) + min(sheen, 0.6) * (step(0.5, n.z) * 1.2 * gain);
  vec3 c = toSrgb(tone(lit * expo));
  float f = 1.0 - exp(-max(vd - d0, 0.0) / fogk);
  o = vec4(mix(c, fog, f * 0.9), 1.0);
}\`;
const QVS = \`#version 300 es
in vec3 pos; in vec2 uv; uniform mat4 VP; out vec2 vuv; out vec3 wp;
void main() { gl_Position = VP * vec4(pos, 1.0); vuv = uv; wp = pos; }\`;
const QFS = \`#version 300 es
precision highp float; in vec2 vuv; in vec3 wp; uniform sampler2D tex; uniform float sharp, nl, gain; uniform vec4 lp[16], lc[16]; out vec4 o;
vec3 toLin(vec3 c) { return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, step(c, vec3(0.04045))); }
vec3 toSrgb(vec3 c) { c = clamp(c, 0.0, 1.0); return mix(1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, c * 12.92, step(c, vec3(0.0031308))); }
void main() {
  vec2 u = vec2(vuv.x, 1.0 - vuv.y);
  if (sharp == 0.0) { o = texture(tex, u); return; }
  // pixel art (VoxelSet.shader pass 1): crisp texels of even size at any zoom, one screen pixel blended at each seam
  vec2 sz = vec2(textureSize(tex, 0)), p = u * sz, s = floor(p + 0.5);
  vec4 c = texture(tex, (s + clamp((p - s) / fwidth(p), -0.5, 0.5)) / sz);
  vec3 pool = vec3(0.0);   // the effects' light: a pool in their colour on what is near them
  for (int k = 0; k < 16; ++k) {
    if (float(k) >= nl) break;
    float f = clamp(1.0 - (length(lp[k].xyz - wp) - lp[k].w) / 2.0, 0.0, 1.0);
    pool += toLin(lc[k].rgb) * (lc[k].a * f * f);
  }
  vec3 g = min(pool, vec3(0.6)) * (3.0 * gain), a = toLin(c.rgb / max(c.a, 1e-4));
  o = vec4(toSrgb(a * (1.0 + g) + 0.08 * g) * c.a, c.a);
}\`;
const PVS = \`#version 300 es
in vec2 p; out vec2 uv; void main() { uv = p * 0.5 + 0.5; gl_Position = vec4(p, 0.0, 1.0); }\`;
const PFS = \`#version 300 es
precision highp float; in vec2 uv; uniform sampler2D col, dep; uniform vec2 res; uniform float dither, clear; out vec4 o;
float lin(float d) { float z = d * 2.0 - 1.0; return 8000.0 / (4001.0 - z * 3999.0); }
const float bayer[16] = float[16](0.,8.,2.,10.,12.,4.,14.,6.,3.,11.,1.,9.,15.,7.,13.,5.);
void main() {
  ivec2 q = ivec2(floor(uv * res));
  vec3 c = texelFetch(col, q, 0).rgb;
  float d = texelFetch(dep, q, 0).r, z = lin(d);
  if (d >= 1.0 && clear > 0.0) { o = vec4(0.0); return; }   // a layer picture: empty air stays clear
  if (d >= 1.0) {   // sky and pictures: bands with an ordered dither
    float t = bayer[(q.x & 3) + (q.y & 3) * 4] / 16.0 - 0.5;
    c = floor(c * 24.0 + 0.5 + t * dither) / 24.0;
    o = vec4(c, 1.0); return;
  }
  float up = lin(texelFetch(dep, q + ivec2(0, 1), 0).r), dn = lin(texelFetch(dep, q - ivec2(0, 1), 0).r);
  float lf = lin(texelFetch(dep, q - ivec2(1, 0), 0).r), rt = lin(texelFetch(dep, q + ivec2(1, 0), 0).r);
  float k = 1.04;
  if (up > z * k) c = min(c * 1.28 + 0.04, 1.0);                       // a top edge catches the light
  else if (dn > z * k || lf > z * k || rt > z * k) c = mix(c * 0.5, vec3(0.08, 0.04, 0.16), 0.25);   // silhouette
  o = vec4(c, 1.0);
}\`;
let gl;
function prog(vs, fs) {
  const p = gl.createProgram();
  for (const [t, s] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
    const sh = gl.createShader(t); gl.shaderSource(sh, s); gl.compileShader(sh);
    if (!gl.getShaderParameter(sh, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(sh));
    gl.attachShader(p, sh);
  }
  gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
  return p;
}
function attr(p, name, data, size, type, norm) {
  const loc = gl.getAttribLocation(p, name); if (loc < 0) return;
  const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
  gl.enableVertexAttribArray(loc); gl.vertexAttribPointer(loc, size, type, norm, 0, 0);
}
async function mesh(url) {   // VOX2 -> vertex arrays ready to draw, in chunks (a 2.7M-face piece crashed the page)
  const gz = (await fetch(url)).body.pipeThrough(new DecompressionStream('gzip'));   // sent gzipped: big pieces broke the page
  const buf = await new Response(gz).arrayBuffer(), dv = new DataView(buf);
  const NF = dv.getUint32(4, true), unit = dv.getFloat32(8, true), NV = NF * 4, chunks = [];
  const UV = [0, 0, 1, 0, 1, 1, 0, 1], p = window.P;
  for (let f0 = 0; f0 < NF; f0 += 500000) {
    const nf = Math.min(500000, NF - f0), nv = nf * 4, v0 = f0 * 4;
    const pi = new Int16Array(buf.slice(12 + v0 * 6, 12 + (v0 + nv) * 6)), pos = new Float32Array(nv * 3);
    for (let i = 0; i < nv * 3; i++) pos[i] = pi[i] * unit;
    const light = new Uint8Array(buf, 12 + NV * 6 + v0 * 4, nv * 4), fc = new Uint8Array(buf, 12 + NV * 10 + f0 * 4, nf * 4);
    const alb = new Uint8Array(nv * 4), uv = new Float32Array(nv * 2), idx = new Uint32Array(nf * 6);
    for (let f = 0; f < nf; f++) {
      for (let k = 0; k < 4; k++) { alb.set(fc.subarray(f * 4, f * 4 + 4), (f * 4 + k) * 4); uv[(f * 4 + k) * 2] = UV[k * 2]; uv[(f * 4 + k) * 2 + 1] = UV[k * 2 + 1]; }
      idx.set([f * 4, f * 4 + 1, f * 4 + 2, f * 4, f * 4 + 2, f * 4 + 3], f * 6);
    }
    const vao = gl.createVertexArray(); gl.bindVertexArray(vao);
    attr(p, 'pos', pos, 3, gl.FLOAT, false); attr(p, 'uv', uv, 2, gl.FLOAT, false);
    attr(p, 'light', light, 4, gl.UNSIGNED_BYTE, true); attr(p, 'alb', alb, 4, gl.UNSIGNED_BYTE, true);
    const ib = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, idx, gl.STATIC_DRAW);
    gl.bindVertexArray(null);
    chunks.push({ vao, n: nf * 6 });
  }
  return chunks;
}
function look(meta) {
  const p = window.P; gl.useProgram(p);
  const h = meta.fog, c = [1, 3, 5].map(i => parseInt(h.substr(i, 2), 16) / 255);
  gl.uniform3fv(gl.getUniformLocation(p, 'fog'), c);
  for (const k of ['expo', 'fogk', 'd0', 'edge']) gl.uniform1f(gl.getUniformLocation(p, k), meta[k]);
}
function drawMesh(m, VP) {
  gl.useProgram(window.P); gl.uniformMatrix4fv(gl.getUniformLocation(window.P, 'VP'), true, VP);
  for (const c of m) { gl.bindVertexArray(c.vao); gl.drawElements(gl.TRIANGLES, c.n, gl.UNSIGNED_INT, 0); }
  gl.bindVertexArray(null);
}
async function image(url) { const im = new Image(); im.src = url; await im.decode(); return im; }
function texture(im, hard) {
  const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t);
  gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, im);
  gl.generateMipmap(gl.TEXTURE_2D);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, hard ? gl.LINEAR : gl.LINEAR_MIPMAP_LINEAR);   // hard: QFS sharp
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  return t;
}
function quad(VP, corners, tex, sharp) {   // corners: 4 x (x, y, z), uv (0,0) at the first
  const p = window.Q; gl.useProgram(p); gl.uniform1f(gl.getUniformLocation(p, 'sharp'), sharp ? 1.0 : 0.0);
  const vao = gl.createVertexArray(); gl.bindVertexArray(vao);
  const c = corners, pos = new Float32Array([...c.slice(0, 3), ...c.slice(3, 6), ...c.slice(6, 9), ...c.slice(0, 3), ...c.slice(6, 9), ...c.slice(9, 12)]);
  attr(p, 'pos', pos, 3, gl.FLOAT, false); attr(p, 'uv', new Float32Array([0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1]), 2, gl.FLOAT, false);
  gl.uniformMatrix4fv(gl.getUniformLocation(p, 'VP'), true, VP);
  gl.bindTexture(gl.TEXTURE_2D, tex); gl.drawArrays(gl.TRIANGLES, 0, 6); gl.bindVertexArray(null);
}
const N = 1, F = 4000, ZA = (F + N) / (F - N), ZB = -2 * F * N / (F - N);
// The game's projection (VoxelSet.Projection): the fight plane y = 0 lands like the 2D camera.
function gameVP(meta, tx, ty, zoom) {
  const W = 1280, H = 720, k = 100 * zoom * meta.dist, ex = tx / 100, ey = -meta.dist, ez = -ty / 100 + meta.eye;
  const m11 = 1 - 2 * 360 / H + 200 * meta.eye * zoom / H;
  return new Float32Array([2 * k / W, 2 * 640 / W - 1, 0, -(2 * k / W) * ex - (2 * 640 / W - 1) * ey,
                           0, m11, 2 * k / H, -m11 * ey - (2 * k / H) * ez,
                           0, ZA, 0, -ZA * ey + ZB,
                           0, 1, 0, -ey]);
}
// The reference eye onto a layer's quad (vox_export.corners): the quad fills the picture.
function layerVP(meta, c) {
  const ey = -meta.dist, ez = 1.5 + meta.eye, dq = c[1] - ey, hw = c[3], cz = (c[2] + c[8]) / 2, hh = (c[8] - c[2]) / 2;
  return new Float32Array([dq / hw, 0, 0, 0,
                           0, (ez - cz) / hh, dq / hh, -(ez - cz) / hh * ey - dq / hh * ez,
                           0, ZA, 0, -ZA * ey + ZB,
                           0, 1, 0, -ey]);
}
function pixelBegin(w, h, px) {
  const aw = Math.round(w / px), ah = Math.round(h / px), fb = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, fb);
  const ct = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, ct); gl.texStorage2D(gl.TEXTURE_2D, 1, gl.RGBA8, aw, ah);
  const dt = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, dt); gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, aw, ah);
  for (const t of [ct, dt]) { gl.bindTexture(gl.TEXTURE_2D, t); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST); }
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, ct, 0);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, dt, 0);
  gl.viewport(0, 0, aw, ah); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  return { aw, ah, ct, dt };
}
function pixelEnd(P, w, h, clear) {
  gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, w, h); gl.disable(gl.DEPTH_TEST); gl.disable(gl.BLEND);
  gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
  const p = window.PP; gl.useProgram(p);
  const vao = gl.createVertexArray(); gl.bindVertexArray(vao);
  attr(p, 'p', new Float32Array([-1, -1, 1, -1, 1, 1, -1, -1, 1, 1, -1, 1]), 2, gl.FLOAT, false);
  gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, P.ct); gl.uniform1i(gl.getUniformLocation(p, 'col'), 0);
  gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, P.dt); gl.uniform1i(gl.getUniformLocation(p, 'dep'), 1);
  gl.uniform2f(gl.getUniformLocation(p, 'res'), P.aw, P.ah); gl.uniform1f(gl.getUniformLocation(p, 'dither'), 1.0);
  gl.uniform1f(gl.getUniformLocation(p, 'clear'), clear ? 1.0 : 0.0);
  gl.drawArrays(gl.TRIANGLES, 0, 6); gl.activeTexture(gl.TEXTURE0);
}
window.run = async (job) => {
  const cv = document.getElementById('c'); cv.width = job.w; cv.height = job.h;
  gl = cv.getContext('webgl2', { antialias: true, premultipliedAlpha: false, preserveDrawingBuffer: true, alpha: true });
  window.P = prog(VS, FS); window.Q = prog(QVS, QFS); window.PP = prog(PVS, PFS);
  const meta = await (await fetch('http://vox/meta.json')).json();
  look(meta);
  gl.viewport(0, 0, job.w, job.h); gl.enable(gl.DEPTH_TEST); gl.disable(gl.CULL_FACE);
  gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  if (job.mode === 'layer') {
    const L = meta.layers.find(l => l.file === job.name);
    const PX = job.px ? pixelBegin(job.w, job.h, job.px) : null;
    if (PX) { gl.useProgram(window.P); gl.uniform1f(gl.getUniformLocation(window.P, 'toon'), job.toon || 2.0); }
    drawMesh(await mesh('http://vox/group.vox'), layerVP(meta, L.corners));
    if (PX) pixelEnd(PX, job.w, job.h, true);
  } else {
    const [tx, ty, zoom] = job.cam;
    const PX = job.px ? pixelBegin(job.w, job.h, Math.max(1, Math.round(job.px * zoom))) : null;   // art pixels grow with the zoom
    if (PX) { gl.useProgram(window.P); gl.uniform1f(gl.getUniformLocation(window.P, 'toon'), job.toon || 2.0); }
    gl.disable(gl.DEPTH_TEST);   // the sky, as StageArt.DrawBackground places it (3 % drift, 40 px at most)
    const sky = await image('http://vox/sky.png');
    const dx = Math.max(-1200, Math.min(1200, tx)), dy = Math.max(-500, Math.min(500, ty + 150));
    const sx = -40 + Math.max(-40, Math.min(40, -dx * 0.03)), sy = -40 + Math.max(-40, Math.min(40, -dy * 0.03));
    const bw = 1360, bh = 800, k = Math.max(bw / sky.width, bh / sky.height), kw = sky.width * k, kh = sky.height * k;
    const x0 = sx + (bw - kw) / 2, y0 = sy + (bh - kh) / 2;   // logical px; to clip space:
    const X = x => x / 640 - 1, Y = y => 1 - y / 360;
    quad(new Float32Array([1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1]),
         [X(x0), 0, Y(y0 + kh), X(x0 + kw), 0, Y(y0 + kh), X(x0 + kw), 0, Y(y0), X(x0), 0, Y(y0)], texture(sky, meta.pixel), meta.pixel);
    gl.enable(gl.DEPTH_TEST);
    const VP = gameVP(meta, tx, ty, zoom), P = window.P;   // the effects' lights (VoxelSet.SetLights), from job.lights
    gl.useProgram(P);
    gl.uniform3fv(gl.getUniformLocation(P, 'eye'), [tx / 100, -meta.dist, -ty / 100 + meta.eye]);
    const L = job.lights || [], lp = new Float32Array(64), lc = new Float32Array(64);
    L.forEach((q, i) => { lp.set([q[0] / 100, 0, -q[1] / 100, q[2] / 100], i * 4); lc.set([q[3], q[4], q[5], q[6]], i * 4); });
    gl.uniform4fv(gl.getUniformLocation(P, 'lp'), lp); gl.uniform4fv(gl.getUniformLocation(P, 'lc'), lc);
    gl.uniform1f(gl.getUniformLocation(P, 'nl'), L.length); gl.uniform1f(gl.getUniformLocation(P, 'gain'), 0.9);
    drawMesh(await mesh('http://vox/mesh.bytes'), VP);
    gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false);   // premultiplied pictures
    const Q = window.Q; gl.useProgram(Q);   // the same lights on pixel-art pictures; none on the sky of the next frame
    gl.uniform4fv(gl.getUniformLocation(Q, 'lp'), lp); gl.uniform4fv(gl.getUniformLocation(Q, 'lc'), lc);
    gl.uniform1f(gl.getUniformLocation(Q, 'nl'), L.length); gl.uniform1f(gl.getUniformLocation(Q, 'gain'), 0.9);
    for (const L of [...meta.layers].reverse()) quad(VP, L.corners, texture(await image('http://vox/' + L.file + '.png'), meta.pixel || !!job.px), meta.pixel || !!job.px);
    gl.useProgram(Q); gl.uniform1f(gl.getUniformLocation(Q, 'nl'), 0);
    gl.depthMask(true); gl.disable(gl.BLEND);
    if (PX) pixelEnd(PX, job.w, job.h, false);
  }
  return cv.toDataURL('image/png');
};
</script>`;

(async () => {
  const [mode, ...a] = process.argv.slice(2);
  const files = {};   // what the page may fetch
  let jobs;
  if (mode === 'layer') {
    const [vox, meta, name, out] = a, L = JSON.parse(fs.readFileSync(meta)).layers.find(l => l.file === name);
    files['group.vox'] = fs.readFileSync(vox); files['meta.json'] = fs.readFileSync(meta);
    const px = +(process.env.VOX_PIXEL || 0), toon = +(process.env.VOX_TOON || 2);
    jobs = [{ mode, name, px, toon, w: L.w, h: Math.round(L.w * 9 / 16), out }];
  } else {
    const [udir, sky, out, ...cams] = a, meta = JSON.parse(fs.readFileSync(udir + '/meta.json'));
    files['mesh.bytes'] = fs.readFileSync(udir + '/mesh.bytes'); files['meta.json'] = fs.readFileSync(udir + '/meta.json');
    files['sky.png'] = fs.readFileSync(sky);
    for (const L of meta.layers) files[L.file + '.png'] = fs.readFileSync(`${udir}/${L.file}.bytes`);
    // VOX_LIGHTS="x,y,r,r255,g255,b255,k;...": effect lights (world units) for every frame
    const lights = (process.env.VOX_LIGHTS || '').split(';').filter(Boolean).map(t => t.split(',').map(Number)).map(q => [q[0], q[1], q[2], q[3] / 255, q[4] / 255, q[5] / 255, q[6]]);
    const px = +(process.env.VOX_PIXEL || 0), toon = +(process.env.VOX_TOON || 2);   // VOX_PIXEL=5: one art pixel = 5 x 5 at zoom 1
    jobs = cams.map((c, i) => ({ mode, cam: c.split(',').map(Number), lights, px, toon, w: 1920, h: 1080, out: out.replace('.png', `_${i}.png`) }));
  }
  const browser = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage();
  page.on('console', m => console.log('page:', m.text())); page.on('pageerror', e => console.log('page error:', e.message));
  await page.route('http://vox/**', r => {
    const f = r.request().url().slice('http://vox/'.length);
    if (f === 'index.html') return r.fulfill({ body: PAGE, contentType: 'text/html' });
    if (!files[f]) return r.fulfill({ status: 404 });
    r.fulfill({ body: files[f], contentType: f.endsWith('.png') ? 'image/png' : 'application/octet-stream',
                headers: { 'Access-Control-Allow-Origin': '*' } });
  });
  await page.goto('http://vox/index.html');
  for (const j of jobs) {
    const url = await page.evaluate(job => window.run(job), j);
    fs.writeFileSync(j.out, Buffer.from(url.split(',')[1], 'base64'));
    console.log('wrote', j.out);
  }
  await browser.close();
})().catch(e => { console.error(e); process.exit(1); });
