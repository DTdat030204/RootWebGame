// meeple3d.js — Tự động đúc quân cờ / công trình gỗ 3D (ExtrudeGeometry + vát cạnh bevel + ốp texture không viền)
// trực tiếp từ ảnh .png tách nền (hoặc nền đặc) đặt trong wwwroot/models/<faction>/.

import * as THREE from 'https://esm.sh/three@0.170.0';

/**
 * Tải ảnh PNG của meeple/công trình và đúc thành Mesh gỗ 3D đứng thẳng trên mặt bàn (đế tại y = 0).
 * @param {string} url Đường dẫn ảnh (vd: 'models/cat/Cat_meeple.png')
 * @param {object} opts { height, thicknessRatio, sideColor }
 * @returns {Promise<THREE.Group | null>}
 */
export async function buildExtrudedMeepleFromImage(url, opts = {}) {
    const height = opts.height ?? 0.62;
    const thicknessRatio = opts.thicknessRatio ?? 0.22;
    const fallbackSideColor = opts.sideColor ?? 0xa85828;

    const img = await loadImage(url);
    if (!img) return null;

    // 1. Đọc dữ liệu pixel ở độ phân giải vừa phải để tách nền & tìm khung bao (bounding box) sát chân quân cờ
    const scanMax = 512;
    const scale = Math.min(1, scanMax / Math.max(img.width, img.height));
    const sw = Math.max(16, Math.round(img.width * scale));
    const sh = Math.max(16, Math.round(img.height * scale));

    const scanCanvas = document.createElement('canvas');
    scanCanvas.width = sw;
    scanCanvas.height = sh;
    const sctx = scanCanvas.getContext('2d', { willReadFrequently: true });
    sctx.drawImage(img, 0, 0, sw, sh);
    const sdata = sctx.getImageData(0, 0, sw, sh).data;

    // Tự nhận diện ảnh đã tách nền alpha hay ảnh nền đặc (đen / trắng / màu đồng nhất, vd Hundreds_meeple_2.png)
    const hasAlphaBg = sdata[3] < 128;
    const bgRgb = [sdata[0], sdata[1], sdata[2]];
    const fgPixels = buildForegroundMask(sdata, sw, sh, hasAlphaBg, bgRgb);
    const isForeground = (pixelIndex) => fgPixels[pixelIndex] === 1;

    let minX = sw, maxX = -1, minY = sh, maxY = -1;
    for (let y = 0; y < sh; y++) {
        for (let x = 0; x < sw; x++) {
            if (isForeground(y * sw + x)) {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
    }
    if (maxX <= minX || maxY <= minY) return null;

    const cropW = maxX - minX + 1;
    const cropH = maxY - minY + 1;
    const aspect = cropW / cropH;

    // 2. Tạo lưới nhị phân (binary mask) có viền rỗng 1 ô bao quanh để dò biên khép kín không tự cắt
    const gridH = 160;
    const gridW = Math.max(24, Math.round(gridH * aspect));
    const gw = gridW + 2;
    const gh = gridH + 2;
    const rawMask = new Uint8Array(gw * gh);

    for (let gy = 0; gy < gridH; gy++) {
        const sy = Math.min(sh - 1, minY + Math.floor(((gy + 0.5) / gridH) * cropH));
        for (let gx = 0; gx < gridW; gx++) {
            const sx = Math.min(sw - 1, minX + Math.floor(((gx + 0.5) / gridW) * cropW));
            if (isForeground(sy * sw + sx)) {
                rawMask[(gy + 1) * gw + (gx + 1)] = 1;
            }
        }
    }

    const cleanMask = keepLargestComponent(rawMask, gw, gh);
    const rawLoop = traceBoundaryEdges(cleanMask, gw, gh);
    if (!rawLoop || rawLoop.length < 8) return null;

    // Làm mượt bậc thang pixel + rút gọn đỉnh bằng Ramer-Douglas-Peucker
    const smoothed = smoothClosedLoop(rawLoop, 3);
    const simplified = simplifyClosedLoop(smoothed, 0.65);
    if (simplified.length < 6) return null;

    // 3. Chuyển đường biên sang toạ độ thực 3D: tâm ngang tại x = 0, đế đứng sát y = 0, đỉnh tai tại y = height
    const width = height * aspect;
    const pts2d = simplified.map(p => new THREE.Vector2(
        ((p.x - 1) / gridW - 0.5) * width,
        (1.0 - (p.y - 1) / gridH) * height
    ));

    // Đảm bảo chiều ngược kim đồng hồ (CCW) chuẩn cho THREE.Shape
    if (signedArea(pts2d) < 0) pts2d.reverse();

    const shape = new THREE.Shape(pts2d);
    const depth = height * thicknessRatio;
    const bevelSize = Math.min(width, height) * 0.018;
    const bevelThickness = depth * 0.14;

    const geometry = new THREE.ExtrudeGeometry(shape, {
        depth,
        bevelEnabled: true,
        bevelSegments: 3,
        steps: 1,
        bevelSize,
        bevelThickness,
        curveSegments: 1
    });

    // Đưa tâm khối gỗ về z = 0 và gán UV phẳng khớp 1:1 với khung crop của ảnh gốc
    geometry.translate(0, 0, -depth / 2);
    geometry.computeBoundingBox();
    const minYGeo = geometry.boundingBox.min.y;
    if (Math.abs(minYGeo) > 1e-4) geometry.translate(0, -minYGeo, 0);

    const posAttr = geometry.attributes.position;
    const uvAttr = geometry.attributes.uv;
    for (let i = 0; i < posAttr.count; i++) {
        const vx = posAttr.getX(i);
        const vy = posAttr.getY(i);
        const u = THREE.MathUtils.clamp(vx / width + 0.5, 0.004, 0.996);
        const v = THREE.MathUtils.clamp(vy / height, 0.004, 0.996);
        uvAttr.setXY(i, u, v);
    }
    uvAttr.needsUpdate = true;
    geometry.computeVertexNormals();
    geometry.userData.shared = true;

    // 4. Tạo texture mặt trước/sau đã khử viền màu nền (edge RGB dilation)
    const { texture, edgeColor } = buildDilatedTexture(img, minX / scale, minY / scale, cropW / scale, cropH / scale, hasAlphaBg, bgRgb, fallbackSideColor);
    texture.userData = { shared: true };

    const capMat = new THREE.MeshStandardMaterial({
        map: texture,
        roughness: 0.58,
        metalness: 0.03
    });
    const sideMat = new THREE.MeshStandardMaterial({
        color: opts.sideColor ?? edgeColor,
        roughness: 0.72,
        metalness: 0.03
    });
    capMat.userData.shared = true;
    sideMat.userData.shared = true;

    const mesh = new THREE.Mesh(geometry, [capMat, sideMat]);
    mesh.castShadow = true;
    mesh.receiveShadow = true;

    const group = new THREE.Group();
    group.add(mesh);
    return group;
}

// ----------------------------------------------------------------------------- Xử lý ảnh & khử viền Halo

/**
 * Tạo mặt nạ tiền cảnh (1 = quân cờ, 0 = nền):
 * - Nếu ảnh đã tách nền sẵn (alpha < 128 ở góc): lọc theo alpha >= 115.
 * - Nếu ảnh có nền đặc (đen, trắng hoặc màu đồng nhất ở 4 góc): flood-fill từ mép ảnh vào để bóc sạch nền
 *   mà không ăn nhầm các mảng lông/mắt màu tối nằm bên trong viền gỗ của quân cờ.
 */
function buildForegroundMask(rgba, w, h, hasAlphaBg, bgRgb = [255, 255, 255]) {
    const fg = new Uint8Array(w * h);
    if (hasAlphaBg) {
        for (let i = 0; i < w * h; i++) {
            if (rgba[i * 4 + 3] >= 115) fg[i] = 1;
        }
        return fg;
    }

    const [bgR, bgG, bgB] = bgRgb;
    const tolSq = 44 * 44;
    const isBgColor = (i) => {
        const idx = i * 4;
        if (rgba[idx + 3] < 115) return true;
        const dr = rgba[idx] - bgR;
        const dg = rgba[idx + 1] - bgG;
        const db = rgba[idx + 2] - bgB;
        return (dr * dr + dg * dg + db * db) <= tolSq;
    };

    fg.fill(1);
    const visited = new Uint8Array(w * h);
    const queue = new Int32Array(w * h);
    let head = 0, tail = 0;

    const tryPush = (i) => {
        if (!visited[i] && isBgColor(i)) {
            visited[i] = 1;
            fg[i] = 0;
            queue[tail++] = i;
        }
    };

    for (let x = 0; x < w; x++) {
        tryPush(x);
        tryPush((h - 1) * w + x);
    }
    for (let y = 0; y < h; y++) {
        tryPush(y * w);
        tryPush(y * w + (w - 1));
    }

    while (head < tail) {
        const cur = queue[head++];
        const cx = cur % w, cy = (cur - cx) / w;
        if (cx > 0) tryPush(cur - 1);
        if (cx + 1 < w) tryPush(cur + 1);
        if (cy > 0) tryPush(cur - w);
        if (cy + 1 < h) tryPush(cur + w);
    }
    return fg;
}

function loadImage(url) {
    return new Promise(resolve => {
        const img = new Image();
        img.crossOrigin = 'anonymous';
        img.onload = () => resolve(img);
        img.onerror = () => resolve(null);
        img.src = url;
    });
}

function buildDilatedTexture(img, sx, sy, sw, sh, hasAlphaBg, bgRgb, fallbackColor) {
    const texH = 512;
    const texW = Math.max(64, Math.round(texH * (sw / sh)));
    const canvas = document.createElement('canvas');
    canvas.width = texW;
    canvas.height = texH;
    const g = canvas.getContext('2d', { willReadFrequently: true });
    g.drawImage(img, sx, sy, sw, sh, 0, 0, texW, texH);

    const imgData = g.getImageData(0, 0, texW, texH);
    const d = imgData.data;
    const valid = buildForegroundMask(d, texW, texH, hasAlphaBg, bgRgb);

    let sumR = 0, sumG = 0, sumB = 0, borderSamples = 0;

    for (let i = 0; i < texW * texH; i++) {
        if (valid[i]) d[i * 4 + 3] = 255;
    }

    // Lan màu biên ra ngoài 8 lớp pixel để khử sạch viền răng cưa / màu rác dưới kênh alpha
    for (let pass = 0; pass < 8; pass++) {
        const newlyFilled = [];
        for (let y = 0; y < texH; y++) {
            for (let x = 0; x < texW; x++) {
                const i = y * texW + x;
                if (valid[i]) continue;
                let r = 0, gg = 0, b = 0, cnt = 0;
                for (const [dx, dy] of [[-1, 0], [1, 0], [0, -1], [0, 1], [-1, -1], [1, -1], [-1, 1], [1, 1]]) {
                    const nx = x + dx, ny = y + dy;
                    if (nx < 0 || nx >= texW || ny < 0 || ny >= texH) continue;
                    const ni = ny * texW + nx;
                    if (valid[ni]) {
                        r += d[ni * 4];
                        gg += d[ni * 4 + 1];
                        b += d[ni * 4 + 2];
                        cnt++;
                    }
                }
                if (cnt > 0) {
                    const mr = Math.round(r / cnt), mg = Math.round(gg / cnt), mb = Math.round(b / cnt);
                    newlyFilled.push([i, mr, mg, mb]);
                    if (pass === 0) {
                        sumR += mr; sumG += mg; sumB += mb; borderSamples++;
                    }
                }
            }
        }
        for (const [i, mr, mg, mb] of newlyFilled) {
            d[i * 4] = mr;
            d[i * 4 + 1] = mg;
            d[i * 4 + 2] = mb;
            d[i * 4 + 3] = 255;
            valid[i] = 1;
        }
    }

    const edgeColor = borderSamples > 0
        ? new THREE.Color(
            (sumR / borderSamples / 255) * 0.85,
            (sumG / borderSamples / 255) * 0.85,
            (sumB / borderSamples / 255) * 0.85)
        : new THREE.Color(fallbackColor);

    const fillR = Math.round(edgeColor.r * 255);
    const fillG = Math.round(edgeColor.g * 255);
    const fillB = Math.round(edgeColor.b * 255);
    for (let i = 0; i < texW * texH; i++) {
        if (!valid[i]) {
            d[i * 4] = fillR;
            d[i * 4 + 1] = fillG;
            d[i * 4 + 2] = fillB;
            d[i * 4 + 3] = 255;
        }
    }

    g.putImageData(imgData, 0, 0);
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.anisotropy = 4;
    return { texture, edgeColor };
}

// ----------------------------------------------------------------------------- Dò biên & làm mượt đa giác

function keepLargestComponent(mask, w, h) {
    const labels = new Int32Array(w * h);
    let bestLabel = 0, bestCount = 0, currentLabel = 0;
    const queue = new Int32Array(w * h);

    for (let i = 0; i < w * h; i++) {
        if (!mask[i] || labels[i]) continue;
        currentLabel++;
        let head = 0, tail = 0, count = 0;
        queue[tail++] = i;
        labels[i] = currentLabel;
        while (head < tail) {
            const cur = queue[head++];
            count++;
            const cx = cur % w, cy = (cur - cx) / w;
            if (cx > 0 && mask[cur - 1] && !labels[cur - 1]) { labels[cur - 1] = currentLabel; queue[tail++] = cur - 1; }
            if (cx + 1 < w && mask[cur + 1] && !labels[cur + 1]) { labels[cur + 1] = currentLabel; queue[tail++] = cur + 1; }
            if (cy > 0 && mask[cur - w] && !labels[cur - w]) { labels[cur - w] = currentLabel; queue[tail++] = cur - w; }
            if (cy + 1 < h && mask[cur + w] && !labels[cur + w]) { labels[cur + w] = currentLabel; queue[tail++] = cur + w; }
        }
        if (count > bestCount) { bestCount = count; bestLabel = currentLabel; }
    }

    const out = new Uint8Array(w * h);
    for (let i = 0; i < w * h; i++) if (labels[i] === bestLabel) out[i] = 1;
    return out;
}

/**
 * Dò chu trình các cạnh biên có hướng trên lưới góc pixel (luôn giữ vùng đặc bên tay phải theo hệ trục ảnh y hướng xuống).
 * Đảm bảo tạo thành đa giác đơn khép kín không tự cắt.
 */
function traceBoundaryEdges(mask, w, h) {
    const cell = (x, y) => (x >= 0 && x < w && y >= 0 && y < h) ? mask[y * w + x] : 0;

    let startX = -1, startY = -1;
    outer:
    for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
            if (cell(x, y) === 1 && cell(x, y - 1) === 0) {
                startX = x; startY = y;
                break outer;
            }
        }
    }
    if (startX < 0) return null;

    // Hướng 0: Đông (+x), 1: Nam (+y), 2: Tây (-x), 3: Bắc (-y)
    const dx = [1, 0, -1, 0];
    const dy = [0, 1, 0, -1];

    // Kiểm tra cạnh đi từ đỉnh (vx, vy) theo hướng dir có phải cạnh biên (vùng đặc bên phải, vùng rỗng bên trái) không
    const isBoundaryEdge = (vx, vy, dir) => {
        switch (dir) {
            case 0: return cell(vx, vy) === 1 && cell(vx, vy - 1) === 0;         // Đông
            case 1: return cell(vx - 1, vy) === 1 && cell(vx, vy) === 0;         // Nam
            case 2: return cell(vx - 1, vy - 1) === 1 && cell(vx - 1, vy) === 0; // Tây
            case 3: return cell(vx, vy - 1) === 1 && cell(vx - 1, vy - 1) === 0; // Bắc
            default: return false;
        }
    };

    const points = [];
    let vx = startX, vy = startY, dir = 0;
    const maxSteps = w * h * 4;

    for (let step = 0; step < maxSteps; step++) {
        points.push({ x: vx, y: vy });
        vx += dx[dir];
        vy += dy[dir];
        if (vx === startX && vy === startY && step > 2) break;

        // Ưu tiên rẽ phải trước để tách sạch các đỉnh yên ngựa (checkerboard saddle) không gây tự cắt
        const tryOrder = [(dir + 1) % 4, dir, (dir + 3) % 4, (dir + 2) % 4];
        let found = false;
        for (const nextDir of tryOrder) {
            if (isBoundaryEdge(vx, vy, nextDir)) {
                dir = nextDir;
                found = true;
                break;
            }
        }
        if (!found) break;
    }

    return points;
}

function smoothClosedLoop(pts, iterations) {
    let cur = pts;
    for (let it = 0; it < iterations; it++) {
        const n = cur.length;
        const next = new Array(n);
        for (let i = 0; i < n; i++) {
            const prev = cur[(i - 1 + n) % n];
            const p = cur[i];
            const succ = cur[(i + 1) % n];
            next[i] = {
                x: 0.25 * prev.x + 0.5 * p.x + 0.25 * succ.x,
                y: 0.25 * prev.y + 0.5 * p.y + 0.25 * succ.y
            };
        }
        cur = next;
    }
    return cur;
}

function simplifyClosedLoop(pts, epsilon) {
    if (pts.length <= 8) return pts;
    let maxDist = -1, splitIdx = 1;
    const p0 = pts[0];
    for (let i = 1; i < pts.length; i++) {
        const d = Math.hypot(pts[i].x - p0.x, pts[i].y - p0.y);
        if (d > maxDist) { maxDist = d; splitIdx = i; }
    }
    const half1 = rdp(pts.slice(0, splitIdx + 1), epsilon);
    const half2 = rdp([...pts.slice(splitIdx), pts[0]], epsilon);
    return [...half1.slice(0, -1), ...half2.slice(0, -1)];
}

function rdp(pts, epsilon) {
    if (pts.length <= 2) return pts;
    const first = pts[0], last = pts[pts.length - 1];
    let maxDist = 0, idx = 0;
    for (let i = 1; i < pts.length - 1; i++) {
        const d = pointLineDist(pts[i], first, last);
        if (d > maxDist) { maxDist = d; idx = i; }
    }
    if (maxDist > epsilon) {
        const left = rdp(pts.slice(0, idx + 1), epsilon);
        const right = rdp(pts.slice(idx), epsilon);
        return [...left.slice(0, -1), ...right];
    }
    return [first, last];
}

function pointLineDist(p, a, b) {
    const dx = b.x - a.x, dy = b.y - a.y;
    const lenSq = dx * dx + dy * dy;
    if (lenSq < 1e-9) return Math.hypot(p.x - a.x, p.y - a.y);
    const t = THREE.MathUtils.clamp(((p.x - a.x) * dx + (p.y - a.y) * dy) / lenSq, 0, 1);
    return Math.hypot(p.x - (a.x + t * dx), p.y - (a.y + t * dy));
}

function signedArea(pts) {
    let area = 0;
    for (let i = 0; i < pts.length; i++) {
        const a = pts[i], b = pts[(i + 1) % pts.length];
        area += a.x * b.y - b.x * a.y;
    }
    return area * 0.5;
}
