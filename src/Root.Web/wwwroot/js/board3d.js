// board3d.js — CHỈ VẼ. Mọi luật chơi nằm trong C# (Root.Core).
// C# gọi: initBoard(host, map, dotnetRef) → updateState(snapshot) → highlight(selected, targets) → disposeBoard()
// JS gọi ngược: dotnetRef.invokeMethodAsync('OnClearingClicked', id)

import * as THREE from 'https://esm.sh/three@0.170.0';
import { OrbitControls } from 'https://esm.sh/three@0.170.0/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'https://esm.sh/three@0.170.0/examples/jsm/loaders/GLTFLoader.js';

const SCALE = 0.22;            // map 0..100 → world ~ -11..11
const CLEARING_RADIUS = 1.45;

const SUIT_COLORS = { Fox: 0xc9483b, Rabbit: 0xe6c25a, Mouse: 0xe38a3c, Bird: 0x6fa8dc };
const FACTION_COLORS = { MarquiseCat: 0xe07b39, EyrieDynasty: 0x3566b0 };
const BUILDING_COLORS = { Sawmill: 0xb5651d, Workshop: 0xd98c3a, Recruiter: 0xf2a65a, Roost: 0x3566b0 };

let ctx = null;

// ----------------------------------------------------------------------------- public API

export async function initBoard(host, map, dotnetRef) {
    disposeBoard();

    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    host.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    scene.background = new THREE.Color(0x1d2b1f);
    scene.fog = new THREE.Fog(0x1d2b1f, 30, 60);

    const camera = new THREE.PerspectiveCamera(45, 1, 0.1, 200);
    camera.position.set(0, 22, 17);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.set(0, 0, 1);
    controls.enableDamping = true;
    controls.maxPolarAngle = Math.PI * 0.42;
    controls.minDistance = 10;
    controls.maxDistance = 40;

    // Ánh sáng
    scene.add(new THREE.HemisphereLight(0xfff4d6, 0x2a3a22, 0.9));
    const sun = new THREE.DirectionalLight(0xffffff, 1.6);
    sun.position.set(-10, 20, 8);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    Object.assign(sun.shadow.camera, { left: -16, right: 16, top: 16, bottom: -16 });
    scene.add(sun);

    ctx = {
        renderer, scene, camera, controls, host, dotnetRef,
        clearings: new Map(),   // id → { mesh, ring, pieces: Group, pos }
        pulse: 0, frame: 0,
        warriorTemplate: null,
        disposers: []
    };

    buildBoard(map);
    await tryLoadGlbModels();

    // Resize theo container
    const ro = new ResizeObserver(() => resize());
    ro.observe(host);
    ctx.disposers.push(() => ro.disconnect());
    resize();

    // Click (bỏ qua khi kéo xoay camera)
    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    let down = null;
    const onDown = e => { down = { x: e.clientX, y: e.clientY }; };
    const onUp = e => {
        if (!down || Math.hypot(e.clientX - down.x, e.clientY - down.y) > 6) return;
        const id = pick(e, raycaster, pointer);
        if (id != null) ctx.dotnetRef.invokeMethodAsync('OnClearingClicked', id);
    };
    const onMove = e => {
        renderer.domElement.style.cursor = pick(e, raycaster, pointer) != null ? 'pointer' : 'grab';
    };
    renderer.domElement.addEventListener('pointerdown', onDown);
    renderer.domElement.addEventListener('pointerup', onUp);
    renderer.domElement.addEventListener('pointermove', onMove);
    ctx.disposers.push(() => {
        renderer.domElement.removeEventListener('pointerdown', onDown);
        renderer.domElement.removeEventListener('pointerup', onUp);
        renderer.domElement.removeEventListener('pointermove', onMove);
    });

    const loop = () => {
        ctx.frame = requestAnimationFrame(loop);
        ctx.pulse += 0.05;
        for (const c of ctx.clearings.values()) {
            if (c.ring.visible && c.ring.userData.target)
                c.ring.material.opacity = 0.45 + 0.35 * Math.sin(ctx.pulse * 2);
        }
        controls.update();
        renderer.render(scene, camera);
    };
    loop();
}

export function updateState(snapshot) {
    if (!ctx) return;
    for (const cs of snapshot.clearings) {
        const c = ctx.clearings.get(cs.id);
        if (!c) continue;
        clearGroup(c.pieces);
        placePieces(c, cs);
        c.rulerBadge.material.color.set(cs.ruler ? FACTION_COLORS[cs.ruler] : 0x555555);
        c.rulerBadge.visible = !!cs.ruler;
    }
}

export function highlight(selected, targets) {
    if (!ctx) return;
    const set = new Set(targets || []);
    for (const [id, c] of ctx.clearings) {
        const isSel = id === selected, isTarget = set.has(id);
        c.ring.visible = isSel || isTarget;
        c.ring.userData.target = isTarget && !isSel;
        c.ring.material.color.set(isSel ? 0xfff176 : 0x7dff8a);
        c.ring.material.opacity = 0.9;
    }
}

export function disposeBoard() {
    if (!ctx) return;
    cancelAnimationFrame(ctx.frame);
    ctx.disposers.forEach(d => d());
    ctx.controls.dispose();
    ctx.scene.traverse(o => {
        o.geometry?.dispose?.();
        const mats = Array.isArray(o.material) ? o.material : [o.material];
        mats.forEach(m => { m?.map?.dispose?.(); m?.dispose?.(); });
    });
    ctx.renderer.dispose();
    ctx.renderer.domElement.remove();
    ctx = null;
}

// ----------------------------------------------------------------------------- dựng bàn cờ

function toWorld(x, y) { return new THREE.Vector3((x - 50) * SCALE, 0, (y - 50) * SCALE); }

function buildBoard(map) {
    const { scene } = ctx;

    // Mặt bàn + nền đất rừng
    const table = new THREE.Mesh(
        new THREE.BoxGeometry(28, 0.6, 26),
        new THREE.MeshStandardMaterial({ color: 0x5b3b22, roughness: 0.9 }));
    table.position.y = -0.35;
    table.receiveShadow = true;
    scene.add(table);

    const ground = new THREE.Mesh(
        new THREE.PlaneGeometry(26, 24),
        new THREE.MeshStandardMaterial({ color: 0x5d8a3f, roughness: 1 }));
    ground.rotation.x = -Math.PI / 2;
    ground.position.y = -0.04;
    ground.receiveShadow = true;
    scene.add(ground);

    const positions = new Map(map.clearings.map(c => [c.id, toWorld(c.x, c.y)]));

    // Đường mòn
    const pathMat = new THREE.MeshStandardMaterial({ color: 0xd8c39a, roughness: 1 });
    const drawn = new Set();
    for (const c of map.clearings) {
        for (const n of c.connections) {
            const key = [Math.min(c.id, n), Math.max(c.id, n)].join('-');
            if (drawn.has(key) || !positions.has(n)) continue;
            drawn.add(key);
            const a = positions.get(c.id), b = positions.get(n);
            const len = a.distanceTo(b);
            const path = new THREE.Mesh(new THREE.BoxGeometry(0.45, 0.04, len), pathMat);
            path.position.copy(a).add(b).multiplyScalar(0.5);
            path.position.y = -0.01;
            path.lookAt(b.x, path.position.y, b.z);
            path.receiveShadow = true;
            scene.add(path);
        }
    }

    // Bãi trống
    for (const c of map.clearings) {
        const pos = positions.get(c.id);
        const disc = new THREE.Mesh(
            new THREE.CylinderGeometry(CLEARING_RADIUS, CLEARING_RADIUS * 1.05, 0.16, 48),
            new THREE.MeshStandardMaterial({ color: 0xe9dcc0, roughness: 0.85 }));
        disc.position.copy(pos).setY(0.06);
        disc.receiveShadow = true;
        disc.userData.clearingId = c.id;
        scene.add(disc);

        // Viền màu theo chất (suit)
        const rim = new THREE.Mesh(
            new THREE.TorusGeometry(CLEARING_RADIUS, 0.09, 8, 48),
            new THREE.MeshStandardMaterial({ color: SUIT_COLORS[c.suit] ?? 0xffffff }));
        rim.rotation.x = Math.PI / 2;
        rim.position.copy(pos).setY(0.15);
        rim.userData.clearingId = c.id;
        scene.add(rim);

        // Vòng highlight
        const ring = new THREE.Mesh(
            new THREE.RingGeometry(CLEARING_RADIUS + 0.12, CLEARING_RADIUS + 0.38, 48),
            new THREE.MeshBasicMaterial({ color: 0xfff176, transparent: true, opacity: 0.9, side: THREE.DoubleSide }));
        ring.rotation.x = -Math.PI / 2;
        ring.position.copy(pos).setY(0.05);
        ring.visible = false;
        scene.add(ring);

        // Ô xây trống
        for (let i = 0; i < c.slots; i++) {
            const slot = new THREE.Mesh(
                new THREE.BoxGeometry(0.5, 0.02, 0.5),
                new THREE.MeshStandardMaterial({ color: 0xffffff, transparent: true, opacity: 0.55 }));
            slot.position.copy(pos).add(slotOffset(i, c.slots)).setY(0.15);
            scene.add(slot);
        }

        // Nhãn số + biểu tượng chất
        const label = makeLabel(`${c.id}`, SUIT_COLORS[c.suit]);
        label.position.copy(pos).add(new THREE.Vector3(-CLEARING_RADIUS * 0.85, 0.6, -CLEARING_RADIUS * 0.85));
        scene.add(label);

        const rulerBadge = new THREE.Mesh(
            new THREE.CylinderGeometry(0.16, 0.16, 0.08, 16),
            new THREE.MeshStandardMaterial({ color: 0x555555 }));
        rulerBadge.position.copy(pos).add(new THREE.Vector3(CLEARING_RADIUS * 0.85, 0.2, -CLEARING_RADIUS * 0.85));
        rulerBadge.visible = false;
        scene.add(rulerBadge);

        const pieces = new THREE.Group();
        scene.add(pieces);

        ctx.clearings.set(c.id, { mesh: disc, rim, ring, pieces, pos, slots: c.slots, rulerBadge });
    }

    plantForest(positions, map);
}

function slotOffset(i, total) {
    const spacing = 0.62;
    const x = (i - (total - 1) / 2) * spacing;
    return new THREE.Vector3(x, 0, 0.75);
}

/** Rải cây thông ngẫu nhiên (có seed) tránh bãi trống và đường mòn. */
function plantForest(positions, map) {
    let seed = 1337;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const pts = [...positions.values()];
    const segs = [];
    for (const c of map.clearings) for (const n of c.connections)
        if (positions.has(n)) segs.push([positions.get(c.id), positions.get(n)]);

    const trunkGeo = new THREE.CylinderGeometry(0.06, 0.09, 0.4, 6);
    const trunkMat = new THREE.MeshStandardMaterial({ color: 0x6b4423 });
    const leafGeo = new THREE.ConeGeometry(0.42, 1.0, 7);
    const leafMats = [0x2f6b34, 0x3a7d3b, 0x285c2e].map(c => new THREE.MeshStandardMaterial({ color: c, flatShading: true }));

    let planted = 0;
    for (let tries = 0; tries < 2500 && planted < 220; tries++) {
        const p = new THREE.Vector3((rand() - 0.5) * 25, 0, (rand() - 0.5) * 23);
        if (pts.some(q => q.distanceTo(p) < CLEARING_RADIUS + 0.6)) continue;
        if (segs.some(([a, b]) => distToSegment(p, a, b) < 0.55)) continue;
        const s = 0.7 + rand() * 0.7;
        const tree = new THREE.Group();
        const trunk = new THREE.Mesh(trunkGeo, trunkMat);
        trunk.position.y = 0.2;
        const leaves = new THREE.Mesh(leafGeo, leafMats[Math.floor(rand() * leafMats.length)]);
        leaves.position.y = 0.85;
        trunk.castShadow = leaves.castShadow = true;
        tree.add(trunk, leaves);
        tree.position.copy(p);
        tree.scale.setScalar(s);
        tree.rotation.y = rand() * Math.PI;
        ctx.scene.add(tree);
        planted++;
    }
}

function distToSegment(p, a, b) {
    const ab = new THREE.Vector3().subVectors(b, a), ap = new THREE.Vector3().subVectors(p, a);
    const t = Math.max(0, Math.min(1, ap.dot(ab) / ab.lengthSq()));
    return a.clone().addScaledVector(ab, t).distanceTo(p);
}

// ----------------------------------------------------------------------------- quân cờ

function placePieces(c, cs) {
    // Công trình trên ô xây
    cs.buildings.forEach((b, i) => {
        const m = makeBuilding(b);
        m.position.copy(c.pos).add(slotOffset(i, c.slots)).setY(0.16);
        c.pieces.add(m);
    });

    // Quân lính: Mèo bên trái, Chim bên phải
    addWarriors(c, cs.cat, 'MarquiseCat', -0.55);
    addWarriors(c, cs.eyrie, 'EyrieDynasty', 0.55);

    // Token gỗ + Keep
    for (let i = 0; i < cs.wood; i++) {
        const w = new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.12, 10),
            new THREE.MeshStandardMaterial({ color: 0x8b5a2b }));
        w.position.copy(c.pos).add(new THREE.Vector3(-0.2 + (i % 4) * 0.28, 0.2 + Math.floor(i / 4) * 0.13, -0.95));
        w.castShadow = true;
        c.pieces.add(w);
    }
    if (cs.keep) {
        const keep = new THREE.Group();
        const tower = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.26, 0.6, 8),
            new THREE.MeshStandardMaterial({ color: 0x9e9e9e }));
        tower.position.y = 0.3;
        const roof = new THREE.Mesh(new THREE.ConeGeometry(0.3, 0.3, 8),
            new THREE.MeshStandardMaterial({ color: FACTION_COLORS.MarquiseCat }));
        roof.position.y = 0.75;
        tower.castShadow = roof.castShadow = true;
        keep.add(tower, roof);
        keep.position.copy(c.pos).add(new THREE.Vector3(0.8, 0.14, -0.6));
        c.pieces.add(keep);
    }
}

function addWarriors(c, count, faction, xOffset) {
    if (!count) return;
    const shown = Math.min(count, 6);
    for (let i = 0; i < shown; i++) {
        const m = makeWarrior(faction);
        const col = i % 3, row = Math.floor(i / 3);
        m.position.copy(c.pos).add(new THREE.Vector3(xOffset + (col - 1) * 0.3, 0.14, -0.2 + row * 0.35));
        c.pieces.add(m);
    }
    if (count > 1) {
        const label = makeLabel(`×${count}`, FACTION_COLORS[faction], 0.55);
        label.position.copy(c.pos).add(new THREE.Vector3(xOffset, 1.05, 0));
        c.pieces.add(label);
    }
}

function makeWarrior(faction) {
    if (ctx.warriorTemplate) {
        const m = ctx.warriorTemplate.clone(true);
        m.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); o.material.color.set(FACTION_COLORS[faction]); } });
        return m;
    }
    // Meeple thủ tục: thân lathe + đầu cầu + tai (mèo nhọn / chim có mỏ)
    const mat = new THREE.MeshStandardMaterial({ color: FACTION_COLORS[faction], roughness: 0.6 });
    const g = new THREE.Group();
    const body = new THREE.Mesh(new THREE.LatheGeometry([
        new THREE.Vector2(0, 0), new THREE.Vector2(0.12, 0), new THREE.Vector2(0.11, 0.12),
        new THREE.Vector2(0.07, 0.28), new THREE.Vector2(0, 0.3)], 12), mat);
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.09, 12, 10), mat);
    head.position.y = 0.36;
    g.add(body, head);
    if (faction === 'MarquiseCat') {
        for (const s of [-1, 1]) {
            const ear = new THREE.Mesh(new THREE.ConeGeometry(0.035, 0.08, 6), mat);
            ear.position.set(0.05 * s, 0.45, 0);
            g.add(ear);
        }
    } else {
        const beak = new THREE.Mesh(new THREE.ConeGeometry(0.03, 0.08, 6),
            new THREE.MeshStandardMaterial({ color: 0xf2c14e }));
        beak.rotation.x = Math.PI / 2;
        beak.position.set(0, 0.35, 0.1);
        g.add(beak);
    }
    g.traverse(o => { if (o.isMesh) o.castShadow = true; });
    return g;
}

function makeBuilding(b) {
    const g = new THREE.Group();
    const color = BUILDING_COLORS[b.type] ?? FACTION_COLORS[b.owner];
    const base = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.32, 0.42),
        new THREE.MeshStandardMaterial({ color }));
    base.position.y = 0.16;
    const roofGeo = b.type === 'Roost'
        ? new THREE.ConeGeometry(0.34, 0.32, 4)
        : new THREE.CylinderGeometry(0, 0.34, 0.25, 4);
    const roof = new THREE.Mesh(roofGeo, new THREE.MeshStandardMaterial({ color: 0x4e342e }));
    roof.position.y = 0.45;
    roof.rotation.y = Math.PI / 4;
    base.castShadow = roof.castShadow = true;
    g.add(base, roof);
    const icon = makeLabel({ Sawmill: '🪚', Workshop: '🔨', Recruiter: '⛺', Roost: '🪺' }[b.type] ?? '?', null, 0.45);
    icon.position.y = 0.85;
    g.add(icon);
    return g;
}

// ----------------------------------------------------------------------------- tiện ích

function makeLabel(text, color, size = 0.7) {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 128;
    const g = canvas.getContext('2d');
    if (color != null) {
        g.fillStyle = '#' + color.toString(16).padStart(6, '0');
        g.beginPath(); g.arc(64, 64, 56, 0, Math.PI * 2); g.fill();
        g.lineWidth = 8; g.strokeStyle = '#2b1d0e'; g.stroke();
    }
    g.fillStyle = color != null ? '#fff' : '#000';
    g.font = `bold ${text.length > 2 ? 52 : 70}px system-ui, sans-serif`;
    g.textAlign = 'center'; g.textBaseline = 'middle';
    g.fillText(text, 64, 68);
    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, depthTest: false }));
    sprite.scale.setScalar(size);
    sprite.renderOrder = 10;
    return sprite;
}

function clearGroup(group) {
    for (const child of [...group.children]) {
        group.remove(child);
        child.traverse(o => {
            o.geometry?.dispose?.();
            if (o.material) { o.material.map?.dispose?.(); o.material.dispose?.(); }
        });
    }
}

function pick(e, raycaster, pointer) {
    const rect = ctx.renderer.domElement.getBoundingClientRect();
    pointer.x = ((e.clientX - rect.left) / rect.width) * 2 - 1;
    pointer.y = -((e.clientY - rect.top) / rect.height) * 2 + 1;
    raycaster.setFromCamera(pointer, ctx.camera);
    const targets = [...ctx.clearings.values()].flatMap(c => [c.mesh, c.rim]);
    const hit = raycaster.intersectObjects(targets, false)[0];
    return hit ? hit.object.userData.clearingId : null;
}

function resize() {
    const { host, renderer, camera } = ctx;
    const w = host.clientWidth || window.innerWidth, h = host.clientHeight || window.innerHeight;
    renderer.setSize(w, h, false);
    renderer.domElement.style.width = '100%';
    renderer.domElement.style.height = '100%';
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
}

/** Nếu có wwwroot/models/warrior.glb thì dùng làm meeple, không thì dùng mô hình thủ tục. */
async function tryLoadGlbModels() {
    try {
        const res = await fetch('models/warrior.glb', { method: 'HEAD' });
        const type = res.headers.get('content-type') || '';
        if (!res.ok || type.includes('text/html')) return;
        const gltf = await new GLTFLoader().loadAsync('models/warrior.glb');
        const model = gltf.scene;
        const box = new THREE.Box3().setFromObject(model);
        model.scale.setScalar(0.45 / (box.max.y - box.min.y || 1));
        model.traverse(o => { if (o.isMesh) o.castShadow = true; });
        ctx.warriorTemplate = model;
    } catch { /* không có model → dùng meeple thủ tục */ }
}
