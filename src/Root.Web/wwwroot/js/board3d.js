// board3d.js — CHỈ VẼ CẢNH 3D. Tuyệt đối không chứa logic game (mọi luật chơi nằm trong Root.Core C#).
// C# gọi: initBoard(host, map, dotnetRef) → updateState(snapshot) → highlight(selected, targets) → disposeBoard()
// JS gọi ngược: dotnetRef.invokeMethodAsync('OnClearingClicked', id)  (id = 0 là Hang ngầm The Burrow)

import * as THREE from 'https://esm.sh/three@0.170.0';
import { OrbitControls } from 'https://esm.sh/three@0.170.0/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'https://esm.sh/three@0.170.0/examples/jsm/loaders/GLTFLoader.js';
import { buildExtrudedMeepleFromImage } from './meeple3d.js';

const SCALE = 0.22;            // map 0..100 → world ~ -11..11
const CLEARING_RADIUS = 1.48;

const SUIT_COLORS = {
    Fox: 0xc9483b,
    Rabbit: 0xe6c25a,
    Mouse: 0xe38a3c,
    Bird: 0x6fa8dc,
    Burrow: 0x7c5838
};

const FACTION_COLORS = {
    MarquiseCat: 0xe07b39,
    EyrieDynasty: 0x3566b0,
    UndergroundDuchy: 0xb8845a,
    LordOfTheHundreds: 0xd63845,
    CorvidConspiracy: 0x6b469c,
    LizardCult: 0x7cb368
};

const BUILDING_COLORS = {
    Sawmill: 0xb5651d,
    Workshop: 0xd98c3a,
    Recruiter: 0xf2a65a,
    Roost: 0x3566b0,
    Citadel: 0x8d5b3c,
    Market: 0xc9965b,
    Stronghold: 0xb82535,
    Garden: 0x6ba85a
};

const BUILDING_ICONS = {
    Sawmill: '🪚',
    Workshop: '🔨',
    Recruiter: '⛺',
    Roost: '🪺',
    Citadel: '🏰',
    Market: '🏪',
    Stronghold: '🏯',
    Garden: '🌿'
};

// Cấu hình thư mục & tiền tố ảnh meeple 2D theo từng phe trong wwwroot/models/<folder>/.
// Hệ thống tự quét cả file gốc (<prefix>.png) lẫn các biến thể (<prefix>_1.png .. _6.png).
const MEEPLE_IMAGE_CONFIG = {
    MarquiseCat: { folder: 'cat', prefix: 'Cat_meeple', maxVariants: 6, height: 0.66, sideColor: 0xb0622f },
    EyrieDynasty: { folder: 'bird', prefix: 'Eyrie_meeple', maxVariants: 6, height: 0.68, sideColor: 0x1e3f78 },
    UndergroundDuchy: { folder: 'duchy', prefix: 'Duchy_meeple', maxVariants: 6, height: 0.65, sideColor: 0xb8956c },
    LordOfTheHundreds: { folder: 'hundreds', prefix: 'Hundreds_meeple', maxVariants: 6, height: 0.65, sideColor: 0x9e1f24 },
    Warlord: { folder: 'hundreds', prefix: 'Warlord_meeple', maxVariants: 3, height: 0.86, sideColor: 0x9e1f24 },
    CorvidConspiracy: { folder: 'corvid', prefix: 'Corvid_meeple', maxVariants: 6, height: 0.64, sideColor: 0x563680 },
    LizardCult: { folder: 'lizard', prefix: 'Lizard_meeple', maxVariants: 6, height: 0.64, sideColor: 0x82b078 }
};

// Cấu hình sẵn đường dẫn ảnh công trình & token trong từng thư mục phe (nếu chưa có ảnh sẽ tự vẽ khối thủ tục)
const BUILDING_IMAGE_CONFIG = {
    Sawmill: { url: 'models/cat/Sawmill.png', height: 0.56, sideColor: 0xb0622f },
    Workshop: { url: 'models/cat/Workshop.png', height: 0.56, sideColor: 0xb0622f },
    Recruiter: { url: 'models/cat/Recruiter.png', height: 0.56, sideColor: 0xb0622f },
    Roost: { url: 'models/bird/Roost.png', height: 0.58, sideColor: 0x1e3f78 },
    Citadel: { url: 'models/duchy/Citadel.png', height: 0.58, sideColor: 0xb8956c },
    Market: { url: 'models/duchy/Market.png', height: 0.56, sideColor: 0xb8956c },
    Stronghold: { url: 'models/hundreds/Stronghold.png', height: 0.60, sideColor: 0x9e1f24 },
    Garden: { url: 'models/lizard/Garden.png', height: 0.56, sideColor: 0x82b078 }
};

const TOKEN_IMAGE_CONFIG = {
    Wood: { url: 'models/cat/Wood.png', height: 0.36, sideColor: 0x8b5a2b },
    Keep: { url: 'models/cat/Keep.png', height: 0.78, sideColor: 0xb0622f },
    Tunnel: { url: 'models/duchy/Tunnel.png', height: 0.42, sideColor: 0x875b3b },
    Mob: { url: 'models/hundreds/Mob.png', height: 0.50, sideColor: 0x9e1f24 }
};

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
    scene.fog = new THREE.Fog(0x1d2b1f, 34, 68);

    const camera = new THREE.PerspectiveCamera(45, 1, 0.1, 220);
    camera.position.set(-1, 24, 19);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.set(-1, 0, 1);
    controls.enableDamping = true;
    controls.maxPolarAngle = Math.PI * 0.43;
    controls.minDistance = 8;
    controls.maxDistance = 44;

    scene.add(new THREE.HemisphereLight(0xfff4d6, 0x2a3a22, 0.95));
    const sun = new THREE.DirectionalLight(0xffffff, 1.65);
    sun.position.set(-12, 22, 10);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    Object.assign(sun.shadow.camera, { left: -20, right: 18, top: 18, bottom: -18 });
    scene.add(sun);

    const tunnelLinks = new THREE.Group();
    scene.add(tunnelLinks);

    ctx = {
        renderer, scene, camera, controls, host, dotnetRef,
        clearings: new Map(),   // id → { mesh, rim, ring, pieces: Group, pos, slots, rulerBadge, isBurrow }
        tunnelLinks,
        pulse: 0, frame: 0,
        warriorTemplate: null,
        factionTemplates: new Map(),
        buildingTemplates: new Map(),
        tokenTemplates: new Map(),
        disposers: []
    };

    buildBoard(map);
    await Promise.all([loadImageMeepleTemplates(), loadBuildingAndTokenTemplates(), tryLoadGlbModels()]);

    const ro = new ResizeObserver(() => resize());
    ro.observe(host);
    ctx.disposers.push(() => ro.disconnect());
    resize();

    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    let down = null;
    const onDown = e => { down = { x: e.clientX, y: e.clientY }; };
    const onUp = e => {
        if (!down || Math.hypot(e.clientX - down.x, e.clientY - down.y) > 6) return;
        const id = pick(e, raycaster, pointer);
        if (id !== null) ctx.dotnetRef.invokeMethodAsync('OnClearingClicked', id);
    };
    const onMove = e => {
        renderer.domElement.style.cursor = pick(e, raycaster, pointer) !== null ? 'pointer' : 'grab';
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
    clearGroup(ctx.tunnelLinks);
    const burrow = ctx.clearings.get(0);

    for (const cs of snapshot.clearings) {
        const c = ctx.clearings.get(cs.id);
        if (!c) continue;
        clearGroup(c.pieces);
        placePieces(c, cs);
        c.rulerBadge.material.color.set(cs.ruler ? (FACTION_COLORS[cs.ruler] ?? 0x555555) : 0x555555);
        c.rulerBadge.visible = !!cs.ruler;

        // Vẽ đường nối ngầm trực quan giữa The Burrow (id = 0) và mọi bãi trống đang có Tunnel
        if (cs.tunnel && burrow && !c.isBurrow) {
            drawTunnelArc(burrow.pos, c.pos);
        }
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
    for (const variants of ctx.factionTemplates.values()) {
        for (const tpl of variants) disposeTemplateGroup(tpl);
    }
    for (const tpl of ctx.buildingTemplates.values()) disposeTemplateGroup(tpl);
    for (const tpl of ctx.tokenTemplates.values()) disposeTemplateGroup(tpl);
    ctx.factionTemplates.clear();
    ctx.buildingTemplates.clear();
    ctx.tokenTemplates.clear();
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

    // Đường mòn mặt đất
    const pathMat = new THREE.MeshStandardMaterial({ color: 0xd8c39a, roughness: 1 });
    const drawn = new Set();
    for (const c of map.clearings) {
        if (c.isBurrow) continue;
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

    // Các bãi trống mặt đất + node đặc biệt Hang ngầm (The Burrow)
    for (const c of map.clearings) {
        const pos = positions.get(c.id);
        const radius = c.isBurrow ? CLEARING_RADIUS * 1.15 : CLEARING_RADIUS;
        const discColor = c.isBurrow ? 0x3b2819 : 0xe9dcc0;

        const disc = new THREE.Mesh(
            new THREE.CylinderGeometry(radius, radius * 1.08, c.isBurrow ? 0.34 : 0.16, 48),
            new THREE.MeshStandardMaterial({ color: discColor, roughness: 0.88 }));
        disc.position.copy(pos).setY(c.isBurrow ? 0.12 : 0.06);
        disc.receiveShadow = true;
        disc.userData.clearingId = c.id;
        scene.add(disc);

        const rim = new THREE.Mesh(
            new THREE.TorusGeometry(radius, 0.09, 8, 48),
            new THREE.MeshStandardMaterial({ color: SUIT_COLORS[c.suit] ?? 0xffffff }));
        rim.rotation.x = Math.PI / 2;
        rim.position.copy(pos).setY(c.isBurrow ? 0.28 : 0.15);
        rim.userData.clearingId = c.id;
        scene.add(rim);

        const ring = new THREE.Mesh(
            new THREE.RingGeometry(radius + 0.12, radius + 0.38, 48),
            new THREE.MeshBasicMaterial({ color: 0xfff176, transparent: true, opacity: 0.9, side: THREE.DoubleSide }));
        ring.rotation.x = -Math.PI / 2;
        ring.position.copy(pos).setY(0.05);
        ring.visible = false;
        scene.add(ring);

        for (let i = 0; i < c.slots; i++) {
            const slot = new THREE.Mesh(
                new THREE.BoxGeometry(0.48, 0.02, 0.48),
                new THREE.MeshStandardMaterial({ color: 0xffffff, transparent: true, opacity: 0.55 }));
            slot.position.copy(pos).add(slotOffset(i, c.slots)).setY(0.15);
            scene.add(slot);
        }

        const labelText = c.isBurrow ? '🕳' : `${c.id}`;
        const label = makeLabel(labelText, SUIT_COLORS[c.suit]);
        label.position.copy(pos).add(new THREE.Vector3(-radius * 0.82, 0.65, -radius * 0.82));
        scene.add(label);

        const rulerBadge = new THREE.Mesh(
            new THREE.CylinderGeometry(0.16, 0.16, 0.08, 16),
            new THREE.MeshStandardMaterial({ color: 0x555555 }));
        rulerBadge.position.copy(pos).add(new THREE.Vector3(radius * 0.82, 0.22, -radius * 0.82));
        rulerBadge.visible = false;
        scene.add(rulerBadge);

        const pieces = new THREE.Group();
        scene.add(pieces);

        ctx.clearings.set(c.id, {
            mesh: disc, rim, ring, pieces, pos,
            slots: c.slots, rulerBadge, isBurrow: !!c.isBurrow
        });
    }

    plantForest(positions, map);
}

function drawTunnelArc(fromPos, toPos) {
    const mid = fromPos.clone().add(toPos).multiplyScalar(0.5);
    mid.y = 1.6;
    const curve = new THREE.QuadraticBezierCurve3(
        fromPos.clone().setY(0.32),
        mid,
        toPos.clone().setY(0.22)
    );
    const points = curve.getPoints(28);
    const geo = new THREE.BufferGeometry().setFromPoints(points);
    const mat = new THREE.LineDashedMaterial({ color: 0xd9a066, dashSize: 0.35, gapSize: 0.2 });
    const line = new THREE.Line(geo, mat);
    line.computeLineDistances();
    ctx.tunnelLinks.add(line);
}

function slotOffset(i, total) {
    const spacing = 0.58;
    const x = (i - (total - 1) / 2) * spacing;
    return new THREE.Vector3(x, 0, 0.82);
}

/** Rải cây thông ngẫu nhiên (có seed) tránh bãi trống và đường mòn. */
function plantForest(positions, map) {
    let seed = 1337;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const surfaceClearings = map.clearings.filter(c => !c.isBurrow);
    const pts = surfaceClearings.map(c => positions.get(c.id));
    const segs = [];
    for (const c of surfaceClearings) for (const n of c.connections)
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

// ----------------------------------------------------------------------------- quân cờ, công trình & token 4 phe

function placePieces(c, cs) {
    const baseY = c.isBurrow ? 0.29 : 0.14;

    if (c.isBurrow) {
        addWarriors(c, cs.duchy, 'UndergroundDuchy', 0, 0, baseY);
        return;
    }

    // Công trình trên ô xây
    cs.buildings.forEach((b, i) => {
        const m = makeBuilding(b);
        m.position.copy(c.pos).add(slotOffset(i, c.slots)).setY(baseY + 0.02);
        c.pieces.add(m);
    });

    // Bố trí linh hoạt theo số phe đang có quân mặt tại bãi trống (hỗ trợ đủ cả 6 phe không đè nhau)
    const presentGroups = [
        ['MarquiseCat', cs.cat],
        ['EyrieDynasty', cs.eyrie],
        ['UndergroundDuchy', cs.duchy],
        ['LordOfTheHundreds', cs.hundreds],
        ['CorvidConspiracy', cs.corvid],
        ['LizardCult', cs.lizard]
    ].filter(([, cnt]) => cnt > 0);

    const presetOffsets = [
        [-0.54, -0.28], [0.54, -0.28],
        [-0.54,  0.22], [0.54,  0.22],
        [ 0.0,  -0.52], [0.0,   0.38]
    ];
    presentGroups.forEach(([faction, cnt], idx) => {
        const [ox, oz] = presetOffsets[idx % presetOffsets.length];
        addWarriors(c, cnt, faction, ox, oz, baseY);
    });

    // Thực thể đặc biệt The Warlord (tướng lớn đội vương miện sừng vàng)
    if (cs.hasWarlord) {
        const warlord = makeWarlord();
        warlord.position.copy(c.pos).add(new THREE.Vector3(0.12, baseY, 0.08));
        c.pieces.add(warlord);
    }

    // Token Gỗ (Mèo)
    for (let i = 0; i < cs.wood; i++) {
        const customWood = ctx.tokenTemplates.get('Wood');
        const w = customWood
            ? customWood.clone(true)
            : new THREE.Mesh(
                new THREE.CylinderGeometry(0.12, 0.12, 0.11, 10),
                new THREE.MeshStandardMaterial({ color: 0x8b5a2b }));
        w.position.copy(c.pos).add(new THREE.Vector3(-0.35 + (i % 4) * 0.25, customWood ? baseY : 0.2 + Math.floor(i / 4) * 0.12, -0.98));
        w.castShadow = true;
        c.pieces.add(w);
    }

    // Token Keep (Mèo)
    if (cs.keep) {
        const customKeep = ctx.tokenTemplates.get('Keep');
        if (customKeep) {
            const keep = customKeep.clone(true);
            keep.position.copy(c.pos).add(new THREE.Vector3(0.86, baseY, -0.64));
            c.pieces.add(keep);
        } else {
            const keep = new THREE.Group();
            const tower = new THREE.Mesh(
                new THREE.CylinderGeometry(0.2, 0.24, 0.58, 8),
                new THREE.MeshStandardMaterial({ color: 0x9e9e9e }));
            tower.position.y = 0.29;
            const roof = new THREE.Mesh(
                new THREE.ConeGeometry(0.28, 0.28, 8),
                new THREE.MeshStandardMaterial({ color: FACTION_COLORS.MarquiseCat }));
            roof.position.y = 0.72;
            tower.castShadow = roof.castShadow = true;
            keep.add(tower, roof);
            keep.position.copy(c.pos).add(new THREE.Vector3(0.86, 0.14, -0.64));
            c.pieces.add(keep);
        }
    }

    // Token Tunnel (Chuột Chũi)
    if (cs.tunnel) {
        const customTunnel = ctx.tokenTemplates.get('Tunnel');
        if (customTunnel) {
            const tunnel = customTunnel.clone(true);
            tunnel.position.copy(c.pos).add(new THREE.Vector3(-0.92, baseY, 0.0));
            c.pieces.add(tunnel);
        } else {
            const tunnel = new THREE.Group();
            const arch = new THREE.Mesh(
                new THREE.TorusGeometry(0.22, 0.06, 8, 18),
                new THREE.MeshStandardMaterial({ color: 0x6d4c3d, roughness: 0.9 }));
            arch.rotation.x = Math.PI / 2;
            const hole = new THREE.Mesh(
                new THREE.CylinderGeometry(0.18, 0.18, 0.04, 16),
                new THREE.MeshBasicMaterial({ color: 0x120b07 }));
            tunnel.add(arch, hole);
            tunnel.position.copy(c.pos).add(new THREE.Vector3(-0.92, 0.18, 0.0));
            c.pieces.add(tunnel);
        }
    }

    // Token Mob (Chuột Lửa)
    if (cs.mob) {
        const customMob = ctx.tokenTemplates.get('Mob');
        if (customMob) {
            const mob = customMob.clone(true);
            mob.position.copy(c.pos).add(new THREE.Vector3(0.95, baseY, 0.0));
            c.pieces.add(mob);
        } else {
            const mob = new THREE.Group();
            const flame = new THREE.Mesh(
                new THREE.ConeGeometry(0.2, 0.48, 7),
                new THREE.MeshStandardMaterial({ color: 0xff5722, emissive: 0x8c1d00 }));
            flame.position.y = 0.24;
            flame.castShadow = true;
            const icon = makeLabel('🔥', null, 0.42);
            icon.position.y = 0.65;
            mob.add(flame, icon);
            mob.position.copy(c.pos).add(new THREE.Vector3(0.95, 0.15, 0.0));
            c.pieces.add(mob);
        }
    }

    // Trang bị phế tích Ruin trên bãi trống
    if (cs.ruinItems > 0) {
        const crate = new THREE.Mesh(
            new THREE.BoxGeometry(0.26, 0.22, 0.26),
            new THREE.MeshStandardMaterial({ color: 0xd4af37, metalness: 0.35, roughness: 0.5 }));
        crate.position.copy(c.pos).add(new THREE.Vector3(0, 0.25, -0.95));
        crate.castShadow = true;
        c.pieces.add(crate);
    }

    // Plot token (úp hoặc ngửa) của Tộc Quạ
    if (cs.plots && cs.plots.length > 0) {
        const p = cs.plots[0];
        const plotGroup = new THREE.Group();
        const disc = new THREE.Mesh(
            new THREE.CylinderGeometry(0.24, 0.24, 0.09, 20),
            new THREE.MeshStandardMaterial({ color: p.isRevealed ? 0x8e44ad : 0x3b2354, roughness: 0.5 }));
        disc.position.y = 0.05;
        disc.castShadow = true;
        const plotIcons = { Bomb: '💣', Snare: '🪤', Extortion: '💰', Raid: '⚔' };
        const iconText = p.isRevealed ? (plotIcons[p.type] ?? '!') : '❓';
        const icon = makeLabel(iconText, p.isRevealed ? 0x6b469c : 0x2c1a40, 0.42);
        icon.position.y = 0.42;
        plotGroup.add(disc, icon);
        plotGroup.position.copy(c.pos).add(new THREE.Vector3(0, baseY, -0.56));
        c.pieces.add(plotGroup);
    }
}

function addWarriors(c, count, faction, xOffset, zOffset, baseY) {
    if (!count) return;
    const clearingId = c.mesh?.userData?.clearingId ?? 0;
    const shown = Math.min(count, 4);
    for (let i = 0; i < shown; i++) {
        const m = makeWarrior(faction, i, clearingId);
        const col = i % 2, row = Math.floor(i / 2);
        const spreadX = shown === 1 ? 0 : (col - 0.5) * 0.38;
        const spreadZ = shown <= 2 ? 0 : (row - 0.5) * 0.34;
        m.position.copy(c.pos).add(new THREE.Vector3(
            xOffset + spreadX,
            baseY,
            zOffset + spreadZ
        ));
        c.pieces.add(m);
    }
    if (count > 1) {
        const label = makeLabel(`×${count}`, FACTION_COLORS[faction], 0.5);
        label.position.copy(c.pos).add(new THREE.Vector3(xOffset, baseY + 0.92, zOffset));
        c.pieces.add(label);
    }
}

function makeWarrior(faction, index = 0, clearingId = 0) {
    // 1. Ưu tiên dùng danh sách biến thể meeple gỗ 3D đúc từ ảnh PNG của phe đó
    const variants = ctx.factionTemplates.get(faction);
    if (variants && variants.length > 0) {
        const variantIdx = Math.abs(clearingId * 7 + index * 3) % variants.length;
        const m = variants[variantIdx].clone(true);
        m.rotation.y = ((index % 3) - 1) * 0.14;
        return m;
    }

    // 2. Fallback sang file warrior.glb chung nếu có
    if (ctx.warriorTemplate) {
        const m = ctx.warriorTemplate.clone(true);
        m.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); o.material.color.set(FACTION_COLORS[faction]); } });
        return m;
    }

    // 3. Fallback sang meeple thủ tục mặc định
    const mat = new THREE.MeshStandardMaterial({ color: FACTION_COLORS[faction] ?? 0xcccccc, roughness: 0.6 });
    const g = new THREE.Group();
    const body = new THREE.Mesh(new THREE.LatheGeometry([
        new THREE.Vector2(0, 0), new THREE.Vector2(0.11, 0), new THREE.Vector2(0.1, 0.11),
        new THREE.Vector2(0.065, 0.26), new THREE.Vector2(0, 0.28)], 12), mat);
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.085, 12, 10), mat);
    head.position.y = 0.34;
    g.add(body, head);

    if (faction === 'MarquiseCat') {
        for (const s of [-1, 1]) {
            const ear = new THREE.Mesh(new THREE.ConeGeometry(0.032, 0.075, 6), mat);
            ear.position.set(0.048 * s, 0.43, 0);
            g.add(ear);
        }
    } else if (faction === 'EyrieDynasty') {
        const beak = new THREE.Mesh(new THREE.ConeGeometry(0.028, 0.075, 6),
            new THREE.MeshStandardMaterial({ color: 0xf2c14e }));
        beak.rotation.x = Math.PI / 2;
        beak.position.set(0, 0.34, 0.095);
        g.add(beak);
    } else if (faction === 'UndergroundDuchy') {
        const helm = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.105, 0.045, 12),
            new THREE.MeshStandardMaterial({ color: 0xd4af37, metalness: 0.4 }));
        helm.position.y = 0.41;
        g.add(helm);
    } else if (faction === 'LordOfTheHundreds') {
        for (const s of [-1, 1]) {
            const ear = new THREE.Mesh(new THREE.SphereGeometry(0.04, 8, 8), mat);
            ear.position.set(0.07 * s, 0.41, 0);
            g.add(ear);
        }
    }
    g.traverse(o => { if (o.isMesh) o.castShadow = true; });
    return g;
}

function makeWarlord() {
    const warlordVariants = ctx.factionTemplates.get('Warlord');
    if (warlordVariants && warlordVariants.length > 0) return warlordVariants[0].clone(true);

    const g = makeWarrior('LordOfTheHundreds');
    g.scale.setScalar(1.38);
    const crown = new THREE.Mesh(
        new THREE.ConeGeometry(0.075, 0.12, 5),
        new THREE.MeshStandardMaterial({ color: 0xffd54f, emissive: 0x5c4300, metalness: 0.5 }));
    crown.position.y = 0.48;
    g.add(crown);
    const badge = makeLabel('👑', null, 0.36);
    badge.position.y = 0.72;
    g.add(badge);
    return g;
}

function makeBuilding(b) {
    const customBuilding = ctx.buildingTemplates.get(b.type);
    if (customBuilding) return customBuilding.clone(true);

    const g = new THREE.Group();
    const color = BUILDING_COLORS[b.type] ?? FACTION_COLORS[b.owner];
    const base = new THREE.Mesh(
        new THREE.BoxGeometry(0.4, 0.32, 0.4),
        new THREE.MeshStandardMaterial({ color }));
    base.position.y = 0.16;
    const roofGeo = (b.type === 'Roost' || b.type === 'Stronghold')
        ? new THREE.ConeGeometry(0.33, 0.32, 4)
        : new THREE.CylinderGeometry(0, 0.33, 0.24, 4);
    const roof = new THREE.Mesh(roofGeo, new THREE.MeshStandardMaterial({ color: 0x4e342e }));
    roof.position.y = 0.44;
    roof.rotation.y = Math.PI / 4;
    base.castShadow = roof.castShadow = true;
    g.add(base, roof);
    const icon = makeLabel(BUILDING_ICONS[b.type] ?? '🏠', null, 0.42);
    icon.position.y = 0.84;
    g.add(icon);
    return g;
}

// ----------------------------------------------------------------------------- tiện ích & tải asset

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
    g.font = `bold ${text.length > 2 ? 50 : 68}px system-ui, sans-serif`;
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
            if (o.geometry && !o.geometry.userData?.shared) o.geometry.dispose();
            if (o.material) {
                const mats = Array.isArray(o.material) ? o.material : [o.material];
                for (const m of mats) {
                    if (!m || m.userData?.shared) continue;
                    if (m.map && !m.map.userData?.shared) m.map.dispose();
                    m.dispose();
                }
            }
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

async function assetExists(url) {
    try {
        const res = await fetch(url, { method: 'HEAD' });
        const type = res.headers.get('content-type') || '';
        return res.ok && !type.includes('text/html');
    } catch {
        return false;
    }
}

function disposeTemplateGroup(tpl) {
    tpl.traverse(o => {
        o.geometry?.dispose?.();
        const mats = Array.isArray(o.material) ? o.material : [o.material];
        mats.forEach(m => { m?.map?.dispose?.(); m?.dispose?.(); });
    });
}

async function loadImageMeepleTemplates() {
    const entries = Object.entries(MEEPLE_IMAGE_CONFIG);
    await Promise.all(entries.map(async ([key, cfg]) => {
        const basePath = `models/${cfg.folder}/${cfg.prefix}`;
        const candidateUrls = [`${basePath}.png`];
        for (let i = 1; i <= (cfg.maxVariants ?? 6); i++) {
            candidateUrls.push(`${basePath}_${i}.png`);
        }

        const loaded = (await Promise.all(candidateUrls.map(async url => {
            if (!(await assetExists(url))) return null;
            return await buildExtrudedMeepleFromImage(url, cfg);
        }))).filter(Boolean);

        if (loaded.length > 0 && ctx) {
            ctx.factionTemplates.set(key, loaded);
        }
    }));
}

async function loadBuildingAndTokenTemplates() {
    const loadSingleMap = async (configMap, targetMap) => {
        await Promise.all(Object.entries(configMap).map(async ([key, cfg]) => {
            if (!(await assetExists(cfg.url))) return;
            const tpl = await buildExtrudedMeepleFromImage(cfg.url, cfg);
            if (tpl && ctx) targetMap.set(key, tpl);
        }));
    };
    await Promise.all([
        loadSingleMap(BUILDING_IMAGE_CONFIG, ctx.buildingTemplates),
        loadSingleMap(TOKEN_IMAGE_CONFIG, ctx.tokenTemplates)
    ]);
}

async function tryLoadGlbModels() {
    try {
        const glbUrl = (await assetExists('models/common/warrior.glb'))
            ? 'models/common/warrior.glb'
            : (await assetExists('models/warrior.glb')) ? 'models/warrior.glb' : null;
        if (!glbUrl) return;
        const gltf = await new GLTFLoader().loadAsync(glbUrl);
        const model = gltf.scene;
        const box = new THREE.Box3().setFromObject(model);
        model.scale.setScalar(0.45 / (box.max.y - box.min.y || 1));
        model.traverse(o => { if (o.isMesh) o.castShadow = true; });
        if (ctx) ctx.warriorTemplate = model;
    } catch { /* dùng meeple thủ tục */ }
}
