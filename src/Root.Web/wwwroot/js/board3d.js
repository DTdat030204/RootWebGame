// board3d.js — CHỈ VẼ CẢNH 3D & ĐIỀU KHIỂN CAMERA CHIẾN THUẬT. Tuyệt đối không chứa logic game (mọi luật chơi nằm trong Root.Core C#).
// C# gọi: initBoard(host, map, dotnetRef) → updateState(snapshot) → highlight(selected, targets)
//         → focusClearing(id) / resetCameraOverview() → disposeBoard()
// JS gọi ngược: dotnetRef.invokeMethodAsync('OnClearingClicked', id)  (id = 0 là Hang ngầm The Burrow)

import * as THREE from 'https://esm.sh/three@0.170.0';
import { OrbitControls } from 'https://esm.sh/three@0.170.0/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'https://esm.sh/three@0.170.0/examples/jsm/loaders/GLTFLoader.js';
import { buildExtrudedMeepleFromImage } from './meeple3d.js';

const SCALE = 0.325;           // map 0..100 → world ~ -16.25..16.25 (vừa vặn giữa các bãi đất & đường nối)
const CLEARING_RADIUS = 2.05;
const FLOATING_POPUP_DURATION_MS = 3400; // Thời gian hiển thị của toàn bộ hiệu ứng bay nổi trên bàn cờ (VP, Gỗ, Tuyển quân, Convert) — đơn vị: ms

const WARRIOR_UI_ICONS = {
    MarquiseCat: { url: 'models/cat/ui/icon_warrior.png', fb: '🐱' },
    EyrieDynasty: { url: 'models/bird/ui/icon_warrior.png', fb: '🦅' },
    UndergroundDuchy: { url: 'models/duchy/ui/icon_warrior.png', fb: '🦡' },
    CorvidConspiracy: { url: 'models/corvid/ui/icon_warrior.png', fb: '🐦‍⬛' },
    LordOfTheHundreds: { url: 'models/hundreds/ui/icon_warrior.png', fb: '🐀' },
    LizardCult: { url: 'models/lizard/ui/icon_warrior.png', fb: '🦎' },
    WoodlandAlliance: { url: 'models/alliance/ui/icon_warrior.png', fb: '🦊' },
    KeepersInIron: { url: 'models/keepers/ui/icon_warrior.png', fb: '🦡' }
};

// --- Thông số Camera chiến thuật (phong cách Root Digital: trên cao khi toàn cảnh, hạ thấp góc nhìn khi zoom/focus ô) ---
const CAM_FOV = 42;
const OVERVIEW_ELEVATION_DEG = 56;  // Góc cao bao quát toàn bộ bàn cờ
const FOCUS_ELEVATION_DEG = 37;     // Hạ thấp góc nhìn xuống ~37° khi bấm focus vào Clearing để thấy rõ chiều sâu quân cờ & rừng
const MIN_ELEVATION_DEG = 32;       // Góc thấp nhất khi zoom sát tối đa
const OVERVIEW_TARGET = new THREE.Vector3(-2.00, 0, 2.20);
const OVERVIEW_DISTANCE = 44.5;
const FOCUS_DISTANCE = 22.5;
const MIN_DISTANCE = 13.0;
const MAX_DISTANCE = 48.0;
const _camDir = new THREE.Vector3();

function getCameraOffsetDir(distance, out = _camDir) {
    let elevDeg;
    if (distance >= FOCUS_DISTANCE) {
        const t = THREE.MathUtils.smoothstep(distance, FOCUS_DISTANCE, OVERVIEW_DISTANCE);
        elevDeg = THREE.MathUtils.lerp(FOCUS_ELEVATION_DEG, OVERVIEW_ELEVATION_DEG, t);
    } else {
        const t = THREE.MathUtils.smoothstep(distance, MIN_DISTANCE, FOCUS_DISTANCE);
        elevDeg = THREE.MathUtils.lerp(MIN_ELEVATION_DEG, FOCUS_ELEVATION_DEG, t);
    }
    const rad = THREE.MathUtils.degToRad(elevDeg);
    return out.set(0, Math.sin(rad), Math.cos(rad));
}

// Giới hạn vùng kéo Pan trên mặt phẳng bàn cờ (bao trọn cả 12 Clearing + Hang ngầm The Burrow)
const PAN_BOUNDS = {
    minX: -21.8,
    maxX: 15.6,
    minZ: -14.5,
    maxZ: 14.3
};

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
    LizardCult: 0x7cb368,
    WoodlandAlliance: 0x3e8e41,
    KeepersInIron: 0x788291
};

// Bảng màu vòng tròn sơn đặc trưng dưới chân công trình & token của từng tộc (viền mực đen + vòng sơn màu tộc + lòng tối)
const FACTION_RING_PALETTE = {
    MarquiseCat:       { ring: 0xf0822b, emissive: 0x5c2704 },
    EyrieDynasty:      { ring: 0x3d78d8, emissive: 0x102854 },
    UndergroundDuchy:  { ring: 0xc99260, emissive: 0x452b15 },
    LordOfTheHundreds: { ring: 0xe33b44, emissive: 0x570c12 },
    CorvidConspiracy:  { ring: 0xa260e3, emissive: 0x3b1866 },
    LizardCult:        { ring: 0x8ad046, emissive: 0x26440c },
    WoodlandAlliance:  { ring: 0x49a84d, emissive: 0x133b16 },
    KeepersInIron:     { ring: 0x8d99aa, emissive: 0x272d36 }
};

const BUILDING_COLORS = {
    Sawmill: 0xb5651d,
    Workshop: 0xd98c3a,
    Recruiter: 0xf2a65a,
    Roost: 0x3566b0,
    Citadel: 0x8d5b3c,
    Market: 0xc9965b,
    Stronghold: 0xb82535,
    Garden: 0x6ba85a,
    Base: 0x2e7d32,
    Waystation: 0x607d8b
};

const BUILDING_ICONS = {
    Sawmill: '🪚',
    Workshop: '🔨',
    Recruiter: '⛺',
    Roost: '🪺',
    Citadel: '🏰',
    Market: '🏪',
    Stronghold: '🏯',
    Garden: '🌿',
    Base: '✊',
    Waystation: '⛺'
};

// Cấu hình thư mục & tiền tố ảnh meeple 2D theo từng phe trong wwwroot/models/<folder>/.
// Chỉnh giá trị `height` bên dưới để tăng/giảm kích thước meeple các quân trên bàn cờ 3D.
const MEEPLE_IMAGE_CONFIG = {
    MarquiseCat: { folder: 'cat', prefix: 'Cat_meeple', maxVariants: 6, height: 0.54, sideColor: 0xb0622f },
    EyrieDynasty: { folder: 'bird', prefix: 'Eyrie_meeple', maxVariants: 6, height: 0.55, sideColor: 0x1e3f78 },
    UndergroundDuchy: { folder: 'duchy', prefix: 'Duchy_meeple', maxVariants: 6, height: 0.53, sideColor: 0xb8956c },
    LordOfTheHundreds: { folder: 'hundreds', prefix: 'Hundreds_meeple', maxVariants: 6, height: 0.53, sideColor: 0x9e1f24 },
    Warlord: { folder: 'hundreds', prefix: 'Warlord_meeple', maxVariants: 3, height: 0.72, sideColor: 0x9e1f24 },
    CorvidConspiracy: { folder: 'corvid', prefix: 'Corvid_meeple', maxVariants: 6, height: 0.52, sideColor: 0x563680 },
    LizardCult: { folder: 'lizard', prefix: 'Lizard_meeple', maxVariants: 6, height: 0.52, sideColor: 0x82b078 },
    WoodlandAlliance: { folder: 'alliance', prefix: 'Alliance_meeple', maxVariants: 6, height: 0.50, sideColor: 0x2e7d32 },
    KeepersInIron: { folder: 'keepers', prefix: 'Keepers_meeple', maxVariants: 6, height: 0.56, sideColor: 0x5c6675 }
};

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

// Link ảnh icon chất bài trên bản đồ & icon tàn tích (wwwroot/models/common/ui/)
const MAP_UI_URLS = {
    Fox: 'models/common/ui/suit_fox.png',
    Rabbit: 'models/common/ui/suit_rabbit.png',
    Mouse: 'models/common/ui/suit_mouse.png',
    Ruin: 'models/common/ui/ruin_icon.png'
};

// Link ảnh lá cờ kiểm soát bãi đất (Rule Banner) rủ xuống dưới biểu tượng chất bài của từng phe:
// Mỗi phe ưu tiên đọc từ thư mục UI riêng của phe đó, hoặc có thể đặt chung vào models/common/ui/rule_flag_<phe>.png
const RULE_BANNER_URLS = {
    MarquiseCat:       ['models/cat/ui/rule_banner.png',      'models/common/ui/rule_flag_cat.png'],
    EyrieDynasty:      ['models/bird/ui/rule_banner.png',     'models/common/ui/rule_flag_bird.png'],
    UndergroundDuchy:  ['models/duchy/ui/rule_banner.png',    'models/common/ui/rule_flag_duchy.png'],
    LordOfTheHundreds: ['models/hundreds/ui/rule_banner.png', 'models/common/ui/rule_flag_hundreds.png'],
    CorvidConspiracy:  ['models/corvid/ui/rule_banner.png',   'models/common/ui/rule_flag_corvid.png'],
    LizardCult:        ['models/lizard/ui/rule_banner.png',   'models/common/ui/rule_flag_lizard.png'],
    WoodlandAlliance:  ['models/alliance/ui/rule_banner.png', 'models/common/ui/rule_flag_alliance.png'],
    KeepersInIron:     ['models/keepers/ui/rule_banner.png',  'models/common/ui/rule_flag_keepers.png']
};

const FACTION_VI_NAMES = {
    MarquiseCat: 'Phe Mèo (Marquise de Cat)',
    EyrieDynasty: 'Phe Chim (Eyrie Dynasties)',
    UndergroundDuchy: 'Chuột Chũi (Underground Duchy)',
    LordOfTheHundreds: 'Chuột Lửa (Lord of the Hundreds)',
    CorvidConspiracy: 'Phe Quạ (Corvid Conspiracy)',
    LizardCult: 'Thằn Lằn (Lizard Cult)',
    WoodlandAlliance: 'Liên Minh (Woodland Alliance)',
    KeepersInIron: 'Lửng Mật (Keepers in Iron)'
};

// Link ảnh 2D Plot token của Tộc Quạ trên bản đồ:
// - Ngửa mặt: plot_bomb.png, plot_extortion.png, plot_raid.png, plot_snare.png
// - Úp mặt dưới góc nhìn Quạ (Hình 2): icon thật của Plot + dấu '?' trắng viền đen
// - Úp mặt dưới góc nhìn phe khác (Hình 5): plot_hidden_feather.png (tự fallback sang plot_back.png / plot-back.png)
const PLOT_2D_URLS = {
    Bomb: ['models/corvid/ui/plot_bomb.png'],
    Extortion: ['models/corvid/ui/plot_extortion.png'],
    Raid: ['models/corvid/ui/plot_raid.png'],
    Snare: ['models/corvid/ui/plot_snare.png'],
    HiddenFeather: [
        'models/corvid/ui/plot_hidden_feather.png',
        'models/corvid/ui/plot_back.png',
        'models/corvid/ui/plot-back.png'
    ]
};

// Cấu hình ánh sáng & khí quyển 3 buổi rõ rệt trên bản đồ 3D:
//   - Birdsong (Bình minh): nắng sớm cam hồng chiếu xiên thấp từ hướng Đông, bóng đổ dài, sương mù sớm & tia nắng bình minh
//   - Daylight (Ban ngày):  nắng thu trong trẻo từ đỉnh đầu, sương tan, bóng đổ ngắn rõ nét
//   - Evening  (Buổi tối):  trời đêm xanh thẫm ánh trăng bạc, 13 đèn lồng thắp sáng ấm áp quanh mọi bãi trống & đom đóm bay lập lòe
const PHASE_ATMOSPHERES = {
    Birdsong: {
        bgColor: 0x5c3e32,
        fogColor: 0x76503d,
        fogNear: 26,
        fogFar: 76,
        hemiSky: 0xffcfb0,
        hemiGround: 0x3d2d3d,
        hemiIntensity: 0.98,
        sunColor: 0xff9e4a,
        sunIntensity: 1.92,
        sunPos: [26, 11.2, -4.5],
        rimColor: 0x9ab6ea,
        rimIntensity: 0.44,
        rimPos: [-18, 15, 11],
        waterColor: 0x7d6d63,
        waterEmissive: 0x2c170d,
        dawnWeight: 1.0,
        nightWeight: 0.0
    },
        Daylight: {
        bgColor: 0x233620,
        fogColor: 0x273d23,
        fogNear: 46,
        fogFar: 100,
        hemiSky: 0xfff3d1,
        hemiGround: 0x2c4024,
        hemiIntensity: 1.05,
        sunColor: 0xfff7e6,
        sunIntensity: 1.70,
        sunPos: [-14, 30, 14],
        rimColor: 0xcfe4ff,
        rimIntensity: 0.20,
        rimPos: [16, 18, -10],
        waterColor: 0x3b8698,
        waterEmissive: 0x0a222b,
        dawnWeight: 0.0,
        nightWeight: 0.0
    },
    Evening: {
        bgColor: 0x0b1322,
        fogColor: 0x0f1a2f,
        fogNear: 28,
        fogFar: 80,
        hemiSky: 0x5274b8,
        hemiGround: 0x101726,
        hemiIntensity: 0.68,
        sunColor: 0x86b2ff,
        sunIntensity: 0.88,
        sunPos: [-20, 23, -14],
        rimColor: 0x5c86d4,
        rimIntensity: 0.34,
        rimPos: [16, 14, 14],
        waterColor: 0x1b324d,
        waterEmissive: 0x091628,
        dawnWeight: 0.0,
        nightWeight: 1.0
    }
};

let ctx = null;

// ----------------------------------------------------------------------------- public API

export async function initBoard(host, map, dotnetRef) {
    disposeBoard();

    const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    host.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    scene.background = new THREE.Color(0x233620);
    scene.fog = new THREE.Fog(0x233620, 44, 96);

    const camera = new THREE.PerspectiveCamera(CAM_FOV, 1, 0.2, 220);
    camera.position.copy(OVERVIEW_TARGET).addScaledVector(getCameraOffsetDir(OVERVIEW_DISTANCE), OVERVIEW_DISTANCE);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.target.copy(OVERVIEW_TARGET);
    controls.enableRotate = false;          // Khoá hoàn toàn xoay tự do
    controls.enablePan = true;
    controls.enableZoom = true;
    controls.screenSpacePanning = false;    // Pan trượt thuần trên mặt phẳng bàn cờ XZ (Y luôn = 0)
    controls.enableDamping = true;
    controls.dampingFactor = 0.09;
    controls.panSpeed = 0.95;
    controls.zoomSpeed = 0.9;
    controls.minDistance = MIN_DISTANCE;
    controls.maxDistance = MAX_DISTANCE;
    controls.mouseButtons = {
        LEFT: THREE.MOUSE.PAN,
        MIDDLE: THREE.MOUSE.DOLLY,
        RIGHT: THREE.MOUSE.PAN
    };
    controls.touches = {
        ONE: THREE.TOUCH.PAN,
        TWO: THREE.TOUCH.DOLLY_PAN
    };

    // Hệ thống ánh sáng động chuyển mượt theo 3 buổi: Birdsong (Bình minh) → Daylight (Ban ngày) → Evening (Buổi tối)
    const hemiLight = new THREE.HemisphereLight(0xfff3d1, 0x2c4024, 1.05);
    scene.add(hemiLight);

    const sun = new THREE.DirectionalLight(0xfff7e6, 1.70);
    sun.position.set(-14, 30, 14);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.bias = -0.0004;
    Object.assign(sun.shadow.camera, { left: -30, right: 28, top: 26, bottom: -26, near: 4, far: 82 });
    scene.add(sun);

    const rimLight = new THREE.DirectionalLight(0xcfe4ff, 0.20);
    rimLight.position.set(16, 18, -10);
    scene.add(rimLight);

    const tunnelLinks = new THREE.Group();
    scene.add(tunnelLinks);

    const popupLayer = document.createElement('div');
    popupLayer.className = 'board-floating-popups';
    host.appendChild(popupLayer);

    ctx = {
        renderer, scene, camera, controls, host, dotnetRef,
        popupLayer,
        activePopups: [],
        moveAnimations: [],
        labelMaterialCache: new Map(),
        lastBoardPhase: null,
        lastTunnelSig: null,
        combatFx: null,
        hemiLight, sun, rimLight,
        waterMaterials: [],
        atmosphere: {
            targetPhase: 'Daylight',
            dawnWeight: 0,
            nightWeight: 0,
            sunbeams: [],
            mistClouds: [],
            dawnMotes: null,
            fireflies: null,
            lanterns: [],
            nightLights: []
        },
        clearings: new Map(),   // id → { mesh, rim, ring, pieces: Group, pos, slots, rulerBadge, isBurrow }
        tunnelLinks,
        pulse: 0, frame: 0,
        lastTime: performance.now(),
        camDistance: OVERVIEW_DISTANCE,
        camAnim: {
            active: false,
            target: OVERVIEW_TARGET.clone(),
            distance: OVERVIEW_DISTANCE
        },
        warriorTemplate: null,
        factionTemplates: new Map(),
        buildingTemplates: new Map(),
        tokenTemplates: new Map(),
        plotImages: new Map(),
        plotSpriteCache: new Map(),
        suitMaterials: new Map(),
        ruleBannerMaterials: new Map(),
        ruinMaterial: null,
        riverFlowTex: null,
        lakeRippleTex: null,
        wildlife: null,
        disposers: []
    };

    // 1. Dựng ngay phần bản đồ cơ bản (nền, sông, đường, bãi đất, cây, đèn) để hiển thị tức thì
    const boardAssets = buildBoard(map);

    // 2. Tải ngầm chim/thỏ/cá và các asset nặng (meeple PNG, công trình, GLB, UI) ở nền, xong sẽ tự cập nhật lại bàn cờ
    const localCtx = ctx;
    const wildlifeTimer = setTimeout(() => {
        if (ctx === localCtx && boardAssets) {
            buildWoodlandWildlife(localCtx.scene, boardAssets.positions, map, boardAssets.riverData, boardAssets.plantedTreeSpots);
        }
    }, 180);
    ctx.disposers.push(() => clearTimeout(wildlifeTimer));

    Promise.all([
        loadImageMeepleTemplates(),
        loadBuildingAndTokenTemplates(),
        loadMapUiTextures(),
        loadPlot2dImages(),
        tryLoadGlbModels()
    ]).then(() => {
        if (ctx === localCtx && localCtx.lastSnapshot) {
            updateState(localCtx.lastSnapshot, true);
        }
    });

    const ro = new ResizeObserver(() => resize());
    ro.observe(host);
    ctx.disposers.push(() => ro.disconnect());
    resize();

    // Tương tác chuột / cảm ứng & phím tắt toàn cảnh
    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    let down = null;

    const cancelAutoCam = () => {
        if (ctx) ctx.camAnim.active = false;
    };

    const onDown = e => {
        down = { x: e.clientX, y: e.clientY, dragging: false };
    };
    const onMove = e => {
        if (down && !down.dragging && Math.hypot(e.clientX - down.x, e.clientY - down.y) > 6) {
            down.dragging = true;
            cancelAutoCam();
        }
        renderer.domElement.style.cursor = down?.dragging
            ? 'grabbing'
            : (pick(e, raycaster, pointer) !== null ? 'pointer' : 'grab');
        scheduleHoverTooltip(e);
    };

    // Tooltip giải thích dùng chung khung giấy da (tooltip_parchment_bg.png) khi rê chuột lâu lên bản đồ 3D
    const hoverTip = document.createElement('div');
    hoverTip.style.cssText = [
        'position:fixed', 'z-index:40', 'pointer-events:none', 'display:none',
        'width:max-content', 'max-width:360px', 'box-sizing:border-box',
        'padding:10px 22px', 'text-align:center',
        'background-image:url("models/common/ui/tooltip_parchment_bg.png")',
        'background-size:100% 100%', 'background-repeat:no-repeat',
        'background-color:transparent', 'color:#24160b',
        'font:700 13px/1.35 system-ui,-apple-system,"Segoe UI",sans-serif',
        'filter:drop-shadow(0 6px 12px rgba(0,0,0,0.48))',
        'white-space:normal', 'overflow-wrap:break-word'
    ].join(';');
    document.body.appendChild(hoverTip);
    let hoverTimer = null;
    let lastHoverText = null;
    const hideHoverTooltip = () => {
        if (hoverTimer) { clearTimeout(hoverTimer); hoverTimer = null; }
        lastHoverText = null;
        hoverTip.style.display = 'none';
    };
    const pickHoverLabel = e => {
        if (!ctx) return null;
        const rect = renderer.domElement.getBoundingClientRect();
        pointer.x = ((e.clientX - rect.left) / rect.width) * 2 - 1;
        pointer.y = -((e.clientY - rect.top) / rect.height) * 2 + 1;
        raycaster.setFromCamera(pointer, camera);
        const targets = [];
        for (const c of ctx.clearings.values()) {
            if (c.pieces) targets.push(c.pieces);
            if (c.ruinTile && c.ruinTile.visible) targets.push(c.ruinTile);
            if (c.suitBadge) targets.push(c.suitBadge);
        }
        const hits = raycaster.intersectObjects(targets, true);
        for (const h of hits) {
            let cur = h.object;
            while (cur) {
                if (cur.userData?.hoverLabel) return cur.userData.hoverLabel;
                cur = cur.parent;
            }
        }
        return null;
    };
    const scheduleHoverTooltip = e => {
        if (down?.dragging) { hideHoverTooltip(); return; }
        const cx = e.clientX, cy = e.clientY;
        const label = pickHoverLabel(e);
        if (!label) { hideHoverTooltip(); return; }
        if (label === lastHoverText && hoverTip.style.display === 'block') {
            hoverTip.style.left = `${Math.min(window.innerWidth - 270, cx + 14)}px`;
            hoverTip.style.top = `${Math.max(10, cy - 34)}px`;
            return;
        }
        if (hoverTimer) clearTimeout(hoverTimer);
        hoverTip.style.display = 'none';
        lastHoverText = label;
        hoverTimer = setTimeout(() => {
            if (!ctx || down?.dragging) return;
            hoverTip.textContent = label;
            hoverTip.style.left = `${Math.min(window.innerWidth - 270, cx + 14)}px`;
            hoverTip.style.top = `${Math.max(10, cy - 34)}px`;
            hoverTip.style.display = 'block';
        }, 260);
    };
    const onUp = e => {
        const wasClick = down && !down.dragging && Math.hypot(e.clientX - down.x, e.clientY - down.y) <= 6;
        down = null;
        if (!wasClick) return;

        const id = pick(e, raycaster, pointer);
        if (id !== null) {
            const dotnet = ctx.dotnetRef;
            // Đợi sự kiện click/tap hoàn tất rồi mới mở modal C# để tránh touchpad click đóng nhầm modal vừa mở
            setTimeout(() => {
                if (ctx && ctx.dotnetRef === dotnet) {
                    dotnet.invokeMethodAsync('OnClearingClicked', id);
                }
            }, 0);
        }
    };
    const onWheel = () => cancelAutoCam();
    const onTouchStart = e => { if (e.touches.length >= 2) cancelAutoCam(); };
    const onKeyDown = e => {
        const tag = document.activeElement?.tagName;
        if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
        if (e.code === 'Space' || e.code === 'Escape') {
            if (e.code === 'Space') e.preventDefault();
            resetCameraOverview();
            if (e.code === 'Escape') ctx.dotnetRef.invokeMethodAsync('OnEscapePressed');
        }
    };

    renderer.domElement.addEventListener('pointerdown', onDown);
    renderer.domElement.addEventListener('pointermove', onMove);
    renderer.domElement.addEventListener('pointerup', onUp);
    renderer.domElement.addEventListener('pointerleave', hideHoverTooltip);
    renderer.domElement.addEventListener('wheel', onWheel, { passive: true });
    renderer.domElement.addEventListener('touchstart', onTouchStart, { passive: true });
    window.addEventListener('keydown', onKeyDown);

    ctx.disposers.push(() => {
        hideHoverTooltip();
        hoverTip.remove();
        renderer.domElement.removeEventListener('pointerdown', onDown);
        renderer.domElement.removeEventListener('pointermove', onMove);
        renderer.domElement.removeEventListener('pointerup', onUp);
        renderer.domElement.removeEventListener('pointerleave', hideHoverTooltip);
        renderer.domElement.removeEventListener('wheel', onWheel);
        renderer.domElement.removeEventListener('touchstart', onTouchStart);
        window.removeEventListener('keydown', onKeyDown);
    });

    const loop = now => {
        ctx.frame = requestAnimationFrame(loop);
        const dt = Math.min(0.08, Math.max(0.001, (now - ctx.lastTime) / 1000));
        ctx.lastTime = now;

        ctx.pulse += dt * 3.0;
        for (const c of ctx.clearings.values()) {
            if (c.ring.visible && c.ring.userData.target) {
                c.ring.material.opacity = c.ring.userData.hasWhiteLineTex
                    ? (0.80 + 0.20 * Math.sin(ctx.pulse * 2))
                    : (0.45 + 0.35 * Math.sin(ctx.pulse * 2));
            }
        }

        updateAtmosphere(dt, now * 0.001);
        updateRiverAndWildlife(dt, now * 0.001);
        updateStrategyCamera(dt);
        updateWorkshopSmoke(now * 0.001);
        updateMobFlames(now * 0.001);
        updateMoveAnimations(now);
        updateCombatEffect(dt, now * 0.001);
        updateFloatingPopups(now);
        renderer.render(scene, camera);
    };
    loop(performance.now());
}

/**
 * Đưa camera lướt mượt (lerp/easing) tới gần ô Clearing đang tương tác và zoom tới cự ly vừa vặn
 * (nhìn rõ quân cờ trên ô nhưng vẫn thấy trọn các bãi kề xung quanh).
 */
export function focusClearing(clearingId) {
    if (!ctx) return;
    const c = ctx.clearings.get(clearingId);
    if (!c) return;

    const currentDist = ctx.camera.position.distanceTo(ctx.controls.target);
    // Nếu người chơi đang ở góc nhìn xa hơn FOCUS_DISTANCE thì phóng mượt vào; nếu đã zoom gần hơn thì giữ mức gần của họ
    const desiredDist = Math.max(MIN_DISTANCE, Math.min(currentDist, FOCUS_DISTANCE));
    const clampedTarget = clampTargetToBoard(c.pos.clone().setY(0), desiredDist);

    ctx.camAnim.target.copy(clampedTarget);
    ctx.camAnim.distance = desiredDist;
    ctx.camAnim.active = true;
}

/**
 * Thu mượt camera về góc nhìn bao quát toàn bộ bản đồ chiến thuật ban đầu.
 */
export function resetCameraOverview() {
    if (!ctx) return;
    ctx.camAnim.target.copy(OVERVIEW_TARGET);
    ctx.camAnim.distance = OVERVIEW_DISTANCE;
    ctx.camAnim.active = true;
}

export function updateState(snapshot, forceRebuild = false) {
    if (!ctx) return;
    ctx.lastSnapshot = snapshot;
    if (snapshot.phase && (forceRebuild || snapshot.phase !== ctx.lastBoardPhase)) {
        ctx.lastBoardPhase = snapshot.phase;
        setBoardPhase(snapshot.phase);
    }

    let anyClearingRebuilt = false;
    const activeMoves = ctx.moveAnimations || [];

    for (const cs of snapshot.clearings) {
        const c = ctx.clearings.get(cs.id);
        if (!c) continue;

        let inFlightSig = '';
        for (let i = 0; i < activeMoves.length; i++) {
            const a = activeMoves[i];
            if (a.toId === cs.id) {
                inFlightSig += `${a.faction}:${a.count || 0}:${a.includeWarlord ? 1 : 0};`;
            }
        }

        const csKey = `${JSON.stringify(cs)}|${snapshot.matchStarted ? 1 : 0}|${inFlightSig}`;
        if (forceRebuild || c.lastPieceKey !== csKey) {
            c.lastPieceKey = csKey;
            c.smokePuffs = [];
            c.mobFlames = [];
            clearGroup(c.pieces);
            placePieces(c, cs);
            anyClearingRebuilt = true;
        }

        if (c.ruinTile) {
            c.ruinTile.visible = snapshot.matchStarted ? (cs.ruinItems > 0) : c.hasRuin;
        }
        if (c.suitBadge?.userData?.ruleBannerPlane) {
            const bannerPlane = c.suitBadge.userData.ruleBannerPlane;
            if (cs.ruler) {
                const mat = getOrCreateRuleBannerMaterial(cs.ruler);
                if (bannerPlane.material !== mat) bannerPlane.material = mat;
                bannerPlane.visible = true;
                bannerPlane.userData.hoverLabel = `Đang làm chủ (Rule): ${FACTION_VI_NAMES[cs.ruler] || cs.ruler}`;
            } else {
                bannerPlane.visible = false;
            }
        }
        if (c.rulerBadge) {
            c.rulerBadge.visible = false;
        }
    }

    if (anyClearingRebuilt || forceRebuild) {
        const allSmoke = [];
        const allFlames = [];
        for (const c of ctx.clearings.values()) {
            if (c.smokePuffs && c.smokePuffs.length > 0) allSmoke.push(...c.smokePuffs);
            if (c.mobFlames && c.mobFlames.length > 0) allFlames.push(...c.mobFlames);
        }
        ctx.smokePuffs = allSmoke;
        ctx.mobFlames = allFlames;
    }
}

export function highlight(selected, targets) {
    if (!ctx) return;
    const set = new Set(targets || []);
    for (const [id, c] of ctx.clearings) {
        const isSel = id === selected, isTarget = set.has(id);
        c.ring.visible = isSel || isTarget;
        c.ring.userData.target = isTarget && !isSel;
        if (c.ring.userData.hasWhiteLineTex) {
            c.ring.material.color.setHex(0xffffff);
            c.ring.material.opacity = isSel ? 1.0 : 0.95;
            c.ring.scale.setScalar(isSel ? 1.03 : 1.0);
        } else {
            c.ring.material.color.set(isSel ? 0xfff176 : 0x7dff8a);
            c.ring.material.opacity = 0.9;
        }
    }
}

export function spawnBoardPopups(popups) {
    if (!ctx || !ctx.popupLayer || !Array.isArray(popups) || popups.length === 0) return;
    const now = performance.now();
    const sawmillCursor = new Map();
    popups.forEach((p, idx) => {
        const c = ctx.clearings.get(p.clearingId);
        if (!c) return;

        let worldPos;
        if (p.onSawmill && c.sawmillPositions && c.sawmillPositions.length > 0) {
            const sIdx = sawmillCursor.get(p.clearingId) || 0;
            sawmillCursor.set(p.clearingId, sIdx + 1);
            const basePos = c.sawmillPositions[sIdx % c.sawmillPositions.length];
            worldPos = basePos.clone().add(new THREE.Vector3(0, 0.95, 0));
        } else if (p.onSawmill && c.lastSawmillPos) {
            worldPos = c.lastSawmillPos.clone().add(new THREE.Vector3(0, 0.95, 0));
        } else {
            worldPos = c.pos.clone().add(new THREE.Vector3(0, 1.15, 0));
        }

        const el = document.createElement('div');
        el.className = 'bfp-item';

        if (p.kind === 'WoodProduced') {
            el.innerHTML = `
                <div class="bfp-wood">
                    <div class="bfp-wood-ico">
                        <span class="bfp-wood-fb">🪵</span>
                        <img src="models/cat/ui/icon_wood.png" alt=""
                             onload="this.previousElementSibling.style.display='none'"
                             onerror="this.style.display='none'" />
                    </div>
                    <span class="bfp-wood-num">+${p.amount}</span>
                </div>`;
        } else if (p.kind === 'LizardConvert' || p.kind === 'WarriorsRecruited') {
            const wInfo = WARRIOR_UI_ICONS[p.faction] || { url: 'models/lizard/ui/icon_warrior.png', fb: '🐾' };
            el.innerHTML = `
                <div class="bfp-convert">
                    <div class="bfp-convert-ico">
                        <span class="bfp-wood-fb">${wInfo.fb}</span>
                        <img src="${wInfo.url}" alt=""
                             onload="this.previousElementSibling.style.display='none'"
                             onerror="this.style.display='none'" />
                    </div>
                    <span class="bfp-convert-num">+${p.amount}</span>
                </div>`;
        } else {
            const hasCachedLaurel = document.documentElement.classList.contains('has-laurel-vp-art');
            el.innerHTML = `
                <div class="bfp-vp faction-${p.faction}">
                    <div class="bfp-vp-badge">
                        ${hasCachedLaurel ? '' : '<img class="bfp-vp-laurel" src="models/common/ui/laurel_vp.png" alt="" onerror="this.style.display=\'none\'" />'}
                        <div class="bfp-vp-fill"></div>
                        <span class="bfp-vp-num">+${p.amount}</span>
                    </div>
                </div>`;
        }

        el.style.opacity = '0';
        ctx.popupLayer.appendChild(el);
        ctx.activePopups.push({
            el,
            worldPos,
            startTime: now + idx * 140,
            durationMs: FLOATING_POPUP_DURATION_MS,
            offsetX: (idx % 3 - 1) * 10
        });
    });
}

function updateFloatingPopups(now) {
    if (!ctx || !ctx.activePopups || ctx.activePopups.length === 0) return;
    ctx.camera.updateMatrixWorld();
    const w = ctx.renderer.domElement.clientWidth || ctx.host.clientWidth || 1;
    const h = ctx.renderer.domElement.clientHeight || ctx.host.clientHeight || 1;
    const proj = new THREE.Vector3();

    for (let i = ctx.activePopups.length - 1; i >= 0; i--) {
        const item = ctx.activePopups[i];
        const elapsed = now - item.startTime;
        if (elapsed < 0) continue;
        if (elapsed >= item.durationMs) {
            item.el.remove();
            ctx.activePopups.splice(i, 1);
            continue;
        }

        const t = elapsed / item.durationMs;
        proj.copy(item.worldPos).project(ctx.camera);
        if (proj.z > 1) {
            item.el.style.opacity = '0';
            continue;
        }
        const sx = (proj.x * 0.5 + 0.5) * w + item.offsetX;
        const sy = (-proj.y * 0.5 + 0.5) * h;
        const rise = t * 44;
        const alpha = t < 0.14 ? t / 0.14 : (t > 0.72 ? (1 - t) / 0.28 : 1);
        const scale = t < 0.14 ? (0.78 + 0.30 * (t / 0.14)) : (t < 0.25 ? (1.08 - 0.08 * ((t - 0.14) / 0.11)) : 1);

        item.el.style.left = `${sx.toFixed(1)}px`;
        item.el.style.top = `${(sy - rise).toFixed(1)}px`;
        item.el.style.opacity = `${Math.max(0, Math.min(1, alpha)).toFixed(3)}`;
        item.el.style.transform = `translate(-50%, -50%) scale(${scale.toFixed(3)})`;
    }
}

export function animateMoves(moves) {
    if (!ctx || !Array.isArray(moves) || moves.length === 0) return;
    const now = performance.now();
    for (const mv of moves) {
        const fromC = ctx.clearings.get(mv.fromId);
        const toC = ctx.clearings.get(mv.toId);
        if (!fromC || !toC) continue;

        const shown = Math.min(Math.max(1, mv.count || 1), 4);
        const group = new THREE.Group();
        for (let i = 0; i < shown; i++) {
            const w = (mv.includeWarlord && i === 0) ? makeWarlord() : makeWarrior(mv.faction, i, mv.fromId);
            const col = i % 2;
            const row = Math.floor(i / 2);
            const ox = shown === 1 ? 0 : (col - 0.5) * 0.34;
            const oz = shown <= 2 ? 0 : (row - 0.5) * 0.30;
            w.position.set(ox, 0, oz);
            group.add(w);
        }
        const label = makeLabel(`×${mv.count || 1}`, FACTION_COLORS[mv.faction], 0.5);
        label.position.set(0, 0.92, 0);
        group.add(label);

        group.position.copy(fromC.pos).setY(0.05);
        ctx.scene.add(group);
        ctx.moveAnimations.push({
            group,
            faction: mv.faction,
            fromId: mv.fromId,
            toId: mv.toId,
            count: mv.count || 1,
            includeWarlord: !!mv.includeWarlord,
            fromPos: fromC.pos.clone(),
            toPos: toC.pos.clone(),
            startTime: now,
            durationMs: 2000
        });
    }
}

function updateMoveAnimations(now) {
    if (!ctx || !ctx.moveAnimations || ctx.moveAnimations.length === 0) return;
    let arrivedAny = false;
    for (let i = ctx.moveAnimations.length - 1; i >= 0; i--) {
        const anim = ctx.moveAnimations[i];
        const t = Math.min(1, (now - anim.startTime) / anim.durationMs);
        if (t >= 1) {
            ctx.scene.remove(anim.group);
            ctx.moveAnimations.splice(i, 1);
            arrivedAny = true;
            continue;
        }
        const ease = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
        anim.group.position.lerpVectors(anim.fromPos, anim.toPos, ease);
        anim.group.position.y = 0.05 + Math.abs(Math.sin(t * Math.PI * 3)) * 0.28;
    }
    if (arrivedAny && ctx.lastSnapshot) {
        updateState(ctx.lastSnapshot);
    }
}

export function setCombatClearing(clearingId) {
    if (!ctx) return;
    if (clearingId == null) {
        if (ctx.combatFx) {
            ctx.scene.remove(ctx.combatFx.group);
            ctx.combatFx = null;
        }
        return;
    }
    if (ctx.combatFx && ctx.combatFx.clearingId === clearingId) return;
    if (ctx.combatFx) {
        ctx.scene.remove(ctx.combatFx.group);
        ctx.combatFx = null;
    }
    const c = ctx.clearings.get(clearingId);
    if (!c) return;

    const group = new THREE.Group();
    group.position.copy(c.pos).setY(0.04);

    const puffs = [];
    const puffMat = new THREE.MeshStandardMaterial({
        color: 0xe6d5b8,
        roughness: 0.95,
        transparent: true,
        opacity: 0.82,
        flatShading: true
    });
    const puffGeo = new THREE.DodecahedronGeometry(0.42, 0);
    for (let i = 0; i < 10; i++) {
        const m = new THREE.Mesh(puffGeo, puffMat.clone());
        const angle = (i / 10) * Math.PI * 2;
        const rad = 0.45 + (i % 3) * 0.32;
        m.position.set(Math.cos(angle) * rad, 0.34 + (i % 2) * 0.22, Math.sin(angle) * rad);
        m.userData = { angle, rad, speed: 2.4 + (i % 3) * 0.6, phase: i * 0.63 };
        group.add(m);
        puffs.push(m);
    }

    const stars = [];
    const starGeo = new THREE.OctahedronGeometry(0.14, 0);
    const starColors = [0xffd54f, 0xfff59d, 0xffab40];
    for (let s = 0; s < 8; s++) {
        const sMat = new THREE.MeshStandardMaterial({
            color: starColors[s % starColors.length],
            emissive: 0xffa000,
            emissiveIntensity: 0.65,
            roughness: 0.35,
            transparent: true,
            opacity: 0.95,
            flatShading: true
        });
        const star = new THREE.Mesh(starGeo, sMat);
        const angle = (s / 8) * Math.PI * 2;
        star.userData = { angle, phase: s * 0.125 };
        group.add(star);
        stars.push(star);
    }

    ctx.scene.add(group);
    ctx.combatFx = { clearingId, group, puffs, stars };
}

function updateCombatEffect(dt, t) {
    if (!ctx || !ctx.combatFx) return;
    const fx = ctx.combatFx;
    for (const p of fx.puffs) {
        const d = p.userData;
        const a = d.angle + t * d.speed;
        const r = d.rad + Math.sin(t * 4.5 + d.phase) * 0.18;
        p.position.x = Math.cos(a) * r;
        p.position.z = Math.sin(a) * r;
        p.position.y = 0.34 + Math.abs(Math.sin(t * 3.8 + d.phase)) * 0.34;
        p.rotation.y += dt * 2.5;
        p.scale.setScalar(0.85 + Math.sin(t * 5 + d.phase) * 0.28);
    }
    for (const st of fx.stars) {
        const d = st.userData;
        const cycle = (t * 1.15 + d.phase) % 1;
        const r = 0.25 + cycle * 1.35;
        st.position.x = Math.cos(d.angle + t * 0.8) * r;
        st.position.z = Math.sin(d.angle + t * 0.8) * r;
        st.position.y = 0.35 + Math.sin(cycle * Math.PI) * 1.10;
        st.rotation.y += dt * 6;
        st.rotation.x += dt * 4;
        st.scale.setScalar(0.65 + Math.sin(cycle * Math.PI) * 0.65);
        st.material.opacity = 1 - cycle * 0.85;
    }
}

export function disposeBoard() {
    if (!ctx) return;
    cancelAnimationFrame(ctx.frame);
    ctx.popupLayer?.remove?.();
    ctx.activePopups = [];
    if (ctx.combatFx) {
        ctx.scene.remove(ctx.combatFx.group);
        ctx.combatFx = null;
    }
    ctx.moveAnimations = [];
    ctx.disposers.forEach(d => d());
    ctx.controls.dispose();
    for (const variants of ctx.factionTemplates.values()) {
        for (const tpl of variants) disposeTemplateGroup(tpl);
    }
    for (const tpl of ctx.buildingTemplates.values()) disposeTemplateGroup(tpl);
    for (const tpl of ctx.tokenTemplates.values()) disposeTemplateGroup(tpl);
    if (ctx.labelMaterialCache) {
        for (const mat of ctx.labelMaterialCache.values()) {
            mat?.map?.dispose?.();
            mat?.dispose?.();
        }
        ctx.labelMaterialCache.clear();
    }
    ctx.factionTemplates.clear();
    ctx.buildingTemplates.clear();
    ctx.tokenTemplates.clear();
    ctx.suitMaterials.clear();
    if (ctx.ruleBannerMaterials) {
        for (const mat of ctx.ruleBannerMaterials.values()) {
            mat?.map?.dispose?.();
            mat?.dispose?.();
        }
        ctx.ruleBannerMaterials.clear();
    }
    ctx.ruinMaterial = null;
    ctx.riverFlowTex?.dispose?.();
    ctx.riverFlowTex = null;
    ctx.whiteLineTex?.dispose?.();
    ctx.whiteLineTex = null;
    ctx.wildlife = null;
    ctx.scene.traverse(o => {
        o.geometry?.dispose?.();
        const mats = Array.isArray(o.material) ? o.material : [o.material];
        mats.forEach(m => { m?.map?.dispose?.(); m?.dispose?.(); });
    });
    ctx.renderer.dispose();
    ctx.renderer.domElement.remove();
    ctx = null;
}

// ----------------------------------------------------------------------------- điều khiển & khoá vùng Camera

function clampTargetToBoard(target, distance) {
    // Khi thu ra xa dần về MAX_DISTANCE, thu hẹp biên độ pan một chút để không bao giờ kéo lệch hẳn bản đồ
    const zoomOutRatio = THREE.MathUtils.clamp((distance - FOCUS_DISTANCE) / (MAX_DISTANCE - FOCUS_DISTANCE), 0, 1);
    const shrinkX = zoomOutRatio * 3.2;
    const shrinkZ = zoomOutRatio * 2.6;

    target.x = THREE.MathUtils.clamp(target.x, PAN_BOUNDS.minX + shrinkX, PAN_BOUNDS.maxX - shrinkX);
    target.y = 0;
    target.z = THREE.MathUtils.clamp(target.z, PAN_BOUNDS.minZ + shrinkZ, PAN_BOUNDS.maxZ - shrinkZ);
    return target;
}

function updateStrategyCamera(dt) {
    const { camera, controls, camAnim } = ctx;

    if (camAnim.active) {
        // Nội suy mũ mượt độc lập tốc độ khung hình: vừa lướt tới ô, vừa zoom gần và hạ thấp góc nhìn xuống
        const alpha = 1 - Math.exp(-7.5 * dt);
        const curDist = THREE.MathUtils.clamp(camera.position.distanceTo(controls.target), MIN_DISTANCE, MAX_DISTANCE);
        const nextDist = THREE.MathUtils.lerp(curDist, camAnim.distance, alpha);

        controls.target.lerp(camAnim.target, alpha);
        clampTargetToBoard(controls.target, nextDist);
        camera.position.copy(controls.target).addScaledVector(getCameraOffsetDir(nextDist), nextDist);

        if (controls.target.distanceTo(camAnim.target) < 0.02 && Math.abs(nextDist - camAnim.distance) < 0.03) {
            controls.target.copy(camAnim.target);
            camera.position.copy(controls.target).addScaledVector(getCameraOffsetDir(camAnim.distance), camAnim.distance);
            camAnim.active = false;
        }
        camera.lookAt(controls.target);
        return;
    }

    // Cho OrbitControls xử lý quán tính kéo Pan & lăn chuột Zoom
    controls.update();

    // Khoá hướng xoay ngang, tự động hạ/nâng góc nghiêng theo cự ly Zoom và kẹp vùng Pan trong khu rừng
    const dist = THREE.MathUtils.clamp(camera.position.distanceTo(controls.target), MIN_DISTANCE, MAX_DISTANCE);
    clampTargetToBoard(controls.target, dist);
    camera.position.copy(controls.target).addScaledVector(getCameraOffsetDir(dist), dist);
    camera.lookAt(controls.target);
}

// ----------------------------------------------------------------------------- dựng bàn cờ & môi trường rừng bao quanh

function toWorld(x, y) { return new THREE.Vector3((x - 50) * SCALE, 0, (y - 50) * SCALE); }

function buildBoard(map) {
    const { scene } = ctx;

    // 1. Nền rừng mở rộng bao la (che kín 100% khung hình cả khi toàn cảnh lẫn khi hạ thấp góc nhìn focus)
    const outerTerrain = new THREE.Mesh(
        new THREE.PlaneGeometry(260, 240),
        new THREE.MeshStandardMaterial({ color: 0x314f26, roughness: 1.0 }));
    outerTerrain.rotation.x = -Math.PI / 2;
    outerTerrain.position.set(-2.5, -0.10, -24);
    outerTerrain.receiveShadow = true;
    scene.add(outerTerrain);

    // 2. Thảm cỏ trung tâm của khu rừng chơi chính (ôm trọn cả 12 Clearing lẫn The Burrow, bo tròn mềm mại, không có cạnh bàn cắt cụt)
    const gladeShape = makeRoundedRectShape(47.0, 38.5, 6.5);
    const innerGlade = new THREE.Mesh(
        new THREE.ShapeGeometry(gladeShape, 24),
        new THREE.MeshStandardMaterial({ color: 0x58853c, roughness: 0.98 }));
    innerGlade.rotation.x = -Math.PI / 2;
    innerGlade.position.set(-2.6, -0.04, 0);
    innerGlade.receiveShadow = true;
    scene.add(innerGlade);

    // Vùng thảm rêu chuyển màu mềm giữa bản đồ chính và rừng sâu xung quanh
    const midMeadowShape = makeRoundedRectShape(65.0, 54.0, 11.5);
    const midMeadow = new THREE.Mesh(
        new THREE.ShapeGeometry(midMeadowShape, 24),
        new THREE.MeshStandardMaterial({ color: 0x436a2f, roughness: 1.0 }));
    midMeadow.rotation.x = -Math.PI / 2;
    midMeadow.position.set(-2.6, -0.07, -1);
    midMeadow.receiveShadow = true;
    scene.add(midMeadow);

    const positions = new Map(map.clearings.map(c => [c.id, toWorld(c.x, c.y)]));

    // 3. Dòng sông uốn lượn chảy xuyên qua giữa bản đồ (cắt ngang qua các con đường) + hiệu ứng nước chảy & hồ nước Tây-Nam
    const riverData = buildRiverAndLake(scene);
    const riverPoints = riverData.samples;

    // 4. Đường mòn đất kèm rải sỏi nhỏ dọc giữa/hai bên đường & các cây cầu gỗ vòm bắc qua sông
    buildRoadsWithPebblesAndBridges(scene, positions, map, riverPoints);

    // Tạo vật liệu fallback sẵn sàng cho icon chất bài (Cáo/Thỏ/Chuột) & ô Tàn tích (Ruin)
    ensureMapUiMaterials();

    // 5. Các bãi đất trống hòa mượt vào địa hình rừng (không viền cứng, nối liền mạch với đường mòn như Hình 2) + node Hang ngầm (The Burrow)
    const slotPatchTex = makeOrganicSlotTexture();
    const slotPatchMat = new THREE.MeshStandardMaterial({
        map: slotPatchTex,
        transparent: true,
        roughness: 0.94,
        depthWrite: false,
        polygonOffset: true,
        polygonOffsetFactor: -2
    });

    for (const c of map.clearings) {
        const pos = positions.get(c.id);
        const radius = c.isBurrow ? CLEARING_RADIUS * 1.15 : CLEARING_RADIUS;

        let disc;
        let rim = null;

        if (c.isBurrow) {
            // Hang ngầm The Burrow (Hình mẫu): Hố đất trũng viền đất đá gồ ghề + 3 cửa hầm sáng đèn ấm ở vách trong
            disc = makeBurrowPitMesh(radius, c.id);
            disc.position.copy(pos).setY(0.0);
            scene.add(disc);
        } else {
            // Bãi đất tự nhiên hòa trực tiếp xuống thảm cỏ & đường mòn (xóa bỏ hoàn toàn khối trụ nổi, viền màu Torus & vòng nét đứt)
            const roadDirs = (c.connections || [])
                .filter(nid => positions.has(nid))
                .map(nid => {
                    const np = positions.get(nid);
                    return Math.atan2(np.z - pos.z, np.x - pos.x);
                });
            const clearingTex = makeOrganicClearingTexture(c.id, roadDirs);
            const patchSize = radius * 3.55;
            disc = new THREE.Mesh(
                new THREE.PlaneGeometry(patchSize, patchSize),
                new THREE.MeshStandardMaterial({
                    map: clearingTex,
                    transparent: true,
                    roughness: 0.96,
                    depthWrite: false
                }));
            disc.rotation.x = -Math.PI / 2;
            disc.position.copy(pos).setY(0.011 + (c.id % 5) * 0.0004);
            disc.renderOrder = 2;
            disc.receiveShadow = true;
            disc.userData.clearingId = c.id;
            scene.add(disc);
        }

        // Vòng sáng chỉ hiện khi đang chọn ô hoặc gợi ý nước đi hợp lệ (sẽ tự thay bằng models/common/ui/white_line.png khi tải xong)
        const ring = new THREE.Mesh(
            new THREE.RingGeometry(radius + 0.04, radius + 0.30, 48),
            new THREE.MeshBasicMaterial({ color: 0xfff176, transparent: true, opacity: 0.9, side: THREE.DoubleSide, depthWrite: false }));
        ring.rotation.x = -Math.PI / 2;
        ring.position.copy(pos).setY(0.024);
        ring.renderOrder = 5;
        ring.userData.clearingRadius = radius;
        ring.visible = false;
        scene.add(ring);

        // Ô đất sẫm chừa sẵn để xây Building (vết đất tơi + 4 góc khung mờ tự nhiên như Hình 2, renderOrder = 4 để luôn nằm trên nền đất disc!)
        for (let i = 0; i < c.slots; i++) {
            const slotPos = pos.clone().add(slotOffset(i, c.slots));
            const slotGroup = makeBuildingSlotSquare(slotPatchMat, c.id * 13 + i * 7);
            slotGroup.position.set(slotPos.x, 0.019, slotPos.z);
            slotGroup.renderOrder = 4;
            scene.add(slotGroup);
        }

        // Ô Tàn tích (Ruin) đặt ở ô vuông cuối của 4 bãi tàn tích (ẩn đi khi đã bị khám phá/cướp sạch)
        let ruinTile = null;
        if (!c.isBurrow && c.hasRuin && c.slots > 0) {
            const rOffset = slotOffset(c.slots - 1, c.slots);
            ruinTile = makeRuinSquareMesh(c.id);
            ruinTile.position.set(pos.x + rOffset.x, 0.045, pos.z + rOffset.z);
            ruinTile.visible = true;
            scene.add(ruinTile);
        }

        // Icon đại diện chất Cáo / Thỏ / Chuột đặt sát rìa dưới-phải bãi đất giống Hình 2
        let suitBadge = null;
        if (!c.isBurrow) {
            suitBadge = makeSuitDiamondBadge(c.suit, c.id);
            suitBadge.position.copy(pos).add(new THREE.Vector3(radius * 0.78, 0.24, radius * 0.84));
            scene.add(suitBadge);
        }

        // Chỉ giữ nhãn biểu tượng cho Hang ngầm (ẩn hết số thứ tự 1..12 trên các clearing)
        if (c.isBurrow) {
            const label = makeLabel('🕳', SUIT_COLORS[c.suit], 0.44, true);
            label.position.copy(pos).add(new THREE.Vector3(-radius * 0.80, 0.52, -radius * 0.74));
            scene.add(label);
        }

        const rulerBadge = new THREE.Mesh(
            new THREE.CylinderGeometry(0.15, 0.15, 0.05, 16),
            new THREE.MeshStandardMaterial({ color: 0x555555, roughness: 0.7 }));
        rulerBadge.position.copy(pos).add(new THREE.Vector3(radius * 0.78, 0.045, -radius * 0.72));
        rulerBadge.visible = false;
        scene.add(rulerBadge);

        const pieces = new THREE.Group();
        scene.add(pieces);

        // Cột đèn lồng gỗ ven rìa mỗi bãi trống (tự thắp sáng lửa vàng ấm áp vào pha Evening)
        addClearingLantern(scene, pos, radius, c.id, !!c.isBurrow);

        ctx.clearings.set(c.id, {
            mesh: disc, rim, ring, pieces, pos,
            slots: c.slots, rulerBadge, isBurrow: !!c.isBurrow,
            hasRuin: !!c.hasRuin, ruinTile, suitBadge
        });
    }

    // 6. Rừng cây mùa thu/thông + đồi núi thấp bao quanh 4 phía bằng InstancedMesh hiệu năng cao
    buildSurroundingHills();
    const plantedTreeSpots = plantInstancedWoodland(positions, map, riverPoints);

    // 7. Hiệu ứng khí quyển 3 buổi: Sương sớm & tia nắng Bình minh (Birdsong) + Đèn lửa trại & Đom đóm Ban đêm (Evening)
    buildPhaseAtmosphereProps(scene, riverPoints);

    // Trả về dữ liệu để initBoard gọi buildWoodlandWildlife (chim/thỏ/cá) ở nhịp sau cho nhẹ lúc mới vào map
    return { positions, riverData, plantedTreeSpots };
}

function makeRiverFlowTexture() {
    const W = 256, H = 512;
    const canvas = document.createElement('canvas');
    canvas.width = W;
    canvas.height = H;
    const g = canvas.getContext('2d');
    g.clearRect(0, 0, W, H);

    // Hai dải bọt sóng mảnh sát bờ sông (u gần 0 và u gần 1)
    for (const bx of [18, W - 18]) {
        const bankGrad = g.createLinearGradient(bx - 16, 0, bx + 16, 0);
        bankGrad.addColorStop(0, 'rgba(255, 255, 255, 0)');
        bankGrad.addColorStop(0.5, 'rgba(225, 248, 255, 0.52)');
        bankGrad.addColorStop(1, 'rgba(255, 255, 255, 0)');
        g.fillStyle = bankGrad;
        g.fillRect(bx - 16, 0, 32, H);
    }

    // Các vệt gợn nước & bọt trắng lặp tuần hoàn dọc theo chiều chảy V (seamless tại 0 và H)
    let seed = 8191;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < 64; i++) {
        const cx = 26 + rand() * (W - 52);
        const cy = rand() * H;
        const len = 34 + rand() * 76;
        const thick = 2.2 + rand() * 3.8;
        const alpha = 0.20 + rand() * 0.34;
        const wobble = (rand() - 0.5) * 10;

        for (const offsetY of [-H, 0, H]) {
            const y0 = cy + offsetY;
            const grad = g.createLinearGradient(cx, y0 - len * 0.5, cx, y0 + len * 0.5);
            grad.addColorStop(0, 'rgba(255, 255, 255, 0)');
            grad.addColorStop(0.35, `rgba(218, 248, 255, ${alpha})`);
            grad.addColorStop(0.65, `rgba(255, 255, 255, ${alpha * 1.15})`);
            grad.addColorStop(1, 'rgba(255, 255, 255, 0)');

            g.strokeStyle = grad;
            g.lineWidth = thick;
            g.lineCap = 'round';
            g.beginPath();
            g.moveTo(cx, y0 - len * 0.5);
            g.quadraticCurveTo(cx + wobble, y0, cx - wobble * 0.4, y0 + len * 0.5);
            g.stroke();
        }
    }

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.wrapS = THREE.ClampToEdgeWrapping;
    tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(1, 1);
    return tex;
}

function buildRiverAndLake(scene) {
    // Tọa độ dòng sông uốn lượn chảy XUYÊN QUA GIỮA BẢN ĐỒ từ Đông-Bắc xuống Tây-Nam:
    // Cắt ngang rõ ràng qua 5 con đường (4↔5, 4↔11, 9↔12, 8↔9, 3↔9) và uốn lượn giữa các bãi 11-12-9-8-3-7 trước khi đổ ra hồ!
    const ctrl = [
        [75, -14],
        [72, 4],
        [70, 16],   // cắt ngang đường 4 ↔ 5
        [63, 25],   // cắt ngang đường 4 ↔ 11
        [52, 34],   // uốn qua thung lũng giữa bãi 11 và bãi 12
        [49, 47],   // cắt ngang đường 9 ↔ 12
        [46, 61],   // cắt ngang đường 8 ↔ 9
        [33, 68],   // uốn lượn qua khoảng rừng giữa bãi 9, 8 và 7
        [22, 69],   // cắt ngang đường 3 ↔ 9
        [10, 69],   // chảy về phía Bắc bãi 3
        [-3, 78],   // đổ vào hồ nước Tây-Nam
        [-12, 88]
    ].map(([x, y]) => toWorld(x, y));

    const curve = new THREE.CatmullRomCurve3(ctrl);
    const samples = curve.getPoints(160);

    const buildRibbon = (pts, halfWidth, y, mat, uvTileLen = 3.2) => {
        const positions = [];
        const uvs = [];
        const indices = [];
        let distAcc = 0;
        for (let i = 0; i < pts.length; i++) {
            const p = pts[i];
            if (i > 0) distAcc += p.distanceTo(pts[i - 1]);
            const tangent = i < pts.length - 1
                ? new THREE.Vector3().subVectors(pts[i + 1], p).normalize()
                : new THREE.Vector3().subVectors(p, pts[i - 1]).normalize();
            const normal = new THREE.Vector3(-tangent.z, 0, tangent.x);
            const wobble = i === 0 || i === pts.length - 1 ? 1.0 : (0.90 + 0.18 * Math.sin(i * 0.34));
            const l = p.clone().addScaledVector(normal, halfWidth * wobble);
            const r = p.clone().addScaledVector(normal, -halfWidth * wobble);
            positions.push(l.x, y, l.z, r.x, y, r.z);
            const v = distAcc / uvTileLen;
            uvs.push(0, v, 1, v);
            if (i < pts.length - 1) {
                const a = i * 2, b = i * 2 + 1, c = i * 2 + 2, d = i * 2 + 3;
                // Đảo thứ tự đỉnh (a, c, b) và (b, c, d) để vector pháp tuyến hướng thẳng lên trời (+Y),
                // không bị WebGL backface-culling ẩn mất mặt sông!
                indices.push(a, c, b, b, c, d);
            }
        }
        const geo = new THREE.BufferGeometry();
        geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
        geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
        geo.setIndex(indices);
        geo.computeVertexNormals();
        const mesh = new THREE.Mesh(geo, mat);
        mesh.receiveShadow = true;
        scene.add(mesh);
        return mesh;
    };

    const riverWaterMat = new THREE.MeshStandardMaterial({
        color: 0x3b8698,
        emissive: 0x0a222b,
        roughness: 0.24,
        metalness: 0.18,
        side: THREE.DoubleSide
    });
    const lakeWaterMat = new THREE.MeshStandardMaterial({
        color: 0x3b8698,
        emissive: 0x0a222b,
        roughness: 0.26,
        metalness: 0.18,
        side: THREE.DoubleSide
    });
    ctx.waterMaterials.push(riverWaterMat, lakeWaterMat);

    // Lòng bờ cát/đất ẩm hai bên bờ + mặt nước sông trong xanh + lớp sóng bọt chảy động trên mặt sông
    const bankSandMat = new THREE.MeshStandardMaterial({
        color: 0x867252,
        roughness: 0.96,
        side: THREE.DoubleSide
    });
    buildRibbon(samples, 0.78, -0.024, bankSandMat);
    buildRibbon(samples, 0.56, 0.002, riverWaterMat);

    const flowTex = makeRiverFlowTexture();
    ctx.riverFlowTex = flowTex;
    const flowMat = new THREE.MeshBasicMaterial({
        map: flowTex,
        color: 0xe8fbff,
        transparent: true,
        opacity: 0.62,
        depthWrite: false,
        side: THREE.DoubleSide
    });
    buildRibbon(samples, 0.52, 0.009, flowMat, 3.0);

    // Đá cuội rải tự nhiên dọc hai bên bờ sông (dừng trước cửa hồ để không có đá nổi trên mặt hồ)
    let rSeed = 6153;
    const rRand = () => (rSeed = (rSeed * 16807) % 2147483647) / 2147483647;
    const bankRockGeo = new THREE.DodecahedronGeometry(1, 0);
    const bankRockMat = new THREE.MeshStandardMaterial({ color: 0x7d7a72, roughness: 0.88, flatShading: true });
    const bankRocks = [];
    const dummy = new THREE.Object3D();
    const lakePos = toWorld(-9.5, 90);
    for (let i = 6; i < samples.length - 14; i += 3) {
        if (rRand() > 0.58) continue;
        const p = samples[i];
        const tng = new THREE.Vector3().subVectors(samples[i + 1], samples[i - 1]).normalize();
        const nrm = new THREE.Vector3(-tng.z, 0, tng.x);
        const sideSign = rRand() < 0.5 ? -1 : 1;
        const offset = (0.58 + rRand() * 0.22) * sideSign;
        const rp = p.clone().addScaledVector(nrm, offset);
        const rdx = (rp.x - lakePos.x) / 5.75;
        const rdz = (rp.z - lakePos.z) / 4.45;
        if (rdx * rdx + rdz * rdz < 1.0) continue;
        const sx = 0.09 + rRand() * 0.11;
        const sy = 0.05 + rRand() * 0.07;
        const sz = 0.08 + rRand() * 0.11;
        dummy.position.set(rp.x, sy * 0.45 - 0.01, rp.z);
        dummy.rotation.set(rRand() * 0.3, rRand() * Math.PI * 2, rRand() * 0.3);
        dummy.scale.set(sx, sy, sz);
        dummy.updateMatrix();
        bankRocks.push(dummy.matrix.clone());
    }
    if (bankRocks.length > 0) {
        const rockInst = new THREE.InstancedMesh(bankRockGeo, bankRockMat, bankRocks.length);
        bankRocks.forEach((m, idx) => rockInst.setMatrixAt(idx, m));
        rockInst.castShadow = true;
        rockInst.receiveShadow = true;
        scene.add(rockInst);
    }

    // Hồ nước ở góc Tây-Nam (đặt lùi nhẹ ra ngoài Bãi 3 để Bãi 3 nằm khô ráo sát bờ hồ và không có cây mọc dưới mặt hồ)
    const lakeBank = new THREE.Mesh(
        new THREE.CircleGeometry(4.95, 36),
        bankSandMat);
    lakeBank.rotation.x = -Math.PI / 2;
    lakeBank.position.copy(lakePos).setY(-0.025);
    lakeBank.scale.set(1.18, 0.90, 1);
    lakeBank.receiveShadow = true;
    scene.add(lakeBank);

    const lake = new THREE.Mesh(
        new THREE.CircleGeometry(4.65, 36),
        lakeWaterMat);
    lake.rotation.x = -Math.PI / 2;
    lake.position.copy(lakePos).setY(0.001);
    lake.scale.set(1.18, 0.90, 1);
    lake.receiveShadow = true;
    scene.add(lake);

    const rippleRingMat = new THREE.MeshBasicMaterial({
        color: 0xdff8ff,
        transparent: true,
        opacity: 0.32,
        side: THREE.DoubleSide,
        depthWrite: false
    });
    const mouthPos = samples[Math.min(samples.length - 1, 150)].clone();
    const rippleRings = [];
    for (let k = 0; k < 3; k++) {
        const rMesh = new THREE.Mesh(new THREE.RingGeometry(0.32, 0.39, 28), rippleRingMat.clone());
        rMesh.rotation.x = -Math.PI / 2;
        rMesh.position.set(mouthPos.x, 0.006, mouthPos.z);
        scene.add(rMesh);
        rippleRings.push({ mesh: rMesh, phase: k / 3 });
    }

    return { curve, samples, rippleRings };
}

function makeSoftRoadTexture() {
    const W = 128, H = 256;
    const canvas = document.createElement('canvas');
    canvas.width = W;
    canvas.height = H;
    const g = canvas.getContext('2d');

    // Đường đất mòn ấm áp với hai mép cỏ mờ dần (alpha feather) thay vì khối hộp cạnh sắc
    const grad = g.createLinearGradient(0, 0, W, 0);
    grad.addColorStop(0.00, 'rgba(176, 134, 88, 0.0)');
    grad.addColorStop(0.16, 'rgba(182, 139, 92, 0.58)');
    grad.addColorStop(0.32, 'rgba(208, 165, 114, 0.96)');
    grad.addColorStop(0.50, 'rgba(218, 176, 124, 1.0)');
    grad.addColorStop(0.68, 'rgba(208, 165, 114, 0.96)');
    grad.addColorStop(0.84, 'rgba(182, 139, 92, 0.58)');
    grad.addColorStop(1.00, 'rgba(176, 134, 88, 0.0)');
    g.fillStyle = grad;
    g.fillRect(0, 0, W, H);

    // Chấm hạt cát & vệt mòn nhẹ dọc giữa lối đi
    let s = 5179;
    const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < 140; i++) {
        const x = 22 + rnd() * (W - 44);
        const y = rnd() * H;
        const r = 1.1 + rnd() * 2.4;
        g.fillStyle = rnd() < 0.45
            ? 'rgba(245, 224, 186, 0.38)'
            : 'rgba(146, 106, 66, 0.26)';
        g.beginPath();
        g.arc(x, y, r, 0, Math.PI * 2);
        g.fill();
    }

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.wrapS = THREE.ClampToEdgeWrapping;
    tex.wrapT = THREE.RepeatWrapping;
    return tex;
}

function buildRoadsWithPebblesAndBridges(scene, positions, map, riverPoints) {
    const roadTex = makeSoftRoadTexture();
    const pathMat = new THREE.MeshStandardMaterial({
        map: roadTex,
        transparent: true,
        roughness: 0.96,
        depthWrite: false
    });
    const addFlatRoadStrip = (pStart, pEnd, yLevel = 0.008) => {
        const segLen = pStart.distanceTo(pEnd);
        if (segLen <= 0.15) return;
        const geo = new THREE.PlaneGeometry(0.76, segLen);
        geo.rotateX(-Math.PI / 2);
        const mesh = new THREE.Mesh(geo, pathMat);
        mesh.position.copy(pStart).add(pEnd).multiplyScalar(0.5).setY(yLevel);
        mesh.lookAt(pEnd.x, yLevel, pEnd.z);
        mesh.renderOrder = 1;
        mesh.receiveShadow = true;
        scene.add(mesh);
    };
    const drawn = new Set();

    const pebbleMatrices = [];
    const pebbleColors = [];
    const pebblePalette = [0x9f9483, 0xb5a894, 0x827868, 0xc7ba9f, 0x73695b].map(c => new THREE.Color(c));
    const dummy = new THREE.Object3D();
    let seed = 4242;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    const minDistToRiver = p => {
        let best = Infinity;
        for (const rp of riverPoints) {
            const d = p.distanceTo(rp);
            if (d < best) best = d;
        }
        return best;
    };

    const clearingCenters = map.clearings.filter(c => !c.isBurrow).map(c => positions.get(c.id));

    for (const c of map.clearings) {
        if (c.isBurrow) continue;
        for (const n of c.connections) {
            const key = [Math.min(c.id, n), Math.max(c.id, n)].join('-');
            if (drawn.has(key) || !positions.has(n)) continue;
            drawn.add(key);

            const a = positions.get(c.id), b = positions.get(n);
            const len = a.distanceTo(b);
            const dir = new THREE.Vector3().subVectors(b, a).normalize();
            const side = new THREE.Vector3(-dir.z, 0, dir.x);

            // Tìm điểm con đường cắt gần tâm dòng sông nhất để bắc cầu gỗ (và ngắt dải đất dưới gầm cầu để thấy dòng nước chảy xuyên qua!)
            let bestRiverT = -1;
            let bestRiverDist = Infinity;
            const probeSteps = Math.max(18, Math.floor(len / 0.10));
            for (let s = 1; s < probeSteps; s++) {
                const t = s / probeSteps;
                const p = a.clone().lerp(b, t);
                if (clearingCenters.some(cc => cc && cc.distanceTo(p) < CLEARING_RADIUS + 0.25)) continue;
                const d = minDistToRiver(p);
                if (d < bestRiverDist) {
                    bestRiverDist = d;
                    bestRiverT = t;
                }
            }

            const hasRiverCrossing = bestRiverDist < 0.52 && bestRiverT > 0.08 && bestRiverT < 0.92;
            const bridgeHalfSpanT = Math.min(0.24, 0.56 / Math.max(1.5, len));

            if (hasRiverCrossing) {
                const t1 = Math.max(0.02, bestRiverT - bridgeHalfSpanT);
                const t2 = Math.min(0.98, bestRiverT + bridgeHalfSpanT);
                const p1 = a.clone().lerp(b, t1);
                const p2 = a.clone().lerp(b, t2);

                addFlatRoadStrip(a, p1, 0.008);
                addFlatRoadStrip(p2, b, 0.008);

                const bridgePos = a.clone().lerp(b, bestRiverT);
                const bridge = makeWoodenBridge();
                bridge.position.copy(bridgePos).setY(0.02);
                bridge.lookAt(b.x, bridge.position.y, b.z);
                scene.add(bridge);
            } else {
                addFlatRoadStrip(a, b, 0.008);
            }

            // Rải sỏi dọc con đường (chừa đoạn mặt sông & cầu gỗ)
            const steps = Math.max(6, Math.floor(len / 0.28));
            for (let s = 1; s < steps; s++) {
                const t = s / steps;
                const p = a.clone().lerp(b, t);
                if (clearingCenters.some(cc => cc && cc.distanceTo(p) < CLEARING_RADIUS + 0.16)) continue;
                if (minDistToRiver(p) < 0.74) continue;

                const countHere = rand() < 0.45 ? 2 : 1;
                for (let k = 0; k < countHere; k++) {
                    const lateral = (rand() - 0.5) * 0.36;
                    const along = (rand() - 0.5) * 0.16;
                    const pebblePos = p.clone().addScaledVector(side, lateral).addScaledVector(dir, along);
                    const sx = 0.055 + rand() * 0.075;
                    const sy = 0.032 + rand() * 0.032;
                    const sz = 0.055 + rand() * 0.075;

                    dummy.position.set(pebblePos.x, 0.012 + sy * 0.35, pebblePos.z);
                    dummy.rotation.set(rand() * 0.25, rand() * Math.PI * 2, rand() * 0.25);
                    dummy.scale.set(sx, sy, sz);
                    dummy.updateMatrix();
                    pebbleMatrices.push(dummy.matrix.clone());
                    pebbleColors.push(pebblePalette[Math.floor(rand() * pebblePalette.length)]);
                }
            }
        }
    }

    if (pebbleMatrices.length > 0) {
        const pebbleGeo = new THREE.DodecahedronGeometry(1, 0);
        const pebbleMat = new THREE.MeshStandardMaterial({ roughness: 0.92, flatShading: true });
        const pebbleInst = new THREE.InstancedMesh(pebbleGeo, pebbleMat, pebbleMatrices.length);
        pebbleMatrices.forEach((m, i) => {
            pebbleInst.setMatrixAt(i, m);
            pebbleInst.setColorAt(i, pebbleColors[i]);
        });
        pebbleInst.castShadow = true;
        pebbleInst.receiveShadow = true;
        scene.add(pebbleInst);
    }
}

function makeWoodenBridge() {
    const g = new THREE.Group();
    const plankMat = new THREE.MeshStandardMaterial({ color: 0x7c4e29, roughness: 0.86 });
    const railMat = new THREE.MeshStandardMaterial({ color: 0x523118, roughness: 0.92 });
    const span = 1.48;
    const plankCount = 7;

    // Ván cầu uốn vòm cong nhẹ bắc qua hai bờ sông để thấy rõ dòng nước & cá bơi lướt qua bên dưới
    for (let i = 0; i < plankCount; i++) {
        const u = (i / (plankCount - 1)) * 2 - 1; // -1 .. +1
        const z = u * (span * 0.46);
        const archY = (1 - u * u) * 0.11 + 0.04;
        const plank = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.045, 0.165), plankMat);
        plank.position.set(0, archY, z);
        plank.rotation.x = u * 0.15;
        plank.castShadow = true;
        plank.receiveShadow = true;
        g.add(plank);
    }

    // 4 trụ gỗ đầu cầu + tay vịn hai bên
    for (const sx of [-0.31, 0.31]) {
        for (const sz of [-span * 0.46, 0, span * 0.46]) {
            const isMid = sz === 0;
            const postH = isMid ? 0.25 : 0.19;
            const post = new THREE.Mesh(new THREE.BoxGeometry(0.055, postH, 0.055), railMat);
            post.position.set(sx, (isMid ? 0.13 : 0.03) + postH * 0.45, sz);
            post.castShadow = true;
            g.add(post);
        }
        const rail = new THREE.Mesh(new THREE.BoxGeometry(0.048, 0.045, span * 0.98), railMat);
        rail.position.set(sx, 0.23, 0);
        rail.castShadow = true;
        g.add(rail);
    }
    return g;
}

function makeOrganicClearingTexture(clearingId, roadAngles = []) {
    const S = 512;
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = S;
    const g = canvas.getContext('2d');
    const cx = S * 0.5, cy = S * 0.5;

    let seed = 1709 + clearingId * 997;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    const p1 = rand() * Math.PI * 2;
    const p2 = rand() * Math.PI * 2;
    const p3 = rand() * Math.PI * 2;

    // Bán kính tự nhiên uốn lượn nhẹ + loe mềm ra phía các con đường nối vào bãi (như Hình 2)
    const radiusAt = a => {
        let r = 166
            + Math.sin(a * 3 + p1) * 11
            + Math.cos(a * 5 + p2) * 7
            + Math.sin(a * 7 + p3) * 4.5;
        for (const ra of roadAngles) {
            let d = Math.abs(a - ra);
            if (d > Math.PI) d = Math.PI * 2 - d;
            if (d < 0.48) {
                const k = Math.cos((d / 0.48) * (Math.PI * 0.5));
                r += k * k * 28;
            }
        }
        return r;
    };

    const drawBlobPath = scale => {
        const steps = 84;
        g.beginPath();
        for (let i = 0; i <= steps; i++) {
            const a = (i / steps) * Math.PI * 2;
            const r = radiusAt(a) * scale;
            const x = cx + Math.cos(a) * r;
            const y = cy + Math.sin(a) * r;
            if (i === 0) g.moveTo(x, y);
            else g.lineTo(x, y);
        }
        g.closePath();
    };

    // 1. Lớp rìa đất/cỏ giao thoa mềm mại (nhiều lớp feather alpha hòa thẳng vào nền cỏ rừng, không có bất kỳ đường viền nào)
    for (let layer = 0; layer < 9; layer++) {
        const t = layer / 8; // 0 ngoài rìa -> 1 vào trong
        const scale = 1.24 - t * 0.24;
        const alpha = 0.07 + t * 0.13;
        drawBlobPath(scale);
        g.fillStyle = layer < 3
            ? `rgba(148, 118, 74, ${alpha * 0.85})`
            : `rgba(196, 152, 102, ${alpha})`;
        g.fill();
    }

    // 2. Tâm bãi đất ấm áp sáng dần vào giữa theo tông cam đất / cát ấm của Hình 2
    drawBlobPath(1.0);
    const coreGrad = g.createRadialGradient(cx - 14, cy - 16, 16, cx, cy, 198);
    coreGrad.addColorStop(0.00, 'rgba(232, 188, 134, 0.98)');
    coreGrad.addColorStop(0.58, 'rgba(214, 165, 110, 0.96)');
    coreGrad.addColorStop(0.88, 'rgba(186, 138, 88, 0.88)');
    coreGrad.addColorStop(1.00, 'rgba(162, 120, 76, 0.45)');
    g.fillStyle = coreGrad;
    g.fill();

    // 3. Điểm xuyết các vệt sỏi mịn, chấm đất và bụi cỏ nhỏ ven mép bãi đất
    g.save();
    drawBlobPath(1.06);
    g.clip();

    for (let i = 0; i < 160; i++) {
        const ang = rand() * Math.PI * 2;
        const dist = Math.sqrt(rand()) * 172;
        const px = cx + Math.cos(ang) * dist;
        const py = cy + Math.sin(ang) * dist;
        const pr = 1.4 + rand() * 3.2;
        g.fillStyle = rand() < 0.42
            ? 'rgba(248, 224, 184, 0.34)'
            : 'rgba(148, 104, 64, 0.22)';
        g.beginPath();
        g.ellipse(px, py, pr, pr * (0.65 + rand() * 0.45), rand() * Math.PI, 0, Math.PI * 2);
        g.fill();
    }

    // Các cụm sỏi sáng nhỏ nơi đầu con đường dẫn vào bãi trống (giống vệt sỏi trắng trên đường ở Hình 2)
    for (const ra of roadAngles) {
        const dirX = Math.cos(ra), dirY = Math.sin(ra);
        const perpX = -dirY, perpY = dirX;
        for (let k = 0; k < 14; k++) {
            const along = 128 + rand() * 68;
            const side = (rand() - 0.5) * 30;
            const sx = cx + dirX * along + perpX * side;
            const sy = cy + dirY * along + perpY * side;
            g.fillStyle = 'rgba(250, 236, 206, 0.58)';
            g.beginPath();
            g.ellipse(sx, sy, 2.2 + rand() * 2.8, 1.6 + rand() * 2.0, rand() * Math.PI, 0, Math.PI * 2);
            g.fill();
        }
    }
    g.restore();

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function makeOrganicSlotTexture() {
    const S = 256;
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = S;
    const g = canvas.getContext('2d');
    g.clearRect(0, 0, S, S);

    let seed = 6037;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    // 1. Nền đất đào xới nâu đen sẫm có viền đất tơi lởm chởm tự nhiên (giống hệt ô đất xây nhà trong Hình 2)
    const cx = 128, cy = 128;
    for (let i = 0; i < 48; i++) {
        const a = (i / 48) * Math.PI * 2;
        const jitterX = Math.cos(a) * (74 + rand() * 20);
        const jitterY = Math.sin(a) * (74 + rand() * 20);
        const px = cx + Math.max(-92, Math.min(92, jitterX * 1.16));
        const py = cy + Math.max(-92, Math.min(92, jitterY * 1.16));
        g.fillStyle = `rgba(68, 46, 30, ${0.42 + rand() * 0.32})`;
        g.beginPath();
        g.arc(px, py, 13 + rand() * 15, 0, Math.PI * 2);
        g.fill();
    }

    const soilGrad = g.createRadialGradient(cx, cy, 18, cx, cy, 108);
    soilGrad.addColorStop(0.00, 'rgba(34, 22, 14, 0.96)');
    soilGrad.addColorStop(0.62, 'rgba(54, 36, 23, 0.92)');
    soilGrad.addColorStop(0.88, 'rgba(78, 52, 34, 0.68)');
    soilGrad.addColorStop(1.00, 'rgba(96, 66, 42, 0.0)');
    g.fillStyle = soilGrad;
    g.beginPath();
    g.roundRect(32, 32, 192, 192, 26);
    g.fill();

    // Hạt đất tơi nhỏ rải xung quanh mép ô
    for (let i = 0; i < 56; i++) {
        const side = Math.floor(rand() * 4);
        let px, py;
        if (side === 0) { px = 30 + rand() * 196; py = 24 + (rand() - 0.5) * 24; }
        else if (side === 1) { px = 30 + rand() * 196; py = 232 + (rand() - 0.5) * 24; }
        else if (side === 2) { px = 24 + (rand() - 0.5) * 24; py = 30 + rand() * 196; }
        else { px = 232 + (rand() - 0.5) * 24; py = 30 + rand() * 196; }
        g.fillStyle = `rgba(56, 37, 23, ${0.55 + rand() * 0.35})`;
        g.beginPath();
        g.arc(px, py, 2.4 + rand() * 5.0, 0, Math.PI * 2);
        g.fill();
    }

    // 2. Bốn góc vuông mảnh [ ] màu kem sáng rõ bên trong lòng đất (giống hệt dấu hiệu 4 góc ở Hình 2)
    g.strokeStyle = 'rgba(240, 222, 192, 0.86)';
    g.lineWidth = 7.5;
    g.lineCap = 'round';
    g.lineJoin = 'round';
    const m = 52, L = 34;
    // Góc trái-trên
    g.beginPath(); g.moveTo(m, m + L); g.lineTo(m, m); g.lineTo(m + L, m); g.stroke();
    // Góc phải-trên
    g.beginPath(); g.moveTo(S - m - L, m); g.lineTo(S - m, m); g.lineTo(S - m, m + L); g.stroke();
    // Góc trái-dưới
    g.beginPath(); g.moveTo(m, S - m - L); g.lineTo(m, S - m); g.lineTo(m + L, S - m); g.stroke();
    // Góc phải-dưới
    g.beginPath(); g.moveTo(S - m - L, S - m); g.lineTo(S - m, S - m); g.lineTo(S - m, S - m - L); g.stroke();

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function makeBuildingSlotSquare(slotPatchMat, seedVal = 0) {
    const plane = new THREE.Mesh(new THREE.PlaneGeometry(0.98, 0.98), slotPatchMat);
    plane.rotation.x = -Math.PI / 2;
    // Xoay lệch nhẹ vài độ tự nhiên giữa các ô đất như vẽ tay trên bản đồ đất
    plane.rotation.z = ((seedVal % 7) - 3) * 0.032;
    plane.renderOrder = 4;
    plane.receiveShadow = true;
    return plane;
}

function ensureMapUiMaterials() {
    if (!ctx.ruinMaterial) {
        const tex = makeRuinFallbackTexture();
        ctx.ruinMaterial = new THREE.MeshStandardMaterial({
            map: tex,
            transparent: true,
            alphaTest: 0.05,
            roughness: 0.78
        });
    }
    for (const suit of ['Fox', 'Rabbit', 'Mouse']) {
        if (!ctx.suitMaterials.has(suit)) {
            const tex = makeSuitFallbackTexture(suit);
            ctx.suitMaterials.set(suit, new THREE.MeshBasicMaterial({
                map: tex,
                transparent: true,
                alphaTest: 0.06,
                depthTest: false,
                depthWrite: false,
                toneMapped: false
            }));
        }
    }
}

function makeRuinSquareMesh(clearingId) {
    ensureMapUiMaterials();
    const g = new THREE.Group();
    const stoneMat = new THREE.MeshStandardMaterial({ color: 0x6c725a, roughness: 0.9, flatShading: true });
    const stoneDarkMat = new THREE.MeshStandardMaterial({ color: 0x4b513e, roughness: 0.92, flatShading: true });
    const mossMat = new THREE.MeshStandardMaterial({ color: 0x4a6b35, roughness: 0.92, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xd4af37, metalness: 0.45, roughness: 0.4, flatShading: true });

    const base = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.10, 0.68), stoneDarkMat);
    base.position.y = 0.05;
    base.castShadow = base.receiveShadow = true;
    base.userData.clearingId = clearingId;

    const topPlate = new THREE.Mesh(new THREE.PlaneGeometry(0.56, 0.56), ctx.ruinMaterial);
    topPlate.rotation.x = -Math.PI / 2;
    topPlate.position.y = 0.104;
    topPlate.userData.clearingId = clearingId;

    // Hai trụ đá cổ đổ nát kích cỡ vừa phải + thanh đá gãy & rương báu nhỏ ở giữa
    const pillarL = new THREE.Mesh(new THREE.BoxGeometry(0.14, 0.30, 0.14), stoneMat);
    pillarL.position.set(-0.18, 0.22, -0.15);
    pillarL.castShadow = true;
    const pillarR = new THREE.Mesh(new THREE.BoxGeometry(0.13, 0.20, 0.13), stoneMat);
    pillarR.position.set(0.18, 0.17, -0.15);
    pillarR.castShadow = true;
    const lintel = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.08, 0.12), stoneDarkMat);
    lintel.position.set(-0.04, 0.34, -0.15);
    lintel.rotation.z = -0.22;
    lintel.castShadow = true;
    const moss = new THREE.Mesh(new THREE.DodecahedronGeometry(0.08, 0), mossMat);
    moss.position.set(0.20, 0.13, 0.14);
    const relicChest = new THREE.Mesh(new THREE.BoxGeometry(0.17, 0.11, 0.13), goldMat);
    relicChest.position.set(0.0, 0.155, 0.06);
    relicChest.castShadow = true;

    g.add(base, topPlate, pillarL, pillarR, lintel, moss, relicChest);
    g.userData = {
        clearingId,
        fallbackBase: base,
        topPlate,
        hoverLabel: 'Tàn tích (Ruin) — Chứa trang bị ẩn để khám phá'
    };
    return g;
}

function makeRuleBannerFallbackTexture(faction) {
    const W = 192, H = 256;
    const canvas = document.createElement('canvas');
    canvas.width = W;
    canvas.height = H;
    const g = canvas.getContext('2d');
    g.clearRect(0, 0, W, H);

    const pal = FACTION_RING_PALETTE[faction] || { ring: FACTION_COLORS[faction] ?? 0xd88830 };
    const hexColor = '#' + pal.ring.toString(16).padStart(6, '0');

    const drawBannerPath = inset => {
        const L = 24 + inset;
        const R = W - 24 - inset;
        const T = 8 + inset * 1.1;
        const notchY = 74 + inset * 1.15;
        const sideBotY = H - 56 - inset * 0.6;
        const botY = H - 18 - inset;
        const chamfer = 34;

        g.beginPath();
        g.moveTo(L, T);
        g.lineTo(W / 2, notchY);
        g.lineTo(R, T);
        g.lineTo(R, sideBotY);
        g.lineTo(R - chamfer, botY);
        g.lineTo(L + chamfer, botY);
        g.lineTo(L, sideBotY);
        g.closePath();
    };

    // Bóng đổ nhẹ + viền trắng kem bao ngoài lá cờ rủ xuống từ đáy hình thoi chất bài (đúng như Hình 4)
    g.save();
    g.shadowColor = 'rgba(12, 8, 4, 0.75)';
    g.shadowBlur = 10;
    g.shadowOffsetY = 4;
    drawBannerPath(0);
    g.fillStyle = '#fff7e5';
    g.fill();
    g.restore();

    drawBannerPath(0);
    g.lineWidth = 4;
    g.strokeStyle = 'rgba(26, 16, 9, 0.82)';
    g.stroke();

    // Nền lá cờ màu đặc trưng của phe đang Rule bãi đất
    drawBannerPath(10);
    g.fillStyle = hexColor;
    g.fill();

    // Biểu tượng vương miện trắng sáng ở giữa phần đuôi cờ (sẽ tự thay bằng ảnh PNG của bạn khi thêm file vào RULE_BANNER_URLS)
    const cy = 158;
    g.fillStyle = '#fffdf6';
    g.strokeStyle = 'rgba(34, 20, 10, 0.35)';
    g.lineWidth = 3;
    g.beginPath();
    g.moveTo(58, cy + 32);
    g.lineTo(48, cy - 6);
    g.lineTo(74, cy + 12);
    g.lineTo(96, cy - 30);
    g.lineTo(118, cy + 12);
    g.lineTo(144, cy - 6);
    g.lineTo(134, cy + 32);
    g.closePath();
    g.fill();
    g.stroke();

    // Đỉnh thập tự nhỏ trên chóp giữa vương miện giống Hình 4
    g.fillRect(92, cy - 42, 8, 22);
    g.fillRect(85, cy - 35, 22, 7);
    g.fillRect(58, cy + 35, 76, 9);

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function getOrCreateRuleBannerMaterial(faction) {
    let mat = ctx.ruleBannerMaterials.get(faction);
    if (!mat) {
        const tex = makeRuleBannerFallbackTexture(faction);
        mat = new THREE.MeshBasicMaterial({
            map: tex,
            transparent: true,
            alphaTest: 0.04,
            depthTest: false,
            depthWrite: false,
            toneMapped: false
        });
        ctx.ruleBannerMaterials.set(faction, mat);
    }
    return mat;
}

function makeSuitDiamondBadge(suit, clearingId) {
    ensureMapUiMaterials();
    const g = new THREE.Group();
    const frame = new THREE.Mesh(
        new THREE.BoxGeometry(0.76, 0.76, 0.065),
        new THREE.MeshStandardMaterial({ color: 0xfff8ea, roughness: 0.35, emissive: 0x3b2a14, emissiveIntensity: 0.25 }));
    frame.rotation.z = Math.PI / 4;
    frame.castShadow = true;
    frame.userData.clearingId = clearingId;

    const suitHex = SUIT_COLORS[suit] ?? 0x888888;
    const fill = new THREE.Mesh(
        new THREE.BoxGeometry(0.63, 0.63, 0.08),
        new THREE.MeshBasicMaterial({ color: suitHex, toneMapped: false }));
    fill.rotation.z = Math.PI / 4;
    fill.userData.clearingId = clearingId;

    const iconPlane = new THREE.Mesh(
        new THREE.PlaneGeometry(0.56, 0.56),
        ctx.suitMaterials.get(suit));
    iconPlane.position.z = 0.048;
    iconPlane.renderOrder = 9;
    iconPlane.userData.clearingId = clearingId;

    // Lá cờ kiểm soát vùng đất (Rule Banner) rủ xuống ngay dưới mũi nhọn dưới của biểu tượng chất bài (depthTest: false để không bị mặt đất cắt ngang)
    const ruleBannerPlane = new THREE.Mesh(
        new THREE.PlaneGeometry(0.46, 0.66),
        getOrCreateRuleBannerMaterial('MarquiseCat'));
    ruleBannerPlane.position.set(0, -0.49, -0.025);
    ruleBannerPlane.renderOrder = 8;
    ruleBannerPlane.visible = false;
    ruleBannerPlane.userData.clearingId = clearingId;

    const suitVi = suit === 'Fox' ? 'Cáo (Fox)' : suit === 'Rabbit' ? 'Thỏ (Rabbit)' : 'Chuột (Mouse)';
    g.add(ruleBannerPlane, frame, fill, iconPlane);
    g.rotation.x = -0.82;
    g.userData = {
        clearingId,
        suit,
        fallbackMeshes: [frame, fill],
        iconPlane,
        ruleBannerPlane,
        hoverLabel: `Chất bãi đất: ${suitVi}`
    };
    return g;
}

function makeSuitFallbackTexture(suit) {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 128;
    const g = canvas.getContext('2d');
    g.clearRect(0, 0, 128, 128);
    g.fillStyle = '#ffffff';
    g.strokeStyle = '#1a1008';
    g.lineWidth = 8;

    if (suit === 'Fox') {
        // Mặt Cáo tai nhọn
        g.beginPath();
        g.moveTo(28, 22); g.lineTo(50, 44); g.lineTo(78, 44); g.lineTo(100, 22);
        g.lineTo(98, 72); g.lineTo(64, 106); g.lineTo(30, 72);
        g.closePath();
        g.fill(); g.stroke();
        g.fillStyle = '#24170c';
        g.beginPath(); g.arc(50, 64, 5, 0, Math.PI * 2); g.arc(78, 64, 5, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.arc(64, 90, 6, 0, Math.PI * 2); g.fill();
    } else if (suit === 'Rabbit') {
        // Mặt Thỏ hai tai dài
        g.beginPath(); g.ellipse(48, 36, 11, 24, -0.15, 0, Math.PI * 2); g.fill(); g.stroke();
        g.beginPath(); g.ellipse(80, 36, 11, 24, 0.15, 0, Math.PI * 2); g.fill(); g.stroke();
        g.beginPath(); g.ellipse(64, 78, 30, 25, 0, 0, Math.PI * 2); g.fill(); g.stroke();
        g.fillStyle = '#24170c';
        g.beginPath(); g.arc(53, 74, 5, 0, Math.PI * 2); g.arc(75, 74, 5, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.arc(64, 86, 4.5, 0, Math.PI * 2); g.fill();
    } else {
        // Mặt Chuột hai tai tròn
        g.beginPath(); g.arc(36, 44, 18, 0, Math.PI * 2); g.fill(); g.stroke();
        g.beginPath(); g.arc(92, 44, 18, 0, Math.PI * 2); g.fill(); g.stroke();
        g.beginPath(); g.ellipse(64, 76, 30, 24, 0, 0, Math.PI * 2); g.fill(); g.stroke();
        g.fillStyle = '#24170c';
        g.beginPath(); g.arc(52, 72, 5, 0, Math.PI * 2); g.arc(76, 72, 5, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.arc(64, 86, 5.5, 0, Math.PI * 2); g.fill();
    }

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function makeRuinFallbackTexture() {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 128;
    const g = canvas.getContext('2d');
    g.fillStyle = '#8d9674';
    g.fillRect(0, 0, 128, 128);
    g.strokeStyle = '#333925';
    g.lineWidth = 10;
    g.strokeRect(5, 5, 118, 118);

    // Đá tàn tích + khung chữ R mờ
    g.fillStyle = '#4e5540';
    g.fillRect(22, 72, 34, 24);
    g.fillRect(62, 66, 42, 30);
    g.fillRect(38, 42, 36, 26);
    g.strokeStyle = '#d7dec3';
    g.lineWidth = 3;
    g.strokeRect(22, 72, 34, 24);
    g.strokeRect(62, 66, 42, 30);
    g.strokeRect(38, 42, 36, 26);

    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function loadBrightenedWhiteLineTexture(url) {
    return new Promise(resolve => {
        const img = new Image();
        img.decoding = 'async';
        img.onload = () => {
            try {
                if (img.naturalWidth <= 0) { resolve(null); return; }
                const size = 512;
                const canvas = document.createElement('canvas');
                canvas.width = size;
                canvas.height = size;
                const g = canvas.getContext('2d', { willReadFrequently: true });
                if (!g) { resolve(null); return; }
                g.imageSmoothingEnabled = true;
                g.imageSmoothingQuality = 'high';
                g.drawImage(img, 0, 0, size, size);

                // Làm phần ruột của các vạch đứt trắng sáng hơn rõ rệt trong khi giữ nguyên viền mực đen sắc nét
                const imgData = g.getImageData(0, 0, size, size);
                const d = imgData.data;
                for (let i = 0; i < d.length; i += 4) {
                    if (d[i + 3] < 12) continue;
                    const r = d[i], gr = d[i + 1], b = d[i + 2];
                    const sum = r + gr + b;
                    if (sum > 250) {
                        const boost = Math.min(1, (sum - 250) / 260) * 0.86;
                        d[i]     = Math.min(255, Math.round(r  + (255 - r)  * boost));
                        d[i + 1] = Math.min(255, Math.round(gr + (255 - gr) * boost));
                        d[i + 2] = Math.min(255, Math.round(b  + (255 - b)  * boost));
                    }
                }
                g.putImageData(imgData, 0, 0);

                const tex = new THREE.CanvasTexture(canvas);
                tex.colorSpace = THREE.SRGBColorSpace;
                tex.anisotropy = 4;
                resolve(tex);
            } catch {
                resolve(null);
            }
        };
        img.onerror = () => resolve(null);
        img.src = url;
    });
}

async function loadMapUiTextures() {
    ensureMapUiMaterials();
    const loader = new THREE.TextureLoader();

    const tryApply = async (url, material) => {
        if (!material || !(await assetExists(url))) return false;
        try {
            const tex = await loader.loadAsync(url);
            tex.colorSpace = THREE.SRGBColorSpace;
            material.map?.dispose?.();
            material.map = tex;
            material.needsUpdate = true;
            return true;
        } catch {
            return false;
        }
    };

    const tryApplyFirst = async (urls, material) => {
        if (!material) return false;
        for (const url of urls) {
            if (await tryApply(url, material)) return true;
        }
        return false;
    };

    const ruleBannerLoads = Promise.all(
        Object.entries(RULE_BANNER_URLS).map(([faction, urls]) =>
            tryApplyFirst(urls, getOrCreateRuleBannerMaterial(faction))
        )
    );

    const [foxOk, rabbitOk, mouseOk, ruinOk, whiteLineTex] = await Promise.all([
        tryApply(MAP_UI_URLS.Fox, ctx.suitMaterials.get('Fox')),
        tryApply(MAP_UI_URLS.Rabbit, ctx.suitMaterials.get('Rabbit')),
        tryApply(MAP_UI_URLS.Mouse, ctx.suitMaterials.get('Mouse')),
        tryApply(MAP_UI_URLS.Ruin, ctx.ruinMaterial),
        assetExists('models/common/ui/white_line.png').then(ok => ok ? loadBrightenedWhiteLineTexture('models/common/ui/white_line.png') : null),
        ruleBannerLoads
    ]);

    if (!ctx) return;
    const loadedSuits = { Fox: foxOk, Rabbit: rabbitOk, Mouse: mouseOk };
    if (whiteLineTex) {
        ctx.whiteLineTex = whiteLineTex;
    }

    // Khi người dùng đã thêm file PNG cho chất bài, di tích hoặc vòng viền white_line -> áp dụng trực tiếp
    for (const c of ctx.clearings.values()) {
        if (whiteLineTex && c.ring) {
            const r = c.ring.userData.clearingRadius || CLEARING_RADIUS;
            // Đường kính vòng nét đứt trong white_line.png chiếm ~88.3% khung ảnh vuông
            const planeSize = (2 * (r + 0.28)) / 0.883;
            c.ring.geometry?.dispose?.();
            c.ring.geometry = new THREE.PlaneGeometry(planeSize, planeSize);
            c.ring.material.map = whiteLineTex;
            c.ring.material.color.setHex(0xffffff);
            c.ring.material.toneMapped = false;
            c.ring.material.alphaTest = 0.04;
            c.ring.material.opacity = c.ring.userData.target ? 0.94 : 1.0;
            c.ring.material.needsUpdate = true;
            c.ring.userData.hasWhiteLineTex = true;
        }
        if (c.suitBadge && loadedSuits[c.suitBadge.userData.suit]) {
            for (const m of c.suitBadge.userData.fallbackMeshes || []) m.visible = false;
            if (c.suitBadge.userData.iconPlane) {
                c.suitBadge.userData.iconPlane.scale.set(1.56, 1.56, 1);
                c.suitBadge.userData.iconPlane.position.z = 0.015;
            }
            if (c.suitBadge.userData.ruleBannerPlane) {
                // Khớp khít hõm chữ V trắng trên đỉnh cờ ôm đúng góc nhọn dưới của hình thoi chất bài
                c.suitBadge.userData.ruleBannerPlane.scale.set(1.00, 1.00, 1);
                c.suitBadge.userData.ruleBannerPlane.position.set(0, -0.53, 0.005);
            }
        }
        if (c.ruinTile && ruinOk) {
            if (c.ruinTile.userData.fallbackBase) c.ruinTile.userData.fallbackBase.visible = false;
            if (c.ruinTile.userData.topPlate) {
                c.ruinTile.userData.topPlate.scale.set(1.25, 1.25, 1);
                c.ruinTile.userData.topPlate.position.y = 0.02;
            }
        }
    }
}

function makeRoundedRectShape(width, height, radius) {
    const x = -width / 2, y = -height / 2;
    const shape = new THREE.Shape();
    shape.moveTo(x + radius, y);
    shape.lineTo(x + width - radius, y);
    shape.quadraticCurveTo(x + width, y, x + width, y + radius);
    shape.lineTo(x + width, y + height - radius);
    shape.quadraticCurveTo(x + width, y + height, x + width - radius, y + height);
    shape.lineTo(x + radius, y + height);
    shape.quadraticCurveTo(x, y + height, x, y + height - radius);
    shape.lineTo(x, y + radius);
    shape.quadraticCurveTo(x, y, x + radius, y);
    return shape;
}

/**
 * Dựng vòng đồi thấp và dãy núi low-poly ở vòng ngoài cùng (chỉ 2 InstancedMesh = 2 draw calls),
 * không bao giờ lấn vào khu vực bàn cờ hay chặn raycast.
 */
function buildSurroundingHills() {
    let seed = 9021;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    const hillTransforms = [];
    const hillColors = [];
    const ridgeTransforms = [];
    const ridgeColors = [];

    const hillPalette = [0x2d4d25, 0x37592c, 0x3f6130, 0x4b5e32].map(c => new THREE.Color(c));
    const ridgePalette = [0x3b4d3f, 0x485847, 0x334739, 0x545d48].map(c => new THREE.Color(c));
    const dummy = new THREE.Object3D();

    // Đồi tròn thấp quanh 3 phía Bắc/Đông/Tây (đẩy ra ngoài rìa bản đồ mở rộng và chừa thoáng hoàn toàn mép Nam gần camera)
    for (let i = 0; i < 56; i++) {
        const angle = (i / 56) * Math.PI * 2 + (rand() - 0.5) * 0.08;
        if (Math.sin(angle) > 0.22) continue; // Không đặt đồi ở phía Nam (+Z) để không che lấp các ô đất dưới cùng
        const rx = 33 + rand() * 20;
        const rz = 29 + rand() * 18;
        const x = -2.2 + Math.cos(angle) * rx;
        const z = -2.0 + Math.sin(angle) * rz;

        const sx = 4.4 + rand() * 4.5;
        const sy = 1.1 + rand() * 1.8;
        const sz = 4.0 + rand() * 4.2;

        dummy.position.set(x, -0.25, z);
        dummy.rotation.set(0, rand() * Math.PI, 0);
        dummy.scale.set(sx, sy, sz);
        dummy.updateMatrix();
        hillTransforms.push(dummy.matrix.clone());
        hillColors.push(hillPalette[Math.floor(rand() * hillPalette.length)]);
    }

    // Dãy núi xa ở phía Bắc / Đông / Tây làm hậu cảnh chiều sâu
    for (let i = 0; i < 36; i++) {
        const t = i / 35;
        // Vòng cung từ Tây qua Bắc sang Đông (-1.05π → +0.05π)
        const angle = THREE.MathUtils.lerp(-Math.PI * 1.05, Math.PI * 0.05, t) + (rand() - 0.5) * 0.05;
        const rx = 46 + rand() * 18;
        const rz = 38 + rand() * 15;
        const x = -2.0 + Math.cos(angle) * rx;
        const z = -4.0 + Math.sin(angle) * rz;

        const rScale = 4.5 + rand() * 4.8;
        const hScale = 3.2 + rand() * 4.6;

        dummy.position.set(x, -0.3, z);
        dummy.rotation.set(0, rand() * Math.PI * 2, 0);
        dummy.scale.set(rScale, hScale, rScale * (0.8 + rand() * 0.4));
        dummy.updateMatrix();
        ridgeTransforms.push(dummy.matrix.clone());
        ridgeColors.push(ridgePalette[Math.floor(rand() * ridgePalette.length)]);
    }

    const hillGeo = new THREE.IcosahedronGeometry(1, 1);
    const hillMat = new THREE.MeshStandardMaterial({ roughness: 0.96, flatShading: true });
    const hillMesh = new THREE.InstancedMesh(hillGeo, hillMat, hillTransforms.length);
    hillTransforms.forEach((m, i) => {
        hillMesh.setMatrixAt(i, m);
        hillMesh.setColorAt(i, hillColors[i]);
    });
    hillMesh.receiveShadow = true;
    ctx.scene.add(hillMesh);

    const ridgeGeo = new THREE.ConeGeometry(1, 1.5, 6);
    ridgeGeo.translate(0, 0.75, 0);
    const ridgeMat = new THREE.MeshStandardMaterial({ roughness: 0.95, flatShading: true });
    const ridgeMesh = new THREE.InstancedMesh(ridgeGeo, ridgeMat, ridgeTransforms.length);
    ridgeTransforms.forEach((m, i) => {
        ridgeMesh.setMatrixAt(i, m);
        ridgeMesh.setColorAt(i, ridgeColors[i]);
    });
    ctx.scene.add(ridgeMesh);
}

/**
 * Rải ~920 cây rừng (xen kẽ cây thông hai tầng & cây tán tròn mùa thu vàng/cam/đỏ/xanh)
 * khắp các khoảng trống trên bàn cờ và dày đặc ở 4 viền ngoài bằng THREE.InstancedMesh (chỉ 3 draw calls!).
 */
function plantInstancedWoodland(positions, map, riverPoints = []) {
    let seed = 1337;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    const allClearingNodes = map.clearings.map(c => ({
        pos: positions.get(c.id),
        safeRadius: (c.isBurrow ? CLEARING_RADIUS * 1.15 : CLEARING_RADIUS) + 0.82
    }));

    const surfaceClearings = map.clearings.filter(c => !c.isBurrow);
    const segs = [];
    for (const c of surfaceClearings) {
        for (const n of c.connections) {
            if (positions.has(n)) segs.push([positions.get(c.id), positions.get(n)]);
        }
    }

    // Tránh cả hành lang đường hầm hư tuyến từ Burrow vào mặt bàn để không che icon Hang ngầm
    const burrowPos = positions.get(0);
    if (burrowPos) {
        segs.push([burrowPos, new THREE.Vector3(-10.5, 0, 0)]);
    }

    const pinePalette = [0x2b6330, 0x367539, 0x245429, 0x3f7d3a, 0x4b7832].map(c => new THREE.Color(c));
    const autumnPalette = [0xd4882a, 0xc45b27, 0xe0a93b, 0x9e4722, 0x5c8235, 0x467030].map(c => new THREE.Color(c));

    const trunkMatrices = [];
    const pineMatrices = [];
    const pineColors = [];
    const crownMatrices = [];
    const crownColors = [];
    const innerTreeSpots = [];
    const placedTrees = [];

    const dummy = new THREE.Object3D();

    const tryAddTree = (x, z, isOuter) => {
        const p = new THREE.Vector3(x, 0, z);
        for (const n of allClearingNodes) {
            if (!n.pos) continue;
            if (n.pos.distanceTo(p) < n.safeRadius) return false;
            // Chừa thoáng mặt phía Nam (+Z, hướng ống kính nhìn vào) để khi camera hạ thấp góc 37° không có ngọn cây chắn trước mặt ô
            const dz = z - n.pos.z;
            if (dz > 0 && dz < n.safeRadius + 0.85 && Math.abs(x - n.pos.x) < n.safeRadius * 0.88) return false;
        }
        if (segs.some(([a, b]) => distToSegment(p, a, b) < 0.64)) return false;
        if (riverPoints.some(rp => rp.distanceTo(p) < 0.98)) return false;
        // Chừa trọn vùng elip mặt hồ Tây-Nam để không có cây nào mọc trong lòng hồ
        const ldx = (x - (-13.09)) / 5.95;
        const ldz = (z - 8.80) / 4.65;
        if (ldx * ldx + ldz * ldz < 1.0) return false;

        // Ở rìa phía Nam (+Z sát camera), giữ cây thấp hơn để không chắn góc nhìn xiên từ Nam lên Bắc
        const southDampen = z > 11.5 ? 0.68 : 1.0;
        const baseScale = isOuter
            ? (0.95 + rand() * 1.05) * southDampen
            : (0.68 + rand() * 0.52);

        const treeRadius = 0.54 * baseScale;
        for (const pt of placedTrees) {
            const dx = x - pt.x;
            const dz = z - pt.z;
            const minSep = treeRadius + pt.r + 0.16;
            if (dx * dx + dz * dz < minSep * minSep) return false;
        }
        placedTrees.push({ x, z, r: treeRadius });

        const rotY = rand() * Math.PI * 2;
        const isAutumnBroadleaf = rand() < (isOuter ? 0.36 : 0.44);

        // Thân cây
        dummy.position.set(x, 0, z);
        dummy.rotation.set(0, rotY, 0);
        dummy.scale.setScalar(baseScale);
        dummy.updateMatrix();
        trunkMatrices.push(dummy.matrix.clone());

        if (isAutumnBroadleaf) {
            dummy.position.set(x, 0.82 * baseScale, z);
            dummy.rotation.set(rand() * 0.15, rotY, rand() * 0.15);
            dummy.scale.set(baseScale * (0.95 + rand() * 0.25), baseScale * (0.88 + rand() * 0.3), baseScale * (0.95 + rand() * 0.25));
            dummy.updateMatrix();
            crownMatrices.push(dummy.matrix.clone());
            crownColors.push(autumnPalette[Math.floor(rand() * autumnPalette.length)]);
        } else {
            dummy.position.set(x, 0.38 * baseScale, z);
            dummy.rotation.set(0, rotY, 0);
            dummy.scale.set(baseScale, baseScale * (0.95 + rand() * 0.28), baseScale);
            dummy.updateMatrix();
            pineMatrices.push(dummy.matrix.clone());
            pineColors.push(pinePalette[Math.floor(rand() * pinePalette.length)]);
        }

        if (!isOuter) {
            innerTreeSpots.push({ x, z, topY: (isAutumnBroadleaf ? 1.28 : 1.55) * baseScale });
        }
        return true;
    };

    // Đợt 1: Cây trang trí xen giữa các bãi trống bên trong bản đồ chơi (~125 cây cho thoáng và nhẹ)
    let innerPlanted = 0;
    for (let tries = 0; tries < 2200 && innerPlanted < 125; tries++) {
        const x = -2.4 + (rand() - 0.5) * 40;
        const z = (rand() - 0.5) * 32;
        if (tryAddTree(x, z, false)) innerPlanted++;
    }

    // Đợt 2: Rừng bao quanh 4 phía ngoài bàn cờ (~380 cây, giảm mật độ cho nhẹ FPS)
    let outerPlanted = 0;
    for (let tries = 0; tries < 4500 && outerPlanted < 380; tries++) {
        const x = -2.4 + (rand() - 0.5) * 124;  // [-64.4 .. +59.6]
        const z = -10.0 + (rand() - 0.5) * 106; // [-63 .. +43]
        // Chỉ đặt ở vành đai ngoài thảm cỏ chính để không làm quá dày phần trung tâm
        const insideCore = x > -22.5 && x < 17.5 && z > -16.0 && z < 16.0;
        if (insideCore) continue;
        if (tryAddTree(x, z, true)) outerPlanted++;
    }

    // Khởi tạo đúng 3 InstancedMesh cho toàn bộ khu rừng
    const trunkGeo = new THREE.CylinderGeometry(0.055, 0.095, 0.52, 6);
    trunkGeo.translate(0, 0.26, 0);
    const trunkMat = new THREE.MeshStandardMaterial({ color: 0x633f21, roughness: 0.95 });
    const trunkInst = new THREE.InstancedMesh(trunkGeo, trunkMat, trunkMatrices.length);
    trunkMatrices.forEach((m, i) => trunkInst.setMatrixAt(i, m));
    trunkInst.castShadow = true;
    trunkInst.receiveShadow = true;
    ctx.scene.add(trunkInst);

    if (pineMatrices.length > 0) {
        const pineGeo = new THREE.ConeGeometry(0.45, 1.18, 7);
        pineGeo.translate(0, 0.59, 0);
        const pineMat = new THREE.MeshStandardMaterial({ roughness: 0.88, flatShading: true });
        const pineInst = new THREE.InstancedMesh(pineGeo, pineMat, pineMatrices.length);
        pineMatrices.forEach((m, i) => {
            pineInst.setMatrixAt(i, m);
            pineInst.setColorAt(i, pineColors[i]);
        });
        pineInst.castShadow = true;
        pineInst.receiveShadow = true;
        ctx.scene.add(pineInst);
    }

    if (crownMatrices.length > 0) {
        const crownGeo = new THREE.DodecahedronGeometry(0.46, 0);
        const crownMat = new THREE.MeshStandardMaterial({ roughness: 0.88, flatShading: true });
        const crownInst = new THREE.InstancedMesh(crownGeo, crownMat, crownMatrices.length);
        crownMatrices.forEach((m, i) => {
            crownInst.setMatrixAt(i, m);
            crownInst.setColorAt(i, crownColors[i]);
        });
        crownInst.castShadow = true;
        crownInst.receiveShadow = true;
        ctx.scene.add(crownInst);
    }

    return innerTreeSpots;
}

function drawTunnelArc(fromPos, toPos) {
    const mid = fromPos.clone().add(toPos).multiplyScalar(0.5);
    mid.y = 1.6;
    const curve = new THREE.QuadraticBezierCurve3(
        fromPos.clone().setY(0.24),
        mid,
        toPos.clone().setY(0.08)
    );
    const points = curve.getPoints(28);
    const geo = new THREE.BufferGeometry().setFromPoints(points);
    const mat = new THREE.LineDashedMaterial({ color: 0xd9a066, dashSize: 0.35, gapSize: 0.2 });
    const line = new THREE.Line(geo, mat);
    line.computeLineDistances();
    ctx.tunnelLinks.add(line);
}

function makeBurrowPitMesh(radius, clearingId) {
    const g = new THREE.Group();
    const rimMat = new THREE.MeshStandardMaterial({ color: 0x856354, roughness: 0.95, flatShading: true });
    const rimDarkMat = new THREE.MeshStandardMaterial({ color: 0x62463a, roughness: 0.96, flatShading: true });
    const floorMat = new THREE.MeshStandardMaterial({ color: 0x7d4c2b, roughness: 0.94, flatShading: true });
    const timberMat = new THREE.MeshStandardMaterial({ color: 0x4b2b14, roughness: 0.9, flatShading: true });
    const glowMat = new THREE.MeshStandardMaterial({
        color: 0xffe4a0,
        emissive: 0xffb74d,
        emissiveIntensity: 0.85,
        roughness: 0.4
    });

    // Sàn đất phẳng bên trong lòng hố (click được vào toàn bộ vùng Burrow)
    const floor = new THREE.Mesh(new THREE.CylinderGeometry(radius * 0.82, radius * 0.82, 0.08, 18), floorMat);
    floor.position.y = 0.04;
    floor.receiveShadow = true;
    floor.userData.clearingId = clearingId;
    g.add(floor);

    // Thành đất đá gồ ghề bao quanh miệng hố
    const wallCount = 12;
    const wallR = radius * 0.92;
    for (let i = 0; i < wallCount; i++) {
        const ang = (i / wallCount) * Math.PI * 2;
        const seg = new THREE.Mesh(
            new THREE.CylinderGeometry(0.46, 0.58, 0.36 + (i % 3) * 0.05, 6),
            i % 2 === 0 ? rimMat : rimDarkMat);
        seg.scale.set(1.18, 1.0, 0.92);
        seg.position.set(Math.cos(ang) * wallR, 0.16, Math.sin(ang) * wallR);
        seg.rotation.y = -ang;
        seg.castShadow = seg.receiveShadow = true;
        seg.userData.clearingId = clearingId;
        g.add(seg);
    }

    // Các cục đất đá nhỏ rải quanh gờ miệng hố
    for (let i = 0; i < 8; i++) {
        const ang = (i / 8) * Math.PI * 2 + 0.3;
        const cr = radius * (1.04 + (i % 2) * 0.08);
        const clod = new THREE.Mesh(new THREE.DodecahedronGeometry(0.18 + (i % 3) * 0.04, 0), rimDarkMat);
        clod.position.set(Math.cos(ang) * cr, 0.14, Math.sin(ang) * cr);
        clod.castShadow = clod.receiveShadow = true;
        g.add(clod);
    }

    // 3 cửa hầm sáng ánh đèn vàng ấm bên trong vách phía trên của hố Burrow
    const tunnelAngles = [-Math.PI * 0.80, -Math.PI * 0.50, -Math.PI * 0.20];
    for (const ang of tunnelAngles) {
        const portal = new THREE.Group();
        const dist = radius * 0.74;
        portal.position.set(Math.cos(ang) * dist, 0.06, Math.sin(ang) * dist);
        portal.rotation.y = Math.atan2(-Math.cos(ang), -Math.sin(ang));

        const glow = new THREE.Mesh(new THREE.BoxGeometry(0.34, 0.28, 0.12), glowMat);
        glow.position.set(0, 0.14, -0.02);
        portal.add(glow);

        for (const s of [-1, 1]) {
            const post = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.32, 0.10), timberMat);
            post.position.set(s * 0.18, 0.16, 0.04);
            post.rotation.z = s * 0.08;
            post.castShadow = true;
            portal.add(post);
        }
        const lintel = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.08, 0.12), timberMat);
        lintel.position.set(0, 0.32, 0.04);
        lintel.castShadow = true;
        portal.add(lintel);

        g.add(portal);
    }

    g.userData.clearingId = clearingId;
    return g;
}

function slotOffset(i, total) {
    if (total <= 1) return new THREE.Vector3(-1.80, 0, -0.22);
    if (total === 2) {
        return i === 0
            ? new THREE.Vector3(-1.82, 0, -0.18)
            : new THREE.Vector3(1.82, 0, -0.18);
    }
    if (total === 3) {
        const triSlots = [
            [-1.82,  0.14],
            [ 1.82,  0.14],
            [ 0.00, -1.52]
        ];
        const [x, z] = triSlots[i % 3];
        return new THREE.Vector3(x, 0, z);
    }
    const edgeSlots = [
        [-1.86, -0.58],
        [ 1.86, -0.58],
        [-1.80,  0.58],
        [ 1.80,  0.58]
    ];
    const [x, z] = edgeSlots[i % edgeSlots.length];
    return new THREE.Vector3(x, 0, z);
}

function distToSegment(p, a, b) {
    const ab = new THREE.Vector3().subVectors(b, a), ap = new THREE.Vector3().subVectors(p, a);
    const t = Math.max(0, Math.min(1, ap.dot(ab) / ab.lengthSq()));
    return a.clone().addScaledVector(ab, t).distanceTo(p);
}

// ----------------------------------------------------------------------------- quân cờ, công trình & token 6 phe

function placePieces(c, cs) {
    const baseY = c.isBurrow ? 0.08 : 0.02;

    if (c.isBurrow) {
        addWarriors(c, cs.duchy, 'UndergroundDuchy', 0, 0, baseY);
        return;
    }

    // Công trình trên ô xây (kèm vòng tròn màu đặc trưng của từng tộc ở dưới chân công trình — tự khớp theo độ rộng chân từng tòa nhà)
    c.lastSawmillPos = null;
    c.sawmillPositions = [];
    cs.buildings.forEach((b, i) => {
        const slotPos = c.pos.clone().add(slotOffset(i, c.slots));

        const ringScale = getBuildingRingScale(b);
        const baseRing = makeFactionRingBase(b.owner, ringScale);
        baseRing.userData.hoverLabel = `${b.type} — ${b.owner}`;
        baseRing.position.set(slotPos.x, baseY + 0.006, slotPos.z);
        c.pieces.add(baseRing);

        const m = makeBuilding(b);
        m.userData.hoverLabel = `${b.type} — ${b.owner}`;
        m.position.set(slotPos.x, baseY + 0.018, slotPos.z);
        if (b.type === 'Sawmill') {
            c.lastSawmillPos = m.position.clone();
            c.sawmillPositions.push(m.position.clone());
        }
        if (m.userData.smokePuffs) {
            if (!c.smokePuffs) c.smokePuffs = [];
            c.smokePuffs.push(...m.userData.smokePuffs);
        }
        c.pieces.add(m);
    });

    // Bố trí linh hoạt theo số phe đang có mặt tại bãi trống (tính Warlord là 1 quân trong nhóm Chuột Đỏ để không lệch số đếm và không đè phe khác)
    const inFlight = factionName => (ctx.moveAnimations || [])
        .filter(a => a.toId === cs.id && a.faction === factionName)
        .reduce((sum, a) => sum + (a.count || 0), 0);
    const inFlightWarlord = (ctx.moveAnimations || [])
        .some(a => a.toId === cs.id && a.faction === 'LordOfTheHundreds' && a.includeWarlord);

    const warlordHere = !!cs.hasWarlord && !inFlightWarlord;
    const hundredsTotal = Math.max(0, (cs.hundreds + (cs.hasWarlord ? 1 : 0)) - inFlight('LordOfTheHundreds'));

    const presentGroups = [
        ['MarquiseCat', Math.max(0, cs.cat - inFlight('MarquiseCat'))],
        ['EyrieDynasty', Math.max(0, cs.eyrie - inFlight('EyrieDynasty'))],
        ['UndergroundDuchy', Math.max(0, cs.duchy - inFlight('UndergroundDuchy'))],
        ['LordOfTheHundreds', hundredsTotal],
        ['CorvidConspiracy', Math.max(0, cs.corvid - inFlight('CorvidConspiracy'))],
        ['LizardCult', Math.max(0, cs.lizard - inFlight('LizardCult'))],
        ['WoodlandAlliance', Math.max(0, (cs.alliance || 0) - inFlight('WoodlandAlliance'))],
        ['KeepersInIron', Math.max(0, (cs.keepers || 0) - inFlight('KeepersInIron'))]
    ].filter(([, cnt]) => cnt > 0);

    const presetOffsets = presentGroups.length === 1
        ? [[0.0, 0.0]]
        : presentGroups.length === 2
            ? [[-0.66, 0.10], [0.66, 0.10]]
            : [
                [-0.68, -0.32], [ 0.68, -0.32],
                [-0.68,  0.44], [ 0.68,  0.44],
                [ 0.00, -0.70], [ 0.00,  0.72]
            ];
    presentGroups.forEach(([faction, cnt], idx) => {
        const [ox, oz] = presetOffsets[idx % presetOffsets.length];
        addWarriors(c, cnt, faction, ox, oz, baseY, faction === 'LordOfTheHundreds' && warlordHere);
    });

    // Token Gỗ (Mèo)
    for (let i = 0; i < cs.wood; i++) {
        const customWood = ctx.tokenTemplates.get('Wood');
        const w = customWood
            ? customWood.clone(true)
            : new THREE.Mesh(
                new THREE.CylinderGeometry(0.12, 0.12, 0.11, 10),
                new THREE.MeshStandardMaterial({ color: 0x8b5a2b }));
        w.userData.hoverLabel = `Gỗ (Wood ×${cs.wood}) — Phe Mèo`;
        w.position.copy(c.pos).add(new THREE.Vector3(-0.88 + (i % 4) * 0.48, customWood ? baseY : baseY + 0.06 + Math.floor(i / 4) * 0.12, 0.92));
        w.castShadow = true;
        c.pieces.add(w);
    }

    // Token Keep (Mèo) — đặt ở rìa trên chính giữa để không đè ô xây bên trái (đế đá Keep rộng 1.61×1.47 nên vòng tròn cam cần scale 2.15 để ló rõ dưới chân thành)
    if (cs.keep) {
        const keepPos = c.pos.clone().add(new THREE.Vector3(0.0, baseY, -1.46));
        const keepRing = makeFactionRingBase('MarquiseCat', 2.15);
        keepRing.userData.hoverLabel = 'Pháo đài Keep — Phe Mèo (cấm phe khác đặt mảnh vào bãi)';
        keepRing.position.set(keepPos.x, baseY + 0.006, keepPos.z);
        c.pieces.add(keepRing);

        const customKeep = ctx.tokenTemplates.get('Keep');
        const keep = customKeep ? customKeep.clone(true) : makeMarquiseKeep();
        keep.scale.multiplyScalar(2.3);
        keep.userData.hoverLabel = 'Pháo đài Keep — Phe Mèo (cấm phe khác đặt mảnh vào bãi)';
        keep.position.set(keepPos.x, baseY + 0.018, keepPos.z);
        c.pieces.add(keep);
    }

    // Token Tunnel (Chuột Chũi) — gò đất & khung gỗ cửa hầm 3D đặt ở cung rìa dưới-trái
    if (cs.tunnel) {
        const tunnelPos = c.pos.clone().add(new THREE.Vector3(-1.16, baseY, 1.32));
        const tunnelRing = makeFactionRingBase('UndergroundDuchy', 1.02);
        tunnelRing.userData.hoverLabel = 'Hầm ngầm Tunnel — Chuột Chũi (kết nối trực tiếp tới Burrow)';
        tunnelRing.position.set(tunnelPos.x, baseY + 0.004, tunnelPos.z);
        c.pieces.add(tunnelRing);

        const tunnel = makeDuchyTunnel();
        tunnel.userData.hoverLabel = 'Hầm ngầm Tunnel — Chuột Chũi (kết nối trực tiếp tới Burrow)';
        tunnel.position.set(tunnelPos.x, baseY + 0.014, tunnelPos.z);
        c.pieces.add(tunnel);
    }

    // Token Mob (Chuột Đỏ) — đặt ở cung rìa dưới-phải, tách hẳn Plot (-0.14, 1.48) và biểu tượng chất bài (1.60, 1.72)
    if (cs.mob) {
        const customMob = ctx.tokenTemplates.get('Mob');
        const mobPos = new THREE.Vector3(0.90, baseY, 1.34);
        const mobRing = makeFactionRingBase('LordOfTheHundreds', 1.04);
        mobRing.userData.hoverLabel = 'Token Mob — Chuột Đỏ (tàn phá công trình/token địch đầu Birdsong)';
        mobRing.position.copy(c.pos).add(new THREE.Vector3(mobPos.x, baseY + 0.004, mobPos.z));
        c.pieces.add(mobRing);

        if (customMob) {
            const mob = customMob.clone(true);
            mob.userData.hoverLabel = 'Token Mob — Chuột Đỏ (tàn phá công trình/token địch đầu Birdsong)';
            mob.scale.multiplyScalar(1.4);
            mob.position.copy(c.pos).add(mobPos).setY(baseY + 0.014);
            c.pieces.add(mob);
        } else {
            const mob = makeHundredsMob();
            mob.userData.hoverLabel = 'Token Mob — Chuột Đỏ (tàn phá công trình/token địch đầu Birdsong)';
            mob.scale.multiplyScalar(1.36);
            mob.position.copy(c.pos).add(mobPos).setY(baseY + 0.014);
            if (mob.userData.mobFlames) {
                if (!c.mobFlames) c.mobFlames = [];
                c.mobFlames.push(...mob.userData.mobFlames);
            }
            c.pieces.add(mob);
        }
    }

    // Token Sympathy (Liên Minh) — đặt ở cung rìa trên-trái để không đụng Tunnel/Plot/Mob ở cung dưới
    if (cs.sympathy) {
        const symPos = new THREE.Vector3(-1.14, baseY, -1.36);
        const symRing = makeFactionRingBase('WoodlandAlliance', 0.90);
        symRing.userData.hoverLabel = 'Token Sympathy — Liên Minh (đi vào hoặc phá sẽ bị Outrage)';
        symRing.position.copy(c.pos).add(new THREE.Vector3(symPos.x, baseY + 0.004, symPos.z));
        c.pieces.add(symRing);

        const sym = new THREE.Group();
        const disc = new THREE.Mesh(
            new THREE.CylinderGeometry(0.24, 0.26, 0.07, 14),
            new THREE.MeshStandardMaterial({ color: 0x2e7d32, roughness: 0.65 }));
        disc.position.y = 0.035;
        disc.castShadow = true;
        const rim = new THREE.Mesh(
            new THREE.TorusGeometry(0.24, 0.025, 6, 16),
            new THREE.MeshStandardMaterial({ color: 0xa5d6a7, roughness: 0.5 }));
        rim.rotation.x = Math.PI / 2;
        rim.position.y = 0.07;
        const ico = makeLabel('✊', null, 0.36);
        ico.position.y = 0.28;
        sym.add(disc, rim, ico);
        sym.userData.hoverLabel = 'Token Sympathy — Liên Minh (đi vào hoặc phá sẽ bị Outrage)';
        sym.position.copy(c.pos).add(new THREE.Vector3(symPos.x, baseY + 0.014, symPos.z));
        c.pieces.add(sym);
    }

    // Di tích Relics (Lửng Mật)
    if (cs.relicsCount > 0) {
        for (let r = 0; r < Math.min(cs.relicsCount, 3); r++) {
            const relRing = makeFactionRingBase('KeepersInIron', 0.58);
            relRing.userData.hoverLabel = `Di tích cổ (Relic ×${cs.relicsCount}) — Lửng Mật (Delve & Recover)`;
            relRing.position.copy(c.pos).add(new THREE.Vector3(-1.32 + r * 0.34, baseY + 0.004, -0.92));
            c.pieces.add(relRing);

            const rel = new THREE.Group();
            const ped = new THREE.Mesh(
                new THREE.CylinderGeometry(0.14, 0.17, 0.14, 6),
                new THREE.MeshStandardMaterial({ color: 0x607d8b, roughness: 0.75, flatShading: true }));
            ped.position.y = 0.07;
            const gem = new THREE.Mesh(
                new THREE.OctahedronGeometry(0.10, 0),
                new THREE.MeshStandardMaterial({ color: 0xf2c14e, metalness: 0.5, roughness: 0.35, flatShading: true }));
            gem.position.y = 0.22;
            ped.castShadow = gem.castShadow = true;
            rel.add(ped, gem);
            rel.userData.hoverLabel = `Di tích cổ (Relic ×${cs.relicsCount}) — Lửng Mật (Delve & Recover)`;
            rel.position.copy(c.pos).add(new THREE.Vector3(-1.32 + r * 0.34, baseY + 0.014, -0.92));
            c.pieces.add(rel);
        }
    }

    // Trang bị phế tích Ruin trên bãi trống (nếu bãi đó không dùng RuinTile riêng ở ô slot)
    if (cs.ruinItems > 0 && !c.ruinTile) {
        const crate = new THREE.Mesh(
            new THREE.BoxGeometry(0.26, 0.22, 0.26),
            new THREE.MeshStandardMaterial({ color: 0xd4af37, metalness: 0.35, roughness: 0.5 }));
        crate.position.copy(c.pos).add(new THREE.Vector3(0, baseY + 0.11, 0.92));
        crate.castShadow = true;
        c.pieces.add(crate);
    }

    // Mô hình Plot 3D của Tộc Quạ — đặt ở cung rìa dưới-giữa, cách đều Tunnel (-1.16, 1.32) và Mob (0.90, 1.34)
    if (cs.plots && cs.plots.length > 0) {
        const p = cs.plots[0];
        const plot3d = makeCorvidPlot3D(p);
        plot3d.position.copy(c.pos).add(new THREE.Vector3(-0.14, baseY + 0.01, 1.48));
        plot3d.scale.setScalar(1.16);
        c.pieces.add(plot3d);
    }
}

function addWarriors(c, count, faction, xOffset, zOffset, baseY, includeWarlord = false) {
    if (!count) return;
    const clearingId = c.mesh?.userData?.clearingId ?? 0;
    const shown = Math.min(count, 3);
    const triOffsets = shown === 1
        ? [[0, 0]]
        : shown === 2
            ? [[-0.19, 0], [0.19, 0]]
            : [[-0.20, -0.13], [0.20, -0.13], [0.0, 0.16]];
    for (let i = 0; i < shown; i++) {
        const isWarlordFig = includeWarlord && i === 0;
        const m = isWarlordFig ? makeWarlord() : makeWarrior(faction, i, clearingId);
        m.userData.hoverLabel = isWarlordFig
            ? `Tướng Warlord — Chuột Đỏ (Tổng ×${count})`
            : `Quân ${faction} (×${count})`;
        const [spreadX, spreadZ] = triOffsets[i];
        m.position.copy(c.pos).add(new THREE.Vector3(
            xOffset + spreadX,
            baseY,
            zOffset + spreadZ
        ));
        c.pieces.add(m);
    }
    const label = makeLabel(`×${count}`, FACTION_COLORS[faction], 0.78);
    label.position.copy(c.pos).add(new THREE.Vector3(xOffset, baseY + 0.92, zOffset));
    c.pieces.add(label);
}

function makeWarrior(faction, index = 0, clearingId = 0) {
    const variants = ctx.factionTemplates.get(faction);
    if (variants && variants.length > 0) {
        const variantIdx = Math.abs(clearingId * 7 + index * 3) % variants.length;
        const m = variants[variantIdx].clone(true);
        m.rotation.y = ((index % 3) - 1) * 0.14;
        return m;
    }

    if (ctx.warriorTemplate) {
        const m = ctx.warriorTemplate.clone(true);
        m.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); o.material.color.set(FACTION_COLORS[faction]); } });
        return m;
    }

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

function updateWorkshopSmoke(t) {
    if (!ctx || !ctx.smokePuffs || ctx.smokePuffs.length === 0) return;
    for (const puff of ctx.smokePuffs) {
        const d = puff.userData;
        const cycle = (t * 0.42 + d.phase) % 1;
        puff.position.y = d.baseY + cycle * 0.32;
        puff.position.x = d.baseX + Math.sin(t * 2.2 + d.phase * 6.28) * 0.03;
        puff.scale.setScalar(0.75 + cycle * 0.75);
        puff.material.opacity = (1 - cycle) * 0.62;
    }
}

function makeMarquiseKeep() {
    const keep = new THREE.Group();

    const stoneDarkMat = new THREE.MeshStandardMaterial({ color: 0x7b746b, roughness: 0.92, flatShading: true });
    const stoneWallMat = new THREE.MeshStandardMaterial({ color: 0xb7aea0, roughness: 0.88, flatShading: true });
    const plasterMat = new THREE.MeshStandardMaterial({ color: 0xdfd2ba, roughness: 0.86, flatShading: true });
    const woodMat = new THREE.MeshStandardMaterial({ color: 0x5c361d, roughness: 0.9, flatShading: true });
    const doorMat = new THREE.MeshStandardMaterial({ color: 0x3e2211, roughness: 0.92, flatShading: true });
    const roofMat = new THREE.MeshStandardMaterial({ color: 0xd96524, roughness: 0.72, flatShading: true });
    const roofDarkMat = new THREE.MeshStandardMaterial({ color: 0xa64414, roughness: 0.78, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xf2c14e, roughness: 0.42, metalness: 0.35, flatShading: true });

    const addPart = (geo, mat, x, y, z, rx = 0, ry = 0, rz = 0) => {
        const m = new THREE.Mesh(geo, mat);
        m.position.set(x, y, z);
        if (rx) m.rotation.x = rx;
        if (ry) m.rotation.y = ry;
        if (rz) m.rotation.z = rz;
        m.castShadow = true;
        m.receiveShadow = true;
        keep.add(m);
        return m;
    };

    // 1. Nền đá vững chắc
    addPart(new THREE.BoxGeometry(0.66, 0.07, 0.60), stoneDarkMat, 0, 0.035, 0);

    // 2. Tường thành bao quanh & răng cưa (battlements)
    addPart(new THREE.BoxGeometry(0.52, 0.25, 0.46), stoneWallMat, 0, 0.19, 0);
    const merlonGeo = new THREE.BoxGeometry(0.075, 0.065, 0.065);
    const merlonPositions = [
        [-0.14, 0.21], [0.14, 0.21],
        [-0.14, -0.21], [0, -0.21], [0.14, -0.21],
        [-0.24, -0.08], [-0.24, 0.08],
        [0.24, -0.08], [0.24, 0.08]
    ];
    for (const [mx, mz] of merlonPositions) {
        addPart(merlonGeo, stoneWallMat, mx, 0.345, mz);
    }

    // 3. 4 tháp canh góc có mái nhọn cam đặc trưng của tộc Mèo
    const turretGeo = new THREE.CylinderGeometry(0.078, 0.092, 0.38, 6);
    const turretTrimGeo = new THREE.CylinderGeometry(0.096, 0.086, 0.04, 6);
    const turretRoofGeo = new THREE.ConeGeometry(0.11, 0.16, 6);
    const corners = [
        [-0.24, -0.20], [0.24, -0.20],
        [-0.24, 0.20], [0.24, 0.20]
    ];
    for (const [cx, cz] of corners) {
        addPart(turretGeo, stoneWallMat, cx, 0.26, cz);
        addPart(turretTrimGeo, woodMat, cx, 0.45, cz);
        addPart(turretRoofGeo, roofDarkMat, cx, 0.55, cz);
    }

    // 4. Tháp chính (Donjon) ở trung tâm với tầng trên khung gỗ + mái dốc lớn
    addPart(new THREE.BoxGeometry(0.26, 0.40, 0.26), stoneWallMat, 0, 0.36, -0.01);
    addPart(new THREE.BoxGeometry(0.28, 0.15, 0.28), plasterMat, 0, 0.61, -0.01);
    // Dầm gỗ trang trí quanh tầng trên
    addPart(new THREE.BoxGeometry(0.295, 0.032, 0.295), woodMat, 0, 0.54, -0.01);
    addPart(new THREE.BoxGeometry(0.295, 0.032, 0.295), woodMat, 0, 0.68, -0.01);
    // Mái chóp chính màu cam Marquise
    addPart(new THREE.ConeGeometry(0.24, 0.28, 4), roofMat, 0, 0.83, -0.01, 0, Math.PI / 4, 0);

    // 5. Cột cờ vàng + lá cờ cam tung bay trên đỉnh lâu đài
    addPart(new THREE.CylinderGeometry(0.012, 0.014, 0.22, 6), goldMat, 0, 1.05, -0.01);
    addPart(new THREE.SphereGeometry(0.022, 6, 5), goldMat, 0, 1.16, -0.01);
    addPart(new THREE.BoxGeometry(0.13, 0.065, 0.014), roofMat, 0.068, 1.10, -0.01, 0, 0.15, 0);

    // 6. Cổng thành phía trước (mặt Nam) kèm khung gỗ, cửa đôi & khiên huy hiệu Mèo
    addPart(new THREE.BoxGeometry(0.16, 0.20, 0.06), woodMat, 0, 0.165, 0.225);
    addPart(new THREE.BoxGeometry(0.11, 0.155, 0.07), doorMat, 0, 0.145, 0.23);
    addPart(new THREE.CylinderGeometry(0.042, 0.042, 0.025, 6), goldMat, 0, 0.30, 0.242, Math.PI / 2, 0, 0);
    addPart(new THREE.CylinderGeometry(0.028, 0.028, 0.03, 6), roofMat, 0, 0.30, 0.246, Math.PI / 2, 0, 0);

    keep.scale.setScalar(1.06);
    return keep;
}

function makeCatBuilding(type) {
    const g = new THREE.Group();
    const woodMat = new THREE.MeshStandardMaterial({ color: 0x6b3e1e, roughness: 0.9, flatShading: true });
    const plankMat = new THREE.MeshStandardMaterial({ color: 0x9c6234, roughness: 0.86, flatShading: true });
    const plasterMat = new THREE.MeshStandardMaterial({ color: 0xe2d4bc, roughness: 0.85, flatShading: true });
    const roofMat = new THREE.MeshStandardMaterial({ color: 0xd96524, roughness: 0.74, flatShading: true });
    const roofAltMat = new THREE.MeshStandardMaterial({ color: 0xc2541a, roughness: 0.78, flatShading: true });
    const metalMat = new THREE.MeshStandardMaterial({ color: 0xb0bac2, roughness: 0.45, metalness: 0.45, flatShading: true });
    const ironMat = new THREE.MeshStandardMaterial({ color: 0x353940, roughness: 0.65, metalness: 0.35, flatShading: true });
    const brickMat = new THREE.MeshStandardMaterial({ color: 0x8f432c, roughness: 0.88, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xf2c14e, roughness: 0.45, metalness: 0.35, flatShading: true });

    const addPart = (geo, mat, x, y, z, rx = 0, ry = 0, rz = 0) => {
        const m = new THREE.Mesh(geo, mat);
        m.position.set(x, y, z);
        if (rx) m.rotation.x = rx;
        if (ry) m.rotation.y = ry;
        if (rz) m.rotation.z = rz;
        m.castShadow = true;
        m.receiveShadow = true;
        g.add(m);
        return m;
    };

    if (type === 'Sawmill') {
        // Xưởng cưa Sawmill (Hình mẫu): Nhà vách gỗ cam mái vàng ở phía sau + Đống khúc gỗ bên phải + Bàn cưa đĩa răng cưa lớn phía trước
        const shedWallMat = new THREE.MeshStandardMaterial({ color: 0xe26a2c, roughness: 0.82, flatShading: true });
        const strawRoofMat = new THREE.MeshStandardMaterial({ color: 0xebd066, roughness: 0.78, flatShading: true });
        const winFrameMat = new THREE.MeshStandardMaterial({ color: 0xf4eee0, roughness: 0.65 });
        const logMat = new THREE.MeshStandardMaterial({ color: 0xc98a4a, roughness: 0.86, flatShading: true });
        const sawSteelMat = new THREE.MeshStandardMaterial({ color: 0x9aa4ae, metalness: 0.52, roughness: 0.36, flatShading: true });

        // 1. Nhà kho gỗ cam phía sau-trái
        addPart(new THREE.BoxGeometry(0.22, 0.23, 0.20), shedWallMat, -0.07, 0.115, -0.09);
        // Mái dốc 2 mái màu vàng rơm
        addPart(new THREE.BoxGeometry(0.16, 0.032, 0.24), strawRoofMat, -0.125, 0.265, -0.09, 0, 0, 0.56);
        addPart(new THREE.BoxGeometry(0.16, 0.032, 0.24), strawRoofMat, -0.015, 0.265, -0.09, 0, 0, -0.56);
        // Cửa sổ khung trắng ở mặt hông trái
        addPart(new THREE.BoxGeometry(0.025, 0.095, 0.085), winFrameMat, -0.18, 0.125, -0.09);
        addPart(new THREE.BoxGeometry(0.03, 0.065, 0.055), ironMat, -0.183, 0.125, -0.09);

        // 2. Đống khúc gỗ xếp chồng bên hông phải nhà kho
        const logSpots = [
            [0.08, 0.035], [0.15, 0.035],
            [0.08, 0.095], [0.15, 0.095],
            [0.115, 0.155]
        ];
        for (const [lx, ly] of logSpots) {
            addPart(new THREE.CylinderGeometry(0.032, 0.032, 0.17, 7), logMat, lx, ly, -0.09, Math.PI / 2, 0, 0);
        }

        // 3. Bàn cưa gỗ phía trước & lưỡi cưa đĩa thép răng cưa lớn nằm trên mặt bàn
        addPart(new THREE.BoxGeometry(0.36, 0.035, 0.22), plankMat, 0.03, 0.11, 0.12);
        for (const [tx, tz] of [[-0.12, 0.03], [0.18, 0.03], [-0.12, 0.21], [0.18, 0.21]]) {
            addPart(new THREE.BoxGeometry(0.04, 0.10, 0.04), woodMat, tx, 0.05, tz);
        }
        // Lưỡi cưa tròn có 12 răng cưa nhọn quanh mép và trục tròn đen ở tâm
        const sawGroup = new THREE.Group();
        sawGroup.position.set(0.03, 0.145, 0.12);
        sawGroup.rotation.x = 0.08;
        const sawDisc = new THREE.Mesh(new THREE.CylinderGeometry(0.135, 0.135, 0.018, 16), sawSteelMat);
        sawDisc.castShadow = true;
        const sawHub = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.035, 0.026, 10), ironMat);
        sawGroup.add(sawDisc, sawHub);
        for (let t = 0; t < 12; t++) {
            const a = (t / 12) * Math.PI * 2;
            const tooth = new THREE.Mesh(new THREE.ConeGeometry(0.026, 0.05, 4), sawSteelMat);
            tooth.position.set(Math.cos(a) * 0.14, 0, Math.sin(a) * 0.14);
            tooth.rotation.z = -Math.PI / 2;
            tooth.rotation.y = -a + 0.28;
            sawGroup.add(tooth);
        }
        g.add(sawGroup);
    } else if (type === 'Workshop') {
        // Nhà xưởng vách kem + khung gỗ
        addPart(new THREE.BoxGeometry(0.46, 0.05, 0.42), ironMat, 0, 0.025, 0);
        addPart(new THREE.BoxGeometry(0.38, 0.24, 0.34), plasterMat, -0.02, 0.16, 0);
        addPart(new THREE.BoxGeometry(0.40, 0.035, 0.36), woodMat, -0.02, 0.27, 0);
        // Mái chóp xưởng chế tạo
        addPart(new THREE.ConeGeometry(0.30, 0.20, 4), roofAltMat, -0.02, 0.38, 0, 0, Math.PI / 4, 0);
        // Ống khói gạch cao đặc trưng + khói bay nhẹ
        addPart(new THREE.BoxGeometry(0.09, 0.30, 0.09), brickMat, 0.13, 0.36, -0.09);
        addPart(new THREE.BoxGeometry(0.11, 0.03, 0.11), ironMat, 0.13, 0.51, -0.09);
        const smokePuffs = [];
        for (let s = 0; s < 3; s++) {
            const sMat = new THREE.MeshStandardMaterial({
                color: 0xd8dee4,
                roughness: 1.0,
                transparent: true,
                opacity: 0.55,
                flatShading: true
            });
            const puff = new THREE.Mesh(new THREE.DodecahedronGeometry(0.048, 0), sMat);
            puff.position.set(0.13, 0.56 + s * 0.10, -0.09);
            puff.userData = { baseX: 0.13, baseY: 0.56, baseZ: -0.09, phase: s * 0.33 };
            g.add(puff);
            smokePuffs.push(puff);
        }
        g.userData.smokePuffs = smokePuffs;
        // Đe rèn & bánh răng vàng trước cửa
        addPart(new THREE.BoxGeometry(0.09, 0.07, 0.06), ironMat, 0.06, 0.08, 0.21);
        addPart(new THREE.CylinderGeometry(0.045, 0.045, 0.02, 8), goldMat, -0.10, 0.16, 0.175, Math.PI / 2, 0, 0);
    } else {
        // Recruiter (Hình 1): Quầy gỗ mái bạt vàng bên trái + Bàn giấy tờ bên phải + Mèo mặc áo tím đứng sau bàn + Cờ hiệu bắt tay lớn phía trên
        const boothMat = new THREE.MeshStandardMaterial({ color: 0x5c3921, roughness: 0.9, flatShading: true });
        const awningMat = new THREE.MeshStandardMaterial({ color: 0xe6c144, roughness: 0.72, flatShading: true });
        const deskMat = new THREE.MeshStandardMaterial({ color: 0xd69658, roughness: 0.8, flatShading: true });
        const paperMat = new THREE.MeshStandardMaterial({ color: 0xf7f1e1, roughness: 0.75 });
        const catFurMat = new THREE.MeshStandardMaterial({ color: 0xe3c696, roughness: 0.78, flatShading: true });
        const catEarMat = new THREE.MeshStandardMaterial({ color: 0xc2935c, roughness: 0.82, flatShading: true });
        const tunicMat = new THREE.MeshStandardMaterial({ color: 0x9b6884, roughness: 0.82, flatShading: true });

        // 1. Chòi gỗ nhỏ mái vàng bên trái
        addPart(new THREE.BoxGeometry(0.20, 0.20, 0.18), boothMat, -0.15, 0.10, 0.04);
        addPart(new THREE.BoxGeometry(0.12, 0.14, 0.03), ironMat, -0.15, 0.08, 0.125);
        for (const px of [-0.24, -0.06]) {
            addPart(new THREE.BoxGeometry(0.025, 0.22, 0.025), woodMat, px, 0.11, 0.13);
        }
        addPart(new THREE.BoxGeometry(0.24, 0.032, 0.24), awningMat, -0.15, 0.225, 0.06, 0.28, 0, 0);

        // 2. Bàn tuyển quân bằng gỗ có giấy tờ & lọ mực ở phía trước-phải
        addPart(new THREE.BoxGeometry(0.26, 0.11, 0.16), deskMat, 0.12, 0.06, 0.09, 0, -0.22, 0);
        addPart(new THREE.BoxGeometry(0.27, 0.022, 0.17), plankMat, 0.12, 0.115, 0.09, 0, -0.22, 0);
        addPart(new THREE.BoxGeometry(0.065, 0.008, 0.085), paperMat, 0.07, 0.13, 0.09, 0, 0.12, 0);
        addPart(new THREE.BoxGeometry(0.055, 0.008, 0.075), paperMat, 0.17, 0.13, 0.08, 0, -0.38, 0);
        addPart(new THREE.CylinderGeometry(0.015, 0.018, 0.024, 6), ironMat, 0.12, 0.138, 0.11);

        // 3. Chú Mèo tuyển quân mặc áo tím đứng phía sau bàn
        const catBody = addPart(new THREE.CylinderGeometry(0.052, 0.068, 0.13, 7), tunicMat, 0.10, 0.15, -0.02);
        catBody.rotation.y = -0.22;
        addPart(new THREE.SphereGeometry(0.058, 8, 7), catFurMat, 0.10, 0.255, -0.015);
        for (const s of [-1, 1]) {
            addPart(new THREE.ConeGeometry(0.022, 0.052, 4), catEarMat, 0.10 + s * 0.036, 0.31, -0.015, 0, 0, -s * 0.18);
            addPart(new THREE.CylinderGeometry(0.018, 0.015, 0.09, 6), tunicMat, 0.10 + s * 0.055, 0.16, 0.03, 0.85, 0, -s * 0.25);
        }
        addPart(new THREE.BoxGeometry(0.016, 0.012, 0.016), ironMat, 0.10, 0.25, 0.042);

        // 4. Cột gỗ & Bảng cờ lớn hình hai bàn tay mèo bắt nhau phía trên
        addPart(new THREE.CylinderGeometry(0.015, 0.018, 0.36, 6), woodMat, -0.01, 0.26, -0.11, -0.25, 0, 0.16);
        const bannerFrame = new THREE.Mesh(new THREE.BoxGeometry(0.38, 0.30, 0.026), woodMat);
        bannerFrame.position.set(-0.04, 0.48, -0.14);
        bannerFrame.rotation.set(-0.46, 0.18, 0.16);
        bannerFrame.castShadow = true;

        const bannerArt = new THREE.Mesh(
            new THREE.PlaneGeometry(0.35, 0.27),
            getCatRecruitBannerMaterial());
        bannerArt.position.set(0, 0, 0.015);
        bannerFrame.add(bannerArt);
        g.add(bannerFrame);
    }
    return g;
}

function getCatRecruitBannerMaterial() {
    if (!ctx) {
        return new THREE.MeshBasicMaterial({ color: 0xf0923b });
    }
    const cacheKey = 'cat-recruit-handshake-banner';
    let mat = ctx.labelMaterialCache?.get(cacheKey);
    if (!mat) {
        const W = 256, H = 200;
        const canvas = document.createElement('canvas');
        canvas.width = W;
        canvas.height = H;
        const c2 = canvas.getContext('2d');

        // Nền chia chéo kem ấm & cam Marquise với vệt cọ đỏ cam ở giữa
        c2.fillStyle = '#f3d4a6';
        c2.fillRect(0, 0, W, H);
        c2.fillStyle = '#ec9040';
        c2.beginPath();
        c2.moveTo(W, 0); c2.lineTo(W, H); c2.lineTo(0, H);
        c2.closePath();
        c2.fill();

        c2.fillStyle = '#d9531e';
        c2.beginPath();
        c2.ellipse(128, 100, 74, 54, -0.2, 0, Math.PI * 2);
        c2.fill();

        // Viền đen đậm quanh tấm cờ
        c2.strokeStyle = '#1b110a';
        c2.lineWidth = 10;
        c2.strokeRect(5, 5, W - 10, H - 10);

        // Hai bàn tay mèo bắt tay nhau ở chính giữa
        c2.lineWidth = 6;
        c2.lineJoin = 'round';
        c2.strokeStyle = '#1b110a';

        // Tay trái (kem sáng)
        c2.fillStyle = '#f0dec1';
        c2.beginPath();
        c2.moveTo(30, 86);
        c2.lineTo(108, 70);
        c2.quadraticCurveTo(132, 68, 142, 88);
        c2.lineTo(116, 118);
        c2.lineTo(30, 116);
        c2.closePath();
        c2.fill();
        c2.stroke();

        // Tay phải (xám nâu ấm) & các ngón tay đan vào nhau
        c2.fillStyle = '#9c8678';
        c2.beginPath();
        c2.moveTo(226, 76);
        c2.lineTo(156, 56);
        c2.quadraticCurveTo(134, 56, 126, 78);
        c2.lineTo(102, 114);
        c2.quadraticCurveTo(112, 146, 152, 142);
        c2.lineTo(226, 108);
        c2.closePath();
        c2.fill();
        c2.stroke();

        // Đường chia ngón tay bắt chặt
        for (let f = 0; f < 3; f++) {
            c2.beginPath();
            c2.arc(136 - f * 12, 112 + f * 9, 9, 0, Math.PI * 2);
            c2.fillStyle = '#b49e8e';
            c2.fill();
            c2.stroke();
        }

        const tex = new THREE.CanvasTexture(canvas);
        tex.colorSpace = THREE.SRGBColorSpace;
        tex.userData = { shared: true };
        mat = new THREE.MeshBasicMaterial({ map: tex, toneMapped: false });
        mat.userData = { shared: true };
        ctx.labelMaterialCache?.set(cacheKey, mat);
    }
    return mat;
}

function makeDuchyTunnel() {
    const g = new THREE.Group();
    const moundMat = new THREE.MeshStandardMaterial({ color: 0x9b7a68, roughness: 0.94, flatShading: true });
    const dirtDarkMat = new THREE.MeshStandardMaterial({ color: 0x6b4c3d, roughness: 0.96, flatShading: true });
    const caveMat = new THREE.MeshBasicMaterial({ color: 0x070505 });
    const timberMat = new THREE.MeshStandardMaterial({ color: 0x734520, roughness: 0.88, flatShading: true });
    const braceMat = new THREE.MeshStandardMaterial({ color: 0x543115, roughness: 0.9, flatShading: true });

    // Gò đất hình móng ngựa bao quanh phía sau và hai bên, chừa rỗng hoàn toàn mặt trước để lộ hố hang sâu
    const backMound = new THREE.Mesh(new THREE.DodecahedronGeometry(0.28, 0), moundMat);
    backMound.scale.set(1.25, 0.88, 0.68);
    backMound.position.set(0, 0.16, -0.15);
    backMound.castShadow = backMound.receiveShadow = true;
    g.add(backMound);

    for (const s of [-1, 1]) {
        const sideWall = new THREE.Mesh(new THREE.DodecahedronGeometry(0.18, 0), moundMat);
        sideWall.scale.set(0.78, 0.92, 1.15);
        sideWall.position.set(s * 0.23, 0.13, 0.02);
        sideWall.castShadow = sideWall.receiveShadow = true;
        g.add(sideWall);
    }

    const clods = [
        [-0.28, 0.07,  0.10, 0.08],
        [ 0.28, 0.07,  0.10, 0.08],
        [-0.19, 0.26, -0.14, 0.08],
        [ 0.19, 0.25, -0.14, 0.08],
        [ 0.00, 0.30, -0.18, 0.09]
    ];
    for (const [cx, cy, cz, cr] of clods) {
        const clod = new THREE.Mesh(new THREE.DodecahedronGeometry(cr, 0), dirtDarkMat);
        clod.position.set(cx, cy, cz);
        clod.castShadow = clod.receiveShadow = true;
        g.add(clod);
    }

    // Hố hang tối sâu thẳm nhìn rõ từ góc camera trên cao, thông thẳng vào lòng đất dưới vòm gỗ
    const pitFloor = new THREE.Mesh(new THREE.CylinderGeometry(0.20, 0.17, 0.03, 14), caveMat);
    pitFloor.scale.set(1.02, 1.0, 1.12);
    pitFloor.position.set(0, 0.022, 0.07);
    const pitBack = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.24, 0.14), caveMat);
    pitBack.position.set(0, 0.12, -0.01);
    const pitRoof = new THREE.Mesh(new THREE.BoxGeometry(0.34, 0.05, 0.20), moundMat);
    pitRoof.position.set(0, 0.26, -0.04);
    pitRoof.rotation.x = 0.24;
    pitRoof.castShadow = true;
    g.add(pitFloor, pitBack, pitRoof);

    // Khung cửa hầm thợ mỏ bằng gỗ (2 cột đứng hơi chụm + xà ngang trên + 2 thanh chống góc)
    const portal = new THREE.Group();
    portal.position.set(0, 0, 0.18);

    for (const s of [-1, 1]) {
        const post = new THREE.Mesh(new THREE.BoxGeometry(0.052, 0.26, 0.052), timberMat);
        post.position.set(s * 0.175, 0.13, 0);
        post.rotation.z = s * 0.08;
        post.castShadow = true;

        const brace = new THREE.Mesh(new THREE.BoxGeometry(0.034, 0.11, 0.038), braceMat);
        brace.position.set(s * 0.125, 0.205, 0);
        brace.rotation.z = s * -0.78;
        portal.add(post, brace);
    }

    const lintel = new THREE.Mesh(new THREE.BoxGeometry(0.41, 0.052, 0.062), timberMat);
    lintel.position.set(0, 0.26, 0);
    lintel.castShadow = true;
    portal.add(lintel);

    g.add(portal);
    return g;
}

function makeDuchyBuilding(type) {
    const g = new THREE.Group();
    const stoneDarkMat = new THREE.MeshStandardMaterial({ color: 0x6b5d52, roughness: 0.92, flatShading: true });
    const stoneMat = new THREE.MeshStandardMaterial({ color: 0x9c8b7a, roughness: 0.88, flatShading: true });
    const woodMat = new THREE.MeshStandardMaterial({ color: 0x5c3820, roughness: 0.9, flatShading: true });
    const tanMat = new THREE.MeshStandardMaterial({ color: 0xc8955d, roughness: 0.82, flatShading: true });
    const creamMat = new THREE.MeshStandardMaterial({ color: 0xefe1c6, roughness: 0.85, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xf2c14e, roughness: 0.42, metalness: 0.38, flatShading: true });
    const doorMat = new THREE.MeshStandardMaterial({ color: 0x2c1b10, roughness: 0.94, flatShading: true });

    const addPart = (geo, mat, x, y, z, rx = 0, ry = 0, rz = 0) => {
        const m = new THREE.Mesh(geo, mat);
        m.position.set(x, y, z);
        if (rx) m.rotation.x = rx;
        if (ry) m.rotation.y = ry;
        if (rz) m.rotation.z = rz;
        m.castShadow = true;
        m.receiveShadow = true;
        g.add(m);
        return m;
    };

    if (type === 'Citadel') {
        // Thành trì Citadel Chuột Chũi (Hình 2): Gò đất đá bên dưới + 2 tháp tròn đá vàng nâu có lỗ châu mai, chóp đất tối & cờ đỏ cam rủ xuống
        const mudTopMat = new THREE.MeshStandardMaterial({ color: 0x574038, roughness: 0.94, flatShading: true });
        const moundMat = new THREE.MeshStandardMaterial({ color: 0x8d6e5e, roughness: 0.95, flatShading: true });
        const clodMat = new THREE.MeshStandardMaterial({ color: 0x6b4e40, roughness: 0.95, flatShading: true });
        const towerMat = new THREE.MeshStandardMaterial({ color: 0xc99258, roughness: 0.84, flatShading: true });
        const bannerMat = new THREE.MeshStandardMaterial({ color: 0xd45b38, roughness: 0.72, flatShading: true });

        // Gò đất rộng & các cục đất nhỏ quanh chân thành
        addPart(new THREE.CylinderGeometry(0.28, 0.34, 0.08, 10), moundMat, 0, 0.04, 0);
        for (const [mx, mz, mr] of [[-0.26, 0.08, 0.065], [-0.04, 0.27, 0.07], [0.22, 0.18, 0.07], [0.27, -0.08, 0.06], [-0.20, -0.20, 0.07]]) {
            addPart(new THREE.DodecahedronGeometry(mr, 0), clodMat, mx, 0.05, mz);
        }

        // Helper dựng tháp tròn có đỉnh đất tối, răng cưa merlon & cờ rủ mặt trước
        const buildRoundTower = (tx, tz, rad, height) => {
            addPart(new THREE.CylinderGeometry(rad, rad * 1.06, height, 10), towerMat, tx, 0.06 + height / 2, tz);
            const topY = 0.06 + height;
            addPart(new THREE.CylinderGeometry(rad * 0.96, rad * 0.96, 0.04, 10), mudTopMat, tx, topY + 0.015, tz);
            for (let m = 0; m < 5; m++) {
                const ang = (m / 5) * Math.PI * 2 + 0.25;
                const mx = tx + Math.cos(ang) * (rad * 0.82);
                const mz = tz + Math.sin(ang) * (rad * 0.82);
                addPart(new THREE.BoxGeometry(0.058, 0.065, 0.058), mudTopMat, mx, topY + 0.045, mz, 0, -ang, 0);
                addPart(new THREE.BoxGeometry(0.052, 0.025, 0.052), towerMat, mx, topY + 0.085, mz, 0, -ang, 0);
            }
            // Cờ hiệu đỏ cam rủ xuống phía trước tháp
            addPart(new THREE.BoxGeometry(0.045, 0.095, 0.016), bannerMat, tx, topY - 0.02, tz + rad + 0.005);
        };

        // Tháp trái cao hơn & tháp phải thấp hơn nằm cạnh nhau
        buildRoundTower(-0.11, -0.02, 0.14, 0.34);
        buildRoundTower( 0.13,  0.03, 0.12, 0.25);

        // Cửa sổ khung gỗ nhỏ trên tháp trái
        addPart(new THREE.BoxGeometry(0.075, 0.075, 0.03), woodMat, -0.11, 0.25, 0.12);
        addPart(new THREE.BoxGeometry(0.045, 0.050, 0.035), doorMat, -0.11, 0.25, 0.124);

        // Cổng hầm gỗ tối nằm giữa 2 tháp ở phía trước
        addPart(new THREE.BoxGeometry(0.13, 0.14, 0.05), woodMat, 0.01, 0.12, 0.14);
        addPart(new THREE.BoxGeometry(0.08, 0.11, 0.06), doorMat, 0.01, 0.105, 0.145);
    } else {
        // Market: Cửa hàng vòm đá Chuột Chũi với mái bạt caro đỏ-cam, quầy gỗ, thùng hàng & chú Chuột Chũi đứng bán bên trong
        const boulderMat = new THREE.MeshStandardMaterial({ color: 0x8b766c, roughness: 0.94, flatShading: true });
        const rockDarkMat = new THREE.MeshStandardMaterial({ color: 0x67544b, roughness: 0.95, flatShading: true });
        const cavityMat = new THREE.MeshBasicMaterial({ color: 0x0f0a08 });
        const moleFurMat = new THREE.MeshStandardMaterial({ color: 0x6e6664, roughness: 0.84, flatShading: true });
        const moleShirtMat = new THREE.MeshStandardMaterial({ color: 0xc95a3f, roughness: 0.8, flatShading: true });
        const glassesMat = new THREE.MeshStandardMaterial({ color: 0xf7f0e0, roughness: 0.35 });
        const noseMat = new THREE.MeshStandardMaterial({ color: 0xe6948c, roughness: 0.6 });
        const counterMat = new THREE.MeshStandardMaterial({ color: 0x946134, roughness: 0.86, flatShading: true });

        // 1. Khối đá vòm lớn tạo thành cửa hàng hang đá
        const dome = addPart(new THREE.DodecahedronGeometry(0.28, 0), boulderMat, 0.02, 0.17, -0.02);
        dome.scale.set(1.12, 0.92, 0.98);
        addPart(new THREE.DodecahedronGeometry(0.11, 0), rockDarkMat, -0.22, 0.08, -0.08);
        addPart(new THREE.DodecahedronGeometry(0.10, 0), rockDarkMat, 0.24, 0.09, -0.06);

        // 2. Khoang cửa sổ tối phía trước & bệ quầy gỗ
        addPart(new THREE.BoxGeometry(0.28, 0.19, 0.08), cavityMat, 0.02, 0.17, 0.15);
        addPart(new THREE.BoxGeometry(0.32, 0.045, 0.09), counterMat, 0.02, 0.085, 0.19);
        addPart(new THREE.BoxGeometry(0.30, 0.075, 0.08), rockDarkMat, 0.02, 0.04, 0.18);

        // 3. Thùng gỗ hàng hóa đặt bên trái trước cửa hàng
        addPart(new THREE.CylinderGeometry(0.065, 0.058, 0.13, 8), woodMat, -0.21, 0.065, 0.14);
        addPart(new THREE.CylinderGeometry(0.055, 0.055, 0.015, 8), tanMat, -0.21, 0.132, 0.14);

        // 4. Chú Chuột Chũi bán hàng áo đỏ đứng sau quầy trong khoang tối
        addPart(new THREE.CylinderGeometry(0.058, 0.072, 0.11, 7), moleShirtMat, 0.02, 0.14, 0.135);
        addPart(new THREE.SphereGeometry(0.052, 8, 7), moleFurMat, 0.02, 0.225, 0.145);
        for (const s of [-1, 1]) {
            addPart(new THREE.CylinderGeometry(0.018, 0.018, 0.012, 8), glassesMat, 0.02 + s * 0.02, 0.238, 0.19, Math.PI / 2, 0, 0);
            addPart(new THREE.CylinderGeometry(0.016, 0.014, 0.07, 6), moleShirtMat, 0.02 + s * 0.052, 0.14, 0.16, 0.65, 0, 0);
        }
        addPart(new THREE.SphereGeometry(0.014, 6, 5), noseMat, 0.02, 0.218, 0.196);

        // 5. Mái bạt sọc caro đỏ-cam-vàng phủ phía trên cửa sổ
        const awning = new THREE.Mesh(
            new THREE.BoxGeometry(0.36, 0.024, 0.18),
            getDuchyMarketAwningMaterial());
        awning.position.set(0.02, 0.285, 0.15);
        awning.rotation.x = 0.42;
        awning.castShadow = true;
        g.add(awning);
    }
    return g;
}

function getDuchyMarketAwningMaterial() {
    if (!ctx) {
        return new THREE.MeshStandardMaterial({ color: 0xe37632 });
    }
    const cacheKey = 'duchy-market-awning-plaid';
    let mat = ctx.labelMaterialCache?.get(cacheKey);
    if (!mat) {
        const S = 128;
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = S;
        const c2 = canvas.getContext('2d');
        const cols = 6, rows = 4;
        const cw = S / cols, ch = S / rows;
        const palette = ['#d94734', '#ea7b35', '#f2b144'];
        for (let r = 0; r < rows; r++) {
            for (let col = 0; col < cols; col++) {
                c2.fillStyle = palette[(r + col) % palette.length];
                c2.fillRect(col * cw, r * ch, cw + 1, ch + 1);
            }
        }
        c2.strokeStyle = '#24140c';
        c2.lineWidth = 6;
        c2.strokeRect(3, 3, S - 6, S - 6);
        const tex = new THREE.CanvasTexture(canvas);
        tex.colorSpace = THREE.SRGBColorSpace;
        tex.userData = { shared: true };
        mat = new THREE.MeshStandardMaterial({ map: tex, roughness: 0.72, flatShading: true });
        mat.userData = { shared: true };
        ctx.labelMaterialCache?.set(cacheKey, mat);
    }
    return mat;
}

function makeEyrieRoost() {
    const g = new THREE.Group();
    const barkMat = new THREE.MeshStandardMaterial({ color: 0x4b2e16, roughness: 0.94, flatShading: true });
    const deckWoodMat = new THREE.MeshStandardMaterial({ color: 0x7a4e26, roughness: 0.88, flatShading: true });
    const wallWoodMat = new THREE.MeshStandardMaterial({ color: 0xa67342, roughness: 0.84, flatShading: true });
    const darkBeamMat = new THREE.MeshStandardMaterial({ color: 0x3c2411, roughness: 0.9, flatShading: true });
    const leafDarkMat = new THREE.MeshStandardMaterial({ color: 0x34642f, roughness: 0.88, flatShading: true });
    const leafLightMat = new THREE.MeshStandardMaterial({ color: 0x4b853e, roughness: 0.85, flatShading: true });
    const blueRoofMat = new THREE.MeshStandardMaterial({ color: 0x2658a8, roughness: 0.65, flatShading: true });
    const blueTrimMat = new THREE.MeshStandardMaterial({ color: 0x193d78, roughness: 0.72, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xf2c14e, roughness: 0.45, metalness: 0.35, flatShading: true });
    const windowMat = new THREE.MeshStandardMaterial({ color: 0xffe082, emissive: 0xffb300, emissiveIntensity: 0.45, roughness: 0.4 });

    const addPart = (geo, mat, x, y, z, rx = 0, ry = 0, rz = 0) => {
        const m = new THREE.Mesh(geo, mat);
        m.position.set(x, y, z);
        if (rx) m.rotation.x = rx;
        if (ry) m.rotation.y = ry;
        if (rz) m.rotation.z = rz;
        m.castShadow = true;
        m.receiveShadow = true;
        g.add(m);
        return m;
    };

    // 1. Thân cây cổ thụ to + rễ bạnh 4 hướng & cành lớn vươn lên nâng sàn nhà
    addPart(new THREE.CylinderGeometry(0.11, 0.17, 0.38, 8), barkMat, 0, 0.19, 0);
    for (let i = 0; i < 4; i++) {
        const ang = (i * Math.PI) / 2 + Math.PI / 4;
        addPart(
            new THREE.CylinderGeometry(0.035, 0.06, 0.22, 6),
            barkMat,
            Math.cos(ang) * 0.14, 0.06, Math.sin(ang) * 0.14,
            Math.sin(ang) * 0.55, 0, -Math.cos(ang) * 0.55
        );
    }
    // 3 nhánh cành nâng bệ gỗ
    addPart(new THREE.CylinderGeometry(0.032, 0.048, 0.24, 6), barkMat, -0.10, 0.31, 0.06, 0.20, 0, 0.42);
    addPart(new THREE.CylinderGeometry(0.032, 0.048, 0.24, 6), barkMat,  0.10, 0.31, 0.06, 0.20, 0, -0.42);
    addPart(new THREE.CylinderGeometry(0.032, 0.048, 0.24, 6), barkMat,  0.00, 0.31, -0.10, -0.42, 0, 0);

    // 2. Tán lá xanh rậm ôm quanh thân và hai bên ngôi nhà gỗ
    addPart(new THREE.DodecahedronGeometry(0.17, 0), leafDarkMat, -0.20, 0.40, -0.06);
    addPart(new THREE.DodecahedronGeometry(0.16, 0), leafLightMat, 0.20, 0.39, -0.05);
    addPart(new THREE.DodecahedronGeometry(0.18, 0), leafDarkMat, 0.00, 0.42, -0.18);
    addPart(new THREE.DodecahedronGeometry(0.12, 0), leafLightMat, -0.15, 0.48, -0.14);

    // 3. Sàn gỗ trên cây & lan can bao quanh
    addPart(new THREE.BoxGeometry(0.42, 0.04, 0.38), deckWoodMat, 0, 0.38, 0);
    addPart(new THREE.BoxGeometry(0.42, 0.03, 0.02), darkBeamMat, 0, 0.43, 0.18);
    addPart(new THREE.BoxGeometry(0.02, 0.03, 0.36), darkBeamMat, -0.20, 0.43, 0);
    addPart(new THREE.BoxGeometry(0.02, 0.03, 0.36), darkBeamMat,  0.20, 0.43, 0);

    // 4. Ngôi nhà gỗ của Chim (thân gỗ, cột viền, cửa ra vào & cửa sổ sáng ấm)
    addPart(new THREE.BoxGeometry(0.28, 0.20, 0.24), wallWoodMat, 0, 0.50, 0);
    for (const [cx, cz] of [[-0.135, -0.115], [0.135, -0.115], [-0.135, 0.115], [0.135, 0.115]]) {
        addPart(new THREE.BoxGeometry(0.026, 0.205, 0.026), darkBeamMat, cx, 0.50, cz);
    }
    addPart(new THREE.BoxGeometry(0.075, 0.12, 0.018), darkBeamMat, 0, 0.46, 0.122);
    addPart(new THREE.BoxGeometry(0.055, 0.055, 0.018), windowMat, 0.085, 0.52, 0.122);
    addPart(new THREE.BoxGeometry(0.018, 0.055, 0.055), windowMat, -0.142, 0.52, 0);

    // 5. Mái ngói xanh dốc 2 bên + nóc vàng + cờ hiệu hoàng gia Eyrie
    addPart(new THREE.BoxGeometry(0.23, 0.035, 0.32), blueRoofMat, -0.095, 0.65, 0, 0, 0, 0.62);
    addPart(new THREE.BoxGeometry(0.23, 0.035, 0.32), blueRoofMat,  0.095, 0.65, 0, 0, 0, -0.62);
    addPart(new THREE.BoxGeometry(0.045, 0.04, 0.33), blueTrimMat, 0, 0.715, 0);
    addPart(new THREE.BoxGeometry(0.26, 0.06, 0.22), wallWoodMat, 0, 0.62, 0, 0, 0, 0); // đầu hồi gỗ dưới mái

    // Cờ hiệu xanh lam đỉnh vàng trên nóc nhà
    addPart(new THREE.CylinderGeometry(0.012, 0.014, 0.20, 6), goldMat, 0, 0.82, 0);
    addPart(new THREE.BoxGeometry(0.13, 0.075, 0.014), blueRoofMat, 0.065, 0.88, 0);
    return g;
}

function makeHundredsStronghold() {
    const g = new THREE.Group();
    const stoneDarkMat = new THREE.MeshStandardMaterial({ color: 0x3b2c28, roughness: 0.92, flatShading: true });
    const stoneRedMat = new THREE.MeshStandardMaterial({ color: 0x6e2624, roughness: 0.88, flatShading: true });
    const crimsonMat = new THREE.MeshStandardMaterial({ color: 0xb71c1c, roughness: 0.74, flatShading: true });
    const ironMat = new THREE.MeshStandardMaterial({ color: 0x26292e, roughness: 0.65, metalness: 0.4, flatShading: true });
    const goldMat = new THREE.MeshStandardMaterial({ color: 0xf2c14e, roughness: 0.42, metalness: 0.38, flatShading: true });
    const flameMat = new THREE.MeshStandardMaterial({ color: 0xff7043, emissive: 0xd84315, emissiveIntensity: 0.65, roughness: 0.5, flatShading: true });

    const addPart = (geo, mat, x, y, z, rx = 0, ry = 0, rz = 0) => {
        const m = new THREE.Mesh(geo, mat);
        m.position.set(x, y, z);
        if (rx) m.rotation.x = rx;
        if (ry) m.rotation.y = ry;
        if (rz) m.rotation.z = rz;
        m.castShadow = true;
        m.receiveShadow = true;
        g.add(m);
        return m;
    };

    // 1. Nền đá đen sẫm + 4 tháp canh góc có chậu lửa cháy rực trên đỉnh
    const woodSpearMat = new THREE.MeshStandardMaterial({ color: 0x4f3018, roughness: 0.88, flatShading: true });
    const coreFlameMat = new THREE.MeshBasicMaterial({ color: 0xffee58 });
    addPart(new THREE.BoxGeometry(0.48, 0.06, 0.46), stoneDarkMat, 0, 0.03, 0);
    addPart(new THREE.BoxGeometry(0.38, 0.22, 0.36), stoneRedMat, 0, 0.17, 0);
    for (const [cx, cz] of [[-0.18, -0.16], [0.18, -0.16], [-0.18, 0.16], [0.18, 0.16]]) {
        addPart(new THREE.BoxGeometry(0.095, 0.30, 0.095), stoneDarkMat, cx, 0.21, cz);
        // Chậu lửa trên đỉnh tháp canh + ngọn lửa 2 lớp
        addPart(new THREE.CylinderGeometry(0.045, 0.032, 0.04, 6), ironMat, cx, 0.375, cz);
        addPart(new THREE.ConeGeometry(0.040, 0.11, 6), flameMat, cx, 0.435, cz);
        addPart(new THREE.ConeGeometry(0.022, 0.065, 5), coreFlameMat, cx, 0.425, cz);
    }

    // Giáo sắt chĩa ra ngoài quanh 4 mặt tường thành (tạo dáng chiến trận hung hãn)
    const spearSpecs = [
        [-0.24, 0.16,  0.00, 0, 0,  1.10],
        [ 0.24, 0.16,  0.00, 0, 0, -1.10],
        [-0.10, 0.16,  0.22,  1.10, 0, 0],
        [ 0.10, 0.16,  0.22,  1.10, 0, 0],
        [-0.10, 0.16, -0.22, -1.10, 0, 0],
        [ 0.10, 0.16, -0.22, -1.10, 0, 0]
    ];
    for (const [sx, sy, sz, rx, ry, rz] of spearSpecs) {
        const sp = new THREE.Group();
        const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.011, 0.013, 0.20, 5), woodSpearMat);
        const tip = new THREE.Mesh(new THREE.ConeGeometry(0.024, 0.07, 4), ironMat);
        tip.position.y = 0.125;
        shaft.castShadow = tip.castShadow = true;
        sp.add(shaft, tip);
        sp.position.set(sx, sy, sz);
        sp.rotation.set(rx, ry, rz);
        g.add(sp);
    }

    // 2. Tháp chiến binh trung tâm + mái nhọn đỏ rực + cờ hiệu chiến trận
    addPart(new THREE.BoxGeometry(0.24, 0.22, 0.24), stoneDarkMat, 0, 0.36, 0);
    addPart(new THREE.ConeGeometry(0.22, 0.26, 4), crimsonMat, 0, 0.59, 0, 0, Math.PI / 4, 0);
    addPart(new THREE.CylinderGeometry(0.012, 0.014, 0.20, 6), goldMat, 0, 0.79, 0);
    addPart(new THREE.BoxGeometry(0.14, 0.075, 0.014), crimsonMat, 0.07, 0.84, 0);
    // Hai cờ hiệu đỏ nhỏ cắm ở hai tháp trước
    for (const bx of [-0.18, 0.18]) {
        addPart(new THREE.CylinderGeometry(0.008, 0.010, 0.14, 5), goldMat, bx, 0.43, 0.19);
        addPart(new THREE.BoxGeometry(0.08, 0.045, 0.010), crimsonMat, bx + 0.04, 0.47, 0.19);
    }

    // 3. Cổng sắt phía trước + 2 chậu đuốc lửa rực hai bên
    addPart(new THREE.BoxGeometry(0.14, 0.16, 0.05), ironMat, 0, 0.14, 0.185);
    addPart(new THREE.CylinderGeometry(0.035, 0.025, 0.08, 6), ironMat, -0.13, 0.10, 0.21);
    addPart(new THREE.CylinderGeometry(0.035, 0.025, 0.08, 6), ironMat, 0.13, 0.10, 0.21);
    addPart(new THREE.ConeGeometry(0.032, 0.08, 5), flameMat, -0.13, 0.17, 0.21);
    addPart(new THREE.ConeGeometry(0.032, 0.08, 5), flameMat, 0.13, 0.17, 0.21);
    return g;
}

function updateMobFlames(timeSec) {
    if (!ctx || !ctx.mobFlames || ctx.mobFlames.length === 0) return;
    for (const f of ctx.mobFlames) {
        const t = timeSec * f.speed + f.phase;
        if (f.isSpark) {
            const cycle = (timeSec * 0.85 + f.phase) % 1;
            f.mesh.position.y = f.baseY + cycle * 0.34;
            f.mesh.position.x = f.baseX + Math.sin(t) * 0.05;
            f.mesh.position.z = f.baseZ + Math.cos(t * 0.9) * 0.05;
            const s = Math.max(0.15, 1 - cycle * 0.85);
            f.mesh.scale.setScalar(s);
        } else {
            const sy = 0.88 + 0.18 * Math.sin(t) + 0.08 * Math.cos(t * 2.1);
            const sxz = 0.94 + 0.08 * Math.cos(t * 1.4);
            f.mesh.scale.set(sxz, sy, sxz);
            f.mesh.rotation.y = Math.sin(t * 0.4) * 0.18;
        }
    }
}

function makeHundredsMob() {
    const g = new THREE.Group();
    const stoneMat = new THREE.MeshStandardMaterial({ color: 0x3a2e2a, roughness: 0.92 });
    const rimMat = new THREE.MeshStandardMaterial({ color: 0xb71c1c, roughness: 0.65 });
    const woodMat = new THREE.MeshStandardMaterial({ color: 0x5d3a1a, roughness: 0.85 });
    const ironMat = new THREE.MeshStandardMaterial({ color: 0x455a64, metalness: 0.65, roughness: 0.4 });

    // Đế đá cháy & vòng gỗ đỏ đặc trưng phe Chuột Đỏ
    const baseRim = new THREE.Mesh(new THREE.CylinderGeometry(0.27, 0.31, 0.06, 12), rimMat);
    baseRim.position.y = 0.03;
    baseRim.castShadow = baseRim.receiveShadow = true;
    const ashBed = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.24, 0.05, 10), stoneMat);
    ashBed.position.y = 0.055;
    g.add(baseRim, ashBed);

    // Ánh cam hắt xuống mặt đất quanh đống lửa Mob
    const glow = new THREE.Mesh(
        new THREE.CircleGeometry(0.36, 16),
        new THREE.MeshBasicMaterial({ color: 0xff6d00, transparent: true, opacity: 0.26, depthWrite: false }));
    glow.rotation.x = -Math.PI / 2;
    glow.position.y = 0.012;
    g.add(glow);

    // Các thanh củi xếp chéo
    for (let i = 0; i < 3; i++) {
        const log = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.036, 0.34, 6), woodMat);
        log.position.set(0, 0.09, 0);
        log.rotation.z = Math.PI / 2 - 0.14;
        log.rotation.y = (i * Math.PI) / 3;
        log.castShadow = true;
        g.add(log);
    }

    // Hai cây đuốc / chĩa bạo loạn cắm chéo
    for (const s of [-1, 1]) {
        const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.02, 0.026, 0.42, 6), woodMat);
        pole.position.set(s * 0.10, 0.22, -0.04);
        pole.rotation.z = -s * 0.28;
        pole.rotation.x = 0.10;
        pole.castShadow = true;
        const head = new THREE.Mesh(new THREE.CylinderGeometry(0.045, 0.025, 0.08, 6), ironMat);
        head.position.set(s * 0.16, 0.40, -0.06);
        head.rotation.z = -s * 0.28;
        g.add(pole, head);
    }

    // Ngọn lửa 3 lớp bập bùng
    const mobFlames = [];
    const outerFlame = new THREE.Mesh(
        new THREE.ConeGeometry(0.16, 0.42, 7),
        new THREE.MeshStandardMaterial({ color: 0xff3d00, emissive: 0xbf360c, emissiveIntensity: 0.9, roughness: 0.4 }));
    outerFlame.position.y = 0.27;
    outerFlame.castShadow = true;
    const midFlame = new THREE.Mesh(
        new THREE.ConeGeometry(0.11, 0.32, 7),
        new THREE.MeshStandardMaterial({ color: 0xff9100, emissive: 0xff6d00, emissiveIntensity: 1.0, roughness: 0.3 }));
    midFlame.position.set(0.02, 0.24, 0.02);
    const coreFlame = new THREE.Mesh(
        new THREE.ConeGeometry(0.06, 0.20, 6),
        new THREE.MeshBasicMaterial({ color: 0xffee58 }));
    coreFlame.position.y = 0.19;
    g.add(outerFlame, midFlame, coreFlame);

    mobFlames.push(
        { mesh: outerFlame, speed: 7.5, phase: 0.2, isSpark: false },
        { mesh: midFlame, speed: 9.2, phase: 1.7, isSpark: false },
        { mesh: coreFlame, speed: 11.4, phase: 3.1, isSpark: false }
    );

    // Tàn lửa bay lên
    for (let i = 0; i < 3; i++) {
        const spark = new THREE.Mesh(
            new THREE.OctahedronGeometry(0.026, 0),
            new THREE.MeshBasicMaterial({ color: i === 0 ? 0xfff176 : 0xff7043 }));
        const bx = (i - 1) * 0.06;
        const bz = (i % 2 === 0 ? 1 : -1) * 0.05;
        spark.position.set(bx, 0.34, bz);
        g.add(spark);
        mobFlames.push({ mesh: spark, speed: 5.5, phase: i * 0.37, isSpark: true, baseX: bx, baseY: 0.32, baseZ: bz });
    }

    g.userData.mobFlames = mobFlames;
    return g;
}

function makeLizardGarden() {
    const g = new THREE.Group();

    const leafMat = new THREE.MeshStandardMaterial({ color: 0x76b041, roughness: 0.78, flatShading: true });
    const leafDarkMat = new THREE.MeshStandardMaterial({ color: 0x457326, roughness: 0.85, flatShading: true });
    const boneMat = new THREE.MeshStandardMaterial({ color: 0xf4efe3, roughness: 0.65, flatShading: true });
    const boneShadeMat = new THREE.MeshStandardMaterial({ color: 0xd4cbb6, roughness: 0.75, flatShading: true });
    const darkHoleMat = new THREE.MeshStandardMaterial({ color: 0x11100d, roughness: 0.95 });

    // Đế rễ xanh sẫm sát mặt đất
    const rootBase = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.20, 0.045, 10), leafDarkMat);
    rootBase.position.y = 0.022;
    rootBase.castShadow = rootBase.receiveShadow = true;
    g.add(rootBase);

    // 5 cánh lá xanh xòe đều quanh tâm (cỏ 5 lá)
    for (let i = 0; i < 5; i++) {
        const angle = (i * Math.PI * 2) / 5 - Math.PI / 2;
        const pivot = new THREE.Group();
        pivot.rotation.y = angle;
        pivot.position.y = 0.04;

        const petal = new THREE.Mesh(new THREE.CylinderGeometry(0.105, 0.04, 0.026, 6), leafMat);
        petal.scale.set(1.06, 1.0, 1.5);
        petal.position.set(0, 0.02, 0.145);
        petal.rotation.x = -0.18;
        petal.castShadow = petal.receiveShadow = true;

        const tip = new THREE.Mesh(new THREE.ConeGeometry(0.08, 0.085, 4), leafMat);
        tip.scale.set(1.12, 1.0, 0.32);
        tip.rotation.x = Math.PI / 2 - 0.22;
        tip.rotation.z = Math.PI / 4;
        tip.position.set(0, 0.044, 0.25);
        tip.castShadow = true;

        const rib = new THREE.Mesh(new THREE.BoxGeometry(0.018, 0.016, 0.17), leafDarkMat);
        rib.position.set(0, 0.036, 0.13);
        rib.rotation.x = -0.18;

        pivot.add(petal, tip, rib);
        g.add(pivot);
    }

    // Đầu lâu thằn lằn góc cạnh (flatShading) với hốc mắt đen sâu & lỗ mũi rõ nét
    const skull = new THREE.Group();
    skull.position.set(0, 0.13, 0.01);
    skull.rotation.x = 0.24;

    const cranium = new THREE.Mesh(new THREE.DodecahedronGeometry(0.112, 0), boneMat);
    cranium.scale.set(1.1, 0.78, 1.15);
    cranium.position.set(0, 0.018, -0.055);
    cranium.castShadow = cranium.receiveShadow = true;

    const browCap = new THREE.Mesh(new THREE.BoxGeometry(0.13, 0.042, 0.12), boneMat);
    browCap.position.set(0, 0.052, -0.03);
    browCap.castShadow = true;

    const snout = new THREE.Mesh(new THREE.CylinderGeometry(0.046, 0.088, 0.19, 6), boneMat);
    snout.scale.set(1.06, 1.0, 0.68);
    snout.rotation.x = Math.PI / 2;
    snout.position.set(0, -0.002, 0.085);
    snout.castShadow = snout.receiveShadow = true;

    const snoutBridge = new THREE.Mesh(new THREE.BoxGeometry(0.072, 0.046, 0.14), boneMat);
    snoutBridge.position.set(0, 0.022, 0.095);
    snoutBridge.rotation.x = 0.14;
    snoutBridge.castShadow = true;

    const snoutTip = new THREE.Mesh(new THREE.BoxGeometry(0.082, 0.054, 0.062), boneMat);
    snoutTip.position.set(0, -0.005, 0.175);
    snoutTip.castShadow = true;

    const jaw = new THREE.Mesh(new THREE.BoxGeometry(0.125, 0.038, 0.17), boneShadeMat);
    jaw.position.set(0, -0.038, 0.03);
    jaw.castShadow = true;

    skull.add(cranium, browCap, snout, snoutBridge, snoutTip, jaw);

    // Gò má góc cạnh + hai hốc mắt đen sâu + hai lỗ mũi đen trên mõm
    for (const s of [-1, 1]) {
        const cheek = new THREE.Mesh(new THREE.BoxGeometry(0.036, 0.044, 0.095), boneShadeMat);
        cheek.position.set(s * 0.086, 0.002, -0.015);
        cheek.rotation.y = s * 0.25;
        cheek.castShadow = true;

        const eyeSocket = new THREE.Mesh(new THREE.CylinderGeometry(0.034, 0.026, 0.042, 6), darkHoleMat);
        eyeSocket.scale.set(0.95, 1.0, 1.25);
        eyeSocket.rotation.z = -s * 0.55;
        eyeSocket.rotation.y = s * 0.18;
        eyeSocket.position.set(s * 0.074, 0.028, -0.006);

        const nostril = new THREE.Mesh(new THREE.CylinderGeometry(0.014, 0.012, 0.024, 6), darkHoleMat);
        nostril.rotation.x = 0.35;
        nostril.position.set(s * 0.021, 0.021, 0.178);

        skull.add(cheek, eyeSocket, nostril);
    }

    g.add(skull);
    return g;
}

function makeBuilding(b) {
    const customBuilding = ctx.buildingTemplates.get(b.type);
    if (customBuilding) {
        const clone = customBuilding.clone(true);
        clone.scale.multiplyScalar(1.8);
        return clone;
    }

    if (b.owner === 'MarquiseCat' && (b.type === 'Sawmill' || b.type === 'Workshop' || b.type === 'Recruiter')) {
        const m = makeCatBuilding(b.type);
        m.scale.multiplyScalar(2.0);
        return m;
    }
    if (b.owner === 'UndergroundDuchy' && (b.type === 'Citadel' || b.type === 'Market')) {
        const m = makeDuchyBuilding(b.type);
        m.scale.multiplyScalar(2.4);
        return m;
    }
    if (b.owner === 'EyrieDynasty' && b.type === 'Roost') {
        const m = makeEyrieRoost();
        m.scale.multiplyScalar(2.4);
        return m;
    }
    if (b.owner === 'LordOfTheHundreds' && b.type === 'Stronghold') {
        const m = makeHundredsStronghold();
        m.scale.multiplyScalar(2.4);
        return m;
    }
    if (b.owner === 'LizardCult' && b.type === 'Garden') {
        const m = makeLizardGarden();
        m.scale.multiplyScalar(1.9);
        return m;
    }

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
    g.scale.multiplyScalar(1.48);
    return g;
}

// ----------------------------------------------------------------------------- tiện ích & tải asset

function makeLabel(text, color, size = 0.7, subtle = false) {
    const cacheKey = `${text}|${color ?? 'null'}|${subtle ? 1 : 0}`;
    let mat = ctx?.labelMaterialCache?.get(cacheKey);
    if (!mat) {
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = 128;
        const g = canvas.getContext('2d');
        if (subtle) {
            // Nhãn số clearing tự nhiên không có vòng tròn viền đen cứng (hòa vào mặt đất/cỏ)
            g.font = `700 ${text.length > 2 ? 52 : 66}px Georgia, "Times New Roman", serif`;
            g.textAlign = 'center';
            g.textBaseline = 'middle';
            g.shadowColor = 'rgba(22, 14, 7, 0.85)';
            g.shadowBlur = 7;
            g.shadowOffsetY = 2;
            g.lineWidth = 7;
            g.lineJoin = 'round';
            g.strokeStyle = 'rgba(34, 22, 11, 0.82)';
            g.strokeText(text, 64, 66);
            g.fillStyle = '#f6ebd4';
            g.fillText(text, 64, 66);
        } else {
            if (color != null) {
                g.fillStyle = '#' + color.toString(16).padStart(6, '0');
                g.beginPath(); g.arc(64, 64, 56, 0, Math.PI * 2); g.fill();
                g.lineWidth = 8; g.strokeStyle = '#2b1d0e'; g.stroke();
            }
            g.fillStyle = color != null ? '#fff' : '#000';
            g.font = `bold ${text.length > 2 ? 50 : 68}px system-ui, sans-serif`;
            g.textAlign = 'center'; g.textBaseline = 'middle';
            g.fillText(text, 64, 68);
        }
        const tex = new THREE.CanvasTexture(canvas);
        tex.colorSpace = THREE.SRGBColorSpace;
        tex.userData = { shared: true };
        mat = new THREE.SpriteMaterial({
            map: tex,
            transparent: true,
            opacity: subtle ? 0.86 : 1.0,
            depthTest: false
        });
        mat.userData = { shared: true };
        ctx?.labelMaterialCache?.set(cacheKey, mat);
    }
    const sprite = new THREE.Sprite(mat);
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
    // Chỉ raycast đúng bãi đất, icon chất bài và ô tàn tích của các Clearing — cây cối/đồi núi rìa không bao giờ chặn click!
    const targets = [...ctx.clearings.values()].flatMap(c => {
        const list = [c.mesh];
        if (c.rim) list.push(c.rim);
        if (c.suitBadge) list.push(c.suitBadge);
        if (c.ruinTile && c.ruinTile.visible) list.push(c.ruinTile);
        return list;
    });
    const hits = raycaster.intersectObjects(targets, true);
    for (const hit of hits) {
        let obj = hit.object;
        while (obj && obj.userData.clearingId == null) obj = obj.parent;
        if (!obj) continue;
        const cid = obj.userData.clearingId;
        const c = ctx.clearings.get(cid);
        if (!c) continue;
        // Mặt phẳng bãi đất hữu cơ có viền mờ rộng (radius * 3.05) để loe ra nối đường mòn,
        // nên nếu trúng trực tiếp c.mesh thì chỉ nhận click trong vùng bán kính thật của clearing
        if (obj === c.mesh && !c.isBurrow) {
            const dist = Math.hypot(hit.point.x - c.pos.x, hit.point.z - c.pos.z);
            if (dist > CLEARING_RADIUS * 1.18) continue;
        }
        return cid;
    }
    return null;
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

async function loadPlot2dImages() {
    const loadFirstAvailable = async urls => {
        for (const url of urls) {
            if (!(await assetExists(url))) continue;
            const img = await new Promise(resolve => {
                const im = new Image();
                im.onload = () => resolve(im.naturalWidth > 0 ? im : null);
                im.onerror = () => resolve(null);
                im.src = url;
            });
            if (img) return img;
        }
        return null;
    };

    await Promise.all(Object.entries(PLOT_2D_URLS).map(async ([key, urls]) => {
        const img = await loadFirstAvailable(urls);
        if (img && ctx) ctx.plotImages.set(key, img);
    }));
    if (ctx) ctx.plotSpriteCache.clear();
}

function makePlotMiniBadgeSprite(p) {
    const mode = p.isKnownToViewer ? 'mini-owner' : 'mini-enemy';
    const cacheKey = `${mode}:${p.isKnownToViewer ? p.type : 'Hidden'}`;
    let tex = ctx.plotSpriteCache.get(cacheKey);
    if (!tex) {
        const S = 192;
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = S;
        const g = canvas.getContext('2d');
        const cx = 96, cy = 96, r = 78;

        // Viền đen đậm + nền tròn tím sáng đúng như huy hiệu nhỏ dưới chân thùng gỗ Hình 1
        g.beginPath();
        g.arc(cx, cy, r + 9, 0, Math.PI * 2);
        g.fillStyle = '#0e0716';
        g.fill();

        g.beginPath();
        g.arc(cx, cy, r, 0, Math.PI * 2);
        g.fillStyle = '#a37ad0';
        g.fill();

        if (p.isKnownToViewer) {
            const art = ctx.plotImages.get(p.type);
            if (art) {
                g.save();
                g.beginPath();
                g.arc(cx, cy, r - 2, 0, Math.PI * 2);
                g.clip();
                g.drawImage(art, cx - r + 1, cy - r + 1, (r - 1) * 2, (r - 1) * 2);
                g.restore();
            } else {
                const fb = { Bomb: '💣', Snare: '🪤', Extortion: '💰', Raid: '⚔' }[p.type] || '🎭';
                g.font = 'bold 88px system-ui, sans-serif';
                g.textAlign = 'center';
                g.textBaseline = 'middle';
                g.fillStyle = '#fff';
                g.fillText(fb, cx, cy + 4);
            }
        } else {
            const featherImg = ctx.plotImages.get('HiddenFeather');
            if (featherImg) {
                g.save();
                g.beginPath();
                g.arc(cx, cy, r - 2, 0, Math.PI * 2);
                g.clip();
                g.drawImage(featherImg, cx - r + 1, cy - r + 1, (r - 1) * 2, (r - 1) * 2);
                g.restore();
            } else {
                g.save();
                g.translate(cx, cy);
                g.rotate(-0.62);
                g.beginPath();
                g.moveTo(0, -52);
                g.quadraticCurveTo(28, -14, 10, 44);
                g.lineTo(0, 58);
                g.lineTo(-4, 42);
                g.quadraticCurveTo(-26, -12, 0, -52);
                g.fillStyle = '#bcd4ea';
                g.fill();
                g.lineWidth = 5;
                g.strokeStyle = '#140c1f';
                g.stroke();
                g.beginPath();
                g.moveTo(0, -46);
                g.lineTo(-2, 58);
                g.stroke();
                g.restore();
            }
        }

        tex = new THREE.CanvasTexture(canvas);
        tex.colorSpace = THREE.SRGBColorSpace;
        tex.userData = { shared: true };
        ctx.plotSpriteCache.set(cacheKey, tex);
    }

    const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthTest: false, toneMapped: false });
    mat.userData = { shared: false };
    const sprite = new THREE.Sprite(mat);
    sprite.scale.setScalar(0.28);
    sprite.renderOrder = 14;
    return sprite;
}

function getBuildingRingScale(b) {
    // Khớp bán kính vòng tròn sơn với kích thước đế thật của từng loại công trình để vòng màu luôn lộ rõ ở các mặt dưới chân nhà
    switch (b.type) {
        case 'Citadel':    return 2.02; // Gò đất bùn Chuột Chũi (r ~ 0.77)
        case 'Stronghold': return 1.78; // Thành đá vuông Chuột Đỏ (1.15 × 1.10)
        case 'Market':     return 1.62; // Sàn chợ gỗ Chuột Chũi (1.10 × 1.01)
        case 'Roost':      return 1.42; // Rễ cây cổ thụ Tổ Chim
        case 'Sawmill':
        case 'Workshop':
        case 'Recruiter':  return 1.38; // 3 công trình Phe Mèo (0.92 × 0.84)
        case 'Garden':     return 1.28; // Vườn 5 cánh lá Thằn Lằn
        default:           return 1.34; // Base Liên Minh / Waystation Lửng Mật
    }
}

function makeFactionRingBase(faction, scale = 1.0, withDrops = false) {
    const base = new THREE.Group();
    const pal = FACTION_RING_PALETTE[faction] || {
        ring: FACTION_COLORS[faction] ?? 0xd8a25e,
        emissive: 0x241608
    };

    const inkMat = new THREE.MeshStandardMaterial({ color: 0x120c09, roughness: 0.92, flatShading: true });
    const ringMat = new THREE.MeshStandardMaterial({
        color: pal.ring,
        emissive: pal.emissive,
        emissiveIntensity: 0.30,
        roughness: 0.62,
        flatShading: true
    });
    const pitMat = new THREE.MeshStandardMaterial({ color: 0x211711, roughness: 0.95, flatShading: true });

    // Viền mực đen mỏng ngoài + trong và vành màu đặc trưng của tộc ở dưới chân công trình/token (giống hình mẫu)
    const outerInk = new THREE.Mesh(new THREE.CylinderGeometry(0.455, 0.472, 0.018, 24), inkMat);
    outerInk.position.y = 0.009;
    outerInk.receiveShadow = true;

    const colorDisc = new THREE.Mesh(new THREE.CylinderGeometry(0.426, 0.436, 0.024, 24), ringMat);
    colorDisc.position.y = 0.014;
    colorDisc.receiveShadow = true;

    const innerInk = new THREE.Mesh(new THREE.CylinderGeometry(0.326, 0.332, 0.028, 22), inkMat);
    innerInk.position.y = 0.016;
    innerInk.receiveShadow = true;

    const innerPit = new THREE.Mesh(new THREE.CylinderGeometry(0.304, 0.312, 0.032, 22), pitMat);
    innerPit.position.y = 0.018;
    innerPit.receiveShadow = true;

    base.add(outerInk, colorDisc, innerInk, innerPit);

    if (withDrops) {
        const drops = [[-0.44, 0.19, 0.034], [0.43, -0.22, 0.028], [0.36, 0.31, 0.026], [-0.35, -0.32, 0.024]];
        for (const [dx, dz, dr] of drops) {
            const drop = new THREE.Mesh(new THREE.CylinderGeometry(dr, dr * 1.1, 0.018, 8), ringMat);
            drop.position.set(dx, 0.010, dz);
            base.add(drop);
        }
    }

    if (scale !== 1.0) {
        base.scale.set(scale, 1.0, scale);
    }
    return base;
}

function makeCorvidPurpleBase() {
    return makeFactionRingBase('CorvidConspiracy', 1.0, true);
}

function makeCorvidPlot3D(p) {
    const g = new THREE.Group();
    g.add(makeCorvidPurpleBase());

    if (!p.isRevealed) {
        // HÌNH 1: Plot đang úp — Thùng gỗ lớn phía trước + 2 kiện gỗ phía sau + huy hiệu tròn nhỏ ngay giữa phía trước
        const woodMat = new THREE.MeshStandardMaterial({ color: 0x6f3222, roughness: 0.82, flatShading: true });
        const woodDarkMat = new THREE.MeshStandardMaterial({ color: 0x4e2116, roughness: 0.88, flatShading: true });
        const hoopMat = new THREE.MeshStandardMaterial({ color: 0x1e161b, roughness: 0.6, metalness: 0.3, flatShading: true });
        const stainMat = new THREE.MeshStandardMaterial({ color: 0x7c3ec4, roughness: 0.7, flatShading: true });

        // Kiện gỗ dài phía sau-trái
        const crateLong = new THREE.Mesh(new THREE.BoxGeometry(0.38, 0.21, 0.20), woodDarkMat);
        crateLong.position.set(-0.08, 0.135, -0.14);
        crateLong.rotation.y = 0.24;
        crateLong.castShadow = crateLong.receiveShadow = true;
        g.add(crateLong);

        // Kiện gỗ vuông phía sau-phải
        const crateSq = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.24, 0.24), woodMat);
        crateSq.position.set(0.18, 0.15, -0.08);
        crateSq.rotation.y = -0.46;
        crateSq.rotation.z = -0.08;
        crateSq.castShadow = crateSq.receiveShadow = true;
        const crateMark = new THREE.Mesh(new THREE.CylinderGeometry(0.045, 0.05, 0.012, 7), stainMat);
        crateMark.position.set(0.18, 0.275, -0.08);
        g.add(crateSq, crateMark);

        // Thùng rượu/thuốc súng gỗ đứng chính giữa phía trước
        const barrel = new THREE.Group();
        barrel.position.set(-0.02, 0.03, 0.06);

        const bBot = new THREE.Mesh(new THREE.CylinderGeometry(0.195, 0.155, 0.14, 10), woodMat);
        bBot.position.y = 0.07;
        const bMid = new THREE.Mesh(new THREE.CylinderGeometry(0.205, 0.205, 0.14, 10), woodMat);
        bMid.position.y = 0.20;
        const bTop = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.195, 0.13, 10), woodMat);
        bTop.position.y = 0.33;
        bBot.castShadow = bMid.castShadow = bTop.castShadow = true;
        bBot.receiveShadow = bMid.receiveShadow = bTop.receiveShadow = true;

        const hoopLow = new THREE.Mesh(new THREE.TorusGeometry(0.192, 0.014, 6, 14), hoopMat);
        hoopLow.rotation.x = Math.PI / 2;
        hoopLow.position.y = 0.12;
        const hoopHigh = new THREE.Mesh(new THREE.TorusGeometry(0.192, 0.014, 6, 14), hoopMat);
        hoopHigh.rotation.x = Math.PI / 2;
        hoopHigh.position.y = 0.28;

        const lid = new THREE.Mesh(new THREE.CylinderGeometry(0.148, 0.148, 0.016, 10), woodDarkMat);
        lid.position.y = 0.396;
        const bungHole = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.022, 0.02, 8), hoopMat);
        bungHole.position.set(0.01, 0.402, 0.02);
        const lidSplash = new THREE.Mesh(new THREE.BoxGeometry(0.13, 0.018, 0.055), stainMat);
        lidSplash.position.set(-0.02, 0.40, -0.03);
        lidSplash.rotation.y = 0.45;

        barrel.add(bBot, bMid, bTop, hoopLow, hoopHigh, lid, bungHole, lidSplash);
        g.add(barrel);

        // Huy hiệu tròn nhỏ nằm ngay giữa phía trước thùng gỗ (Quạ thấy loại Plot thật, địch thấy lông vũ)
        const badge = makePlotMiniBadgeSprite(p);
        badge.position.set(0.0, 0.16, 0.29);
        g.add(badge);

        g.userData.hoverLabel = p.isKnownToViewer
            ? `Plot đang úp (${p.type}) — Phe Quạ`
            : 'Plot bí ẩn đang úp — Phe Quạ (có thể dùng Exposure để đoán)';
        return g;
    }

    if (p.type === 'Extortion') {
        // HÌNH 2: Plot Tống tiền (Extortion) đã lật — Quạ gác chân lên rương kho báu, chồng tiền vàng & xấp bài
        const chestMat = new THREE.MeshStandardMaterial({ color: 0x6e3a22, roughness: 0.8, flatShading: true });
        const trimMat = new THREE.MeshStandardMaterial({ color: 0x1c1418, roughness: 0.7, flatShading: true });
        const goldMat = new THREE.MeshStandardMaterial({ color: 0xf0b429, metalness: 0.38, roughness: 0.38, flatShading: true });
        const featherMat = new THREE.MeshStandardMaterial({ color: 0x261c2e, roughness: 0.78, flatShading: true });
        const beakMat = new THREE.MeshStandardMaterial({ color: 0x16101c, roughness: 0.55, flatShading: true });
        const tunicMat = new THREE.MeshStandardMaterial({ color: 0x8e5a4b, roughness: 0.82, flatShading: true });
        const cuffMat = new THREE.MeshStandardMaterial({ color: 0xc9b49c, roughness: 0.85, flatShading: true });
        const eyeGoldMat = new THREE.MeshStandardMaterial({ color: 0xf4aa38, emissive: 0x5c3606, emissiveIntensity: 0.25, roughness: 0.4 });

        // Rương gỗ kho báu bên trái-trước
        const chest = new THREE.Mesh(new THREE.BoxGeometry(0.27, 0.17, 0.22), chestMat);
        chest.position.set(-0.11, 0.115, 0.05);
        chest.rotation.y = 0.28;
        chest.castShadow = chest.receiveShadow = true;
        const strap = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.178, 0.036), trimMat);
        strap.position.copy(chest.position);
        strap.rotation.y = chest.rotation.y;
        g.add(chest, strap);

        // Xấp bài 4 màu chất đặt trên mặt rương (đúng chi tiết Hình 2)
        const deckBase = new THREE.Mesh(
            new THREE.BoxGeometry(0.10, 0.036, 0.125),
            new THREE.MeshStandardMaterial({ color: 0xefe5ce, roughness: 0.75 }));
        deckBase.position.set(-0.15, 0.218, -0.01);
        deckBase.rotation.y = 0.22;
        deckBase.castShadow = true;
        g.add(deckBase);
        const qColors = [[-0.022, -0.026, 0xe68a2e], [0.022, -0.026, 0xd9453a], [-0.022, 0.026, 0x5aa4d6], [0.022, 0.026, 0xf0cf56]];
        for (const [qx, qz, qc] of qColors) {
            const tile = new THREE.Mesh(new THREE.BoxGeometry(0.042, 0.008, 0.05), new THREE.MeshStandardMaterial({ color: qc, roughness: 0.6 }));
            tile.position.set(-0.15 + qx, 0.239, -0.01 + qz);
            g.add(tile);
        }

        // Các cọc đồng xu vàng xếp tràn trước rương
        const coinStacks = [
            [-0.25, 0.12, 0.13],
            [-0.05, 0.20, 0.15],
            [ 0.01, 0.25, 0.09],
            [-0.12, 0.26, 0.08]
        ];
        for (const [cx, cz, h] of coinStacks) {
            const stack = new THREE.Mesh(new THREE.CylinderGeometry(0.045, 0.047, h, 9), goldMat);
            stack.position.set(cx, 0.03 + h / 2, cz);
            stack.castShadow = true;
            g.add(stack);
        }

        // Con Quạ đứng bên phải, gác chân trái & tỳ tay lên rương kho báu
        const crow = new THREE.Group();
        crow.position.set(0.13, 0.03, -0.03);
        crow.rotation.y = -0.48;

        // Chân phải trụ dưới đất, chân trái gác cao lên rương
        const legR = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.02, 0.15, 6), trimMat);
        legR.position.set(0.06, 0.075, -0.02);
        const legL = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.02, 0.16, 6), trimMat);
        legL.position.set(-0.08, 0.145, 0.09);
        legL.rotation.z = 0.52;
        legL.rotation.x = -0.35;
        const clawL = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.022, 0.07), trimMat);
        clawL.position.set(-0.14, 0.18, 0.13);

        // Thân áo tunic nâu hồng & đai lưng
        const torso = new THREE.Mesh(new THREE.CylinderGeometry(0.105, 0.135, 0.24, 8), tunicMat);
        torso.position.set(0, 0.23, 0);
        torso.rotation.z = 0.12;
        torso.castShadow = true;
        const belt = new THREE.Mesh(new THREE.CylinderGeometry(0.128, 0.132, 0.035, 8), trimMat);
        belt.position.set(0.005, 0.17, 0);
        belt.rotation.z = 0.12;

        // Đuôi quạ xòe phía sau
        const tail = new THREE.Mesh(new THREE.BoxGeometry(0.09, 0.025, 0.16), featherMat);
        tail.position.set(0.04, 0.13, -0.14);
        tail.rotation.x = -0.26;

        // Tay trái tỳ lên đầu gối/kho báu, tay phải chống hông
        const armL = new THREE.Mesh(new THREE.CylinderGeometry(0.034, 0.03, 0.17, 6), tunicMat);
        armL.position.set(-0.11, 0.25, 0.08);
        armL.rotation.z = 0.68;
        armL.rotation.x = 0.42;
        const cuffL = new THREE.Mesh(new THREE.CylinderGeometry(0.038, 0.038, 0.03, 6), cuffMat);
        cuffL.position.set(-0.15, 0.20, 0.12);
        const handL = new THREE.Mesh(new THREE.SphereGeometry(0.034, 6, 5), featherMat);
        handL.position.set(-0.16, 0.18, 0.14);

        const armR = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.028, 0.16, 6), tunicMat);
        armR.position.set(0.12, 0.24, -0.01);
        armR.rotation.z = -0.58;
        const handR = new THREE.Mesh(new THREE.SphereGeometry(0.032, 6, 5), goldMat);
        handR.position.set(0.15, 0.18, 0.02);

        // Đầu Quạ, bờm cổ lông xù, mỏ nhọn & đôi mắt vòng vàng nổi bật
        const ruff = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.14, 0.06, 8), featherMat);
        ruff.position.set(-0.01, 0.35, 0.01);
        const head = new THREE.Mesh(new THREE.DodecahedronGeometry(0.125, 0), featherMat);
        head.scale.set(1.02, 0.96, 1.12);
        head.position.set(-0.02, 0.44, 0.02);
        head.castShadow = true;

        const beak = new THREE.Mesh(new THREE.ConeGeometry(0.052, 0.18, 5), beakMat);
        beak.rotation.x = Math.PI / 2 + 0.18;
        beak.rotation.z = 0.15;
        beak.position.set(-0.05, 0.42, 0.17);
        beak.castShadow = true;

        for (const s of [-1, 1]) {
            const eyeRing = new THREE.Mesh(new THREE.CylinderGeometry(0.034, 0.034, 0.016, 10), eyeGoldMat);
            eyeRing.rotation.z = Math.PI / 2;
            eyeRing.rotation.y = s * 0.28;
            eyeRing.position.set(-0.02 + s * 0.105, 0.455, 0.05);

            const pupil = new THREE.Mesh(new THREE.CylinderGeometry(0.017, 0.017, 0.02, 8), trimMat);
            pupil.rotation.z = Math.PI / 2;
            pupil.rotation.y = s * 0.28;
            pupil.position.set(-0.02 + s * 0.108, 0.455, 0.05);
            crow.add(eyeRing, pupil);
        }

        crow.add(legR, legL, clawL, torso, belt, tail, armL, cuffL, handL, armR, handR, ruff, head, beak);
        g.add(crow);

        g.userData.hoverLabel = 'Plot Tống tiền (Extortion) đã lật — Phe Quạ (+1 lá bài rút thêm ở Evening)';
        return g;
    }

    if (p.type === 'Raid') {
        // HÌNH 3: Plot Tập kích (Raid) đã lật — Thanh kiếm chuôi vàng cam đan chéo thanh rìu hai lưỡi đen-vàng cam
        const weapons = new THREE.Group();
        weapons.position.set(0, 0.17, 0.02);
        weapons.rotation.x = -0.58; // Nghiêng hướng lên góc nhìn camera chiến thuật

        const steelMat = new THREE.MeshStandardMaterial({ color: 0xaab4bf, metalness: 0.48, roughness: 0.36, flatShading: true });
        const darkSteelMat = new THREE.MeshStandardMaterial({ color: 0x4b525c, metalness: 0.4, roughness: 0.5, flatShading: true });
        const goldHiltMat = new THREE.MeshStandardMaterial({ color: 0xe68b24, metalness: 0.32, roughness: 0.42, flatShading: true });
        const blackHaftMat = new THREE.MeshStandardMaterial({ color: 0x120d16, roughness: 0.85, flatShading: true });
        const bronzeAxeMat = new THREE.MeshStandardMaterial({ color: 0x994e3b, metalness: 0.28, roughness: 0.48, flatShading: true });
        const axeEdgeMat = new THREE.MeshStandardMaterial({ color: 0xc5b8b2, metalness: 0.45, roughness: 0.35, flatShading: true });

        // 1. Thanh kiếm bản rộng chuôi vàng cam (nghiêng chéo /)
        const sword = new THREE.Group();
        sword.rotation.z = -0.68;
        sword.position.z = -0.018;

        const blade = new THREE.Mesh(new THREE.BoxGeometry(0.095, 0.44, 0.024), steelMat);
        blade.position.y = -0.06;
        blade.castShadow = true;
        const fuller = new THREE.Mesh(new THREE.BoxGeometry(0.026, 0.34, 0.028), darkSteelMat);
        fuller.position.y = -0.03;
        const bladeTip = new THREE.Mesh(new THREE.ConeGeometry(0.068, 0.14, 4), steelMat);
        bladeTip.scale.set(1.0, 1.0, 0.36);
        bladeTip.rotation.z = Math.PI;
        bladeTip.rotation.y = Math.PI / 4;
        bladeTip.position.y = -0.35;
        bladeTip.castShadow = true;

        const guard = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.044, 0.046), goldHiltMat);
        guard.position.y = 0.17;
        guard.castShadow = true;
        const grip = new THREE.Mesh(new THREE.CylinderGeometry(0.028, 0.032, 0.14, 8), goldHiltMat);
        grip.position.y = 0.26;
        const pommel = new THREE.Mesh(new THREE.DodecahedronGeometry(0.046, 0), goldHiltMat);
        pommel.position.y = 0.345;

        sword.add(blade, fuller, bladeTip, guard, grip, pommel);

        // 2. Thanh rìu chiến hai lưỡi cán đen + chuôi cam vàng + lưỡi đồng cam-xám (đan chéo \ lên trên kiếm)
        const axe = new THREE.Group();
        axe.rotation.z = 0.72;
        axe.position.z = 0.022;

        const haft = new THREE.Mesh(new THREE.CylinderGeometry(0.034, 0.038, 0.64, 8), blackHaftMat);
        haft.castShadow = true;
        const axePommel = new THREE.Mesh(new THREE.DodecahedronGeometry(0.052, 0), goldHiltMat);
        axePommel.position.y = -0.33;
        const axeTopCap = new THREE.Mesh(new THREE.ConeGeometry(0.038, 0.075, 6), goldHiltMat);
        axeTopCap.position.y = 0.35;

        for (const s of [-1, 1]) {
            const innerBlade = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.16, 0.032, 12, 1, false, 0, Math.PI * 0.72), bronzeAxeMat);
            innerBlade.rotation.x = Math.PI / 2;
            innerBlade.rotation.z = s > 0 ? -Math.PI * 0.36 : Math.PI * 0.64;
            innerBlade.position.set(s * 0.04, 0.12, 0);
            innerBlade.castShadow = true;

            const outerEdge = new THREE.Mesh(new THREE.TorusGeometry(0.165, 0.02, 6, 12, Math.PI * 0.72), axeEdgeMat);
            outerEdge.rotation.z = s > 0 ? -Math.PI * 0.36 : Math.PI * 0.64;
            outerEdge.position.set(s * 0.04, 0.12, 0);
            outerEdge.castShadow = true;

            const collar = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.08, 0.05), blackHaftMat);
            collar.position.set(0, 0.12, 0);
            axe.add(innerBlade, outerEdge, collar);
        }

        axe.add(haft, axePommel, axeTopCap);
        weapons.add(sword, axe);
        g.add(weapons);

        g.userData.hoverLabel = 'Plot Tập kích (Raid) đã lật — Phe Quạ (khi bị phá sẽ gọi quân Quạ ở mọi bãi kề)';
        return g;
    }

    if (p.type === 'Snare') {
        // HÌNH 4: Plot Bẫy (Snare) đã lật — Bẫy thú răng cưa bằng thép đang mở toạc kèm thanh lò xo đồng & bàn đạp tròn ở giữa
        const steelJawMat = new THREE.MeshStandardMaterial({ color: 0xdce2e8, metalness: 0.45, roughness: 0.34, flatShading: true });
        const toothMat = new THREE.MeshStandardMaterial({ color: 0xf4f7fa, metalness: 0.35, roughness: 0.3, flatShading: true });
        const springMat = new THREE.MeshStandardMaterial({ color: 0xc97232, metalness: 0.3, roughness: 0.45, flatShading: true });
        const panMat = new THREE.MeshStandardMaterial({ color: 0xc4cbd4, metalness: 0.42, roughness: 0.38, flatShading: true });
        const hingeMat = new THREE.MeshStandardMaterial({ color: 0x221926, roughness: 0.7, flatShading: true });

        // Thanh ngang lò xo màu đồng cam nối 2 chốt bản lề
        const crossBar = new THREE.Mesh(new THREE.BoxGeometry(0.058, 0.024, 0.56), springMat);
        crossBar.position.y = 0.044;
        crossBar.rotation.y = 0.36;
        crossBar.castShadow = true;
        g.add(crossBar);

        for (const s of [-1, 1]) {
            const hinge = new THREE.Mesh(new THREE.CylinderGeometry(0.042, 0.046, 0.05, 8), hingeMat);
            hinge.position.set(Math.sin(0.36) * s * 0.27, 0.05, Math.cos(0.36) * s * 0.27);
            g.add(hinge);
        }

        // Bàn đạp tròn bằng bạc ngay chính giữa bẫy
        const panRim = new THREE.Mesh(new THREE.CylinderGeometry(0.108, 0.112, 0.028, 14), hingeMat);
        panRim.position.y = 0.052;
        const panTop = new THREE.Mesh(new THREE.CylinderGeometry(0.094, 0.094, 0.034, 14), panMat);
        panTop.position.y = 0.056;
        panTop.castShadow = true;
        g.add(panRim, panTop);

        // Hai hàm kẹp bán nguyệt mở toạc sang hai bên kèm hàm răng cưa nhọn hoắt chĩa vào trong
        const trapGroup = new THREE.Group();
        trapGroup.rotation.y = 0.36;
        for (const side of [-1, 1]) {
            const jawArc = new THREE.Mesh(
                new THREE.TorusGeometry(0.265, 0.026, 6, 14, Math.PI * 0.88),
                steelJawMat);
            jawArc.rotation.x = Math.PI / 2 - side * 0.22;
            jawArc.rotation.z = side > 0 ? -Math.PI * 0.44 : Math.PI * 0.56;
            jawArc.position.y = 0.072;
            jawArc.castShadow = true;
            trapGroup.add(jawArc);

            // 5 chiếc răng cưa thép trên mỗi hàm kẹp
            for (let t = 0; t < 5; t++) {
                const a = (side > 0 ? 0 : Math.PI) + (t - 2) * 0.34;
                const tx = Math.cos(a) * 0.245;
                const tz = Math.sin(a) * 0.245;
                const tooth = new THREE.Mesh(new THREE.ConeGeometry(0.032, 0.088, 4), toothMat);
                tooth.position.set(tx, 0.108, tz);
                tooth.lookAt(0, 0.18, 0);
                tooth.rotateX(Math.PI / 2);
                tooth.castShadow = true;
                trapGroup.add(tooth);
            }
        }
        g.add(trapGroup);

        g.userData.hoverLabel = 'Plot Bẫy (Snare) đã lật — Phe Quạ (khóa đặt quân mới & cấm địch di chuyển rời bãi)';
        return g;
    }

    // Dự phòng nếu Bomb hiện trạng thái ngửa: quả bom sắt đen ngòi nổ cam sáng trên nền vòng tròn tím
    const bombBody = new THREE.Mesh(
        new THREE.SphereGeometry(0.20, 12, 10),
        new THREE.MeshStandardMaterial({ color: 0x1b1721, metalness: 0.45, roughness: 0.42, flatShading: true }));
    bombBody.position.y = 0.21;
    bombBody.castShadow = true;
    const bombCap = new THREE.Mesh(
        new THREE.CylinderGeometry(0.055, 0.065, 0.06, 8),
        new THREE.MeshStandardMaterial({ color: 0x3b3345, metalness: 0.5, roughness: 0.4 }));
    bombCap.position.set(0.04, 0.40, 0);
    bombCap.rotation.z = -0.25;
    const spark = new THREE.Mesh(
        new THREE.DodecahedronGeometry(0.055, 0),
        new THREE.MeshStandardMaterial({ color: 0xffb300, emissive: 0xff6d00, emissiveIntensity: 0.9, roughness: 0.3 }));
    spark.position.set(0.09, 0.46, 0);
    g.add(bombBody, bombCap, spark);
    g.userData.hoverLabel = 'Plot Bom (Bomb) — Phe Quạ';
    return g;
}

function makePlot2dSprite(p) {
    const mode = p.isRevealed ? 'rev' : (p.isKnownToViewer ? 'owner' : 'enemy');
    const cacheKey = `${mode}:${p.type}`;
    let tex = ctx.plotSpriteCache.get(cacheKey);
    if (!tex) {
        const S = 256;
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = S;
        const g = canvas.getContext('2d');
        const cx = 118, cy = 122, r = 92;

        if (mode === 'owner') {
            // Hình 2: Góc nhìn Tộc Quạ khi Plot đang úp — viền lượn đen đậm bao quanh icon thật của Plot + dấu '?' trắng viền đen
            g.save();
            g.fillStyle = '#0d0714';
            const lobes = 7;
            for (let i = 0; i < lobes; i++) {
                const a = (i / lobes) * Math.PI * 2 - 0.3;
                g.beginPath();
                g.arc(cx + Math.cos(a) * 26, cy + Math.sin(a) * 24, r - 14, 0, Math.PI * 2);
                g.fill();
            }
            g.beginPath();
            g.arc(cx, cy, r + 9, 0, Math.PI * 2);
            g.fill();

            g.fillStyle = '#9774be';
            for (let i = 0; i < lobes; i++) {
                const a = (i / lobes) * Math.PI * 2 - 0.3;
                g.beginPath();
                g.arc(cx + Math.cos(a) * 24, cy + Math.sin(a) * 22, r - 22, 0, Math.PI * 2);
                g.fill();
            }
            g.beginPath();
            g.arc(cx, cy, r - 1, 0, Math.PI * 2);
            g.fill();

            const art = ctx.plotImages.get(p.type);
            if (art) {
                g.save();
                g.beginPath();
                g.arc(cx, cy, r - 4, 0, Math.PI * 2);
                g.clip();
                g.drawImage(art, cx - r + 2, cy - r + 2, (r - 2) * 2, (r - 2) * 2);
                g.restore();
            } else {
                const fb = { Bomb: '💣', Snare: '🪤', Extortion: '💰', Raid: '⚔' }[p.type] || '🎭';
                g.font = 'bold 96px system-ui, sans-serif';
                g.textAlign = 'center';
                g.textBaseline = 'middle';
                g.fillStyle = '#fff';
                g.fillText(fb, cx, cy + 4);
            }
            g.restore();

            // Dấu '?' trắng viền đen đậm ở góc dưới phải (giống hệt Hình 2)
            g.save();
            g.font = '900 132px Georgia, serif';
            g.textAlign = 'center';
            g.textBaseline = 'middle';
            g.lineJoin = 'round';
            g.lineWidth = 24;
            g.strokeStyle = '#0b0612';
            g.strokeText('?', 196, 174);
            g.fillStyle = '#ffffff';
            g.fillText('?', 196, 174);
            g.restore();
        } else if (mode === 'enemy') {
            // Hình 5: Góc nhìn người chơi khác khi Plot đang úp — hình tròn tím viền đen + chiếc lông vũ
            const cxe = 128, cye = 128, re = 98;
            g.beginPath();
            g.arc(cxe, cye, re + 9, 0, Math.PI * 2);
            g.fillStyle = '#0e0816';
            g.fill();

            g.beginPath();
            g.arc(cxe, cye, re, 0, Math.PI * 2);
            g.fillStyle = '#9270ba';
            g.fill();

            const featherImg = ctx.plotImages.get('HiddenFeather');
            if (featherImg) {
                g.save();
                g.beginPath();
                g.arc(cxe, cye, re - 1, 0, Math.PI * 2);
                g.clip();
                g.drawImage(featherImg, cxe - re, cye - re, re * 2, re * 2);
                g.restore();
            } else {
                // Vẽ lông vũ dự phòng sắc nét nếu chưa chép ảnh lông vũ
                g.save();
                g.translate(cxe, cye);
                g.rotate(-0.62);
                g.beginPath();
                g.moveTo(0, -64);
                g.quadraticCurveTo(34, -18, 12, 54);
                g.lineTo(0, 70);
                g.lineTo(-4, 52);
                g.quadraticCurveTo(-32, -16, 0, -64);
                g.fillStyle = '#a7c3dc';
                g.fill();
                g.lineWidth = 6;
                g.strokeStyle = '#140c1f';
                g.stroke();
                g.beginPath();
                g.moveTo(0, -58);
                g.lineTo(-2, 72);
                g.stroke();
                g.restore();
            }
        } else {
            // Đã lật ngửa (Revealed): đĩa tròn 2D có viền đen sắc nét như trong Hình 11
            const cxr = 128, cyr = 128, rr = 98;
            g.beginPath();
            g.arc(cxr, cyr, rr + 9, 0, Math.PI * 2);
            g.fillStyle = '#0e0816';
            g.fill();

            g.beginPath();
            g.arc(cxr, cyr, rr, 0, Math.PI * 2);
            g.fillStyle = '#9270ba';
            g.fill();

            const art = ctx.plotImages.get(p.type);
            if (art) {
                g.save();
                g.beginPath();
                g.arc(cxr, cyr, rr - 1, 0, Math.PI * 2);
                g.clip();
                g.drawImage(art, cxr - rr, cyr - rr, rr * 2, rr * 2);
                g.restore();
            } else {
                const fb = { Bomb: '💣', Snare: '🪤', Extortion: '💰', Raid: '⚔' }[p.type] || '!';
                g.font = 'bold 98px system-ui, sans-serif';
                g.textAlign = 'center';
                g.textBaseline = 'middle';
                g.fillStyle = '#fff';
                g.fillText(fb, cxr, cyr + 4);
            }
        }

        tex = new THREE.CanvasTexture(canvas);
        tex.colorSpace = THREE.SRGBColorSpace;
        tex.userData = { shared: true };
        ctx.plotSpriteCache.set(cacheKey, tex);
    }

    const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthTest: false });
    mat.userData = { shared: false };
    const sprite = new THREE.Sprite(mat);
    sprite.scale.setScalar(0.76);
    sprite.renderOrder = 9;
    return sprite;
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

// ----------------------------------------------------------------------------- Khí quyển 3 buổi: Birdsong (Bình minh) · Daylight (Ban ngày) · Evening (Buổi tối)

const _tmpColor = new THREE.Color();
const _tmpVec = new THREE.Vector3();
const _lanternLitColor = new THREE.Color(0xffe7a8);
const _lanternUnlitColor = new THREE.Color(0x6e563b);

export function setBoardPhase(phaseName) {
    if (!ctx) return;
    const normalized = PHASE_ATMOSPHERES[phaseName] ? phaseName : 'Daylight';
    ctx.atmosphere.targetPhase = normalized;
    if (ctx.host) {
        ctx.host.setAttribute('data-time-phase', normalized);
    }
}

function makeSoftRadialTexture(stops) {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 128;
    const g = canvas.getContext('2d');
    const grad = g.createRadialGradient(64, 64, 2, 64, 64, 64);
    for (const [offset, color] of stops) {
        grad.addColorStop(offset, color);
    }
    g.fillStyle = grad;
    g.fillRect(0, 0, 128, 128);
    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

function makeSunbeamTexture() {
    const canvas = document.createElement('canvas');
    canvas.width = 128;
    canvas.height = 256;
    const g = canvas.getContext('2d');

    // Mềm dần theo cả trục ngang (côn tia nắng) và trục dọc (tan dần khi chạm mặt đất)
    const img = g.createImageData(128, 256);
    const d = img.data;
    for (let y = 0; y < 256; y++) {
        const v = y / 255; // 0 trên trời -> 1 dưới đất
        const vFade = Math.sin(Math.pow(v, 0.72) * Math.PI);
        for (let x = 0; x < 128; x++) {
            const u = Math.abs((x - 63.5) / 63.5);
            const uFade = Math.max(0, 1 - u * u);
            const a = Math.round(255 * vFade * uFade * uFade * 0.85);
            const idx = (y * 128 + x) * 4;
            d[idx] = 255;
            d[idx + 1] = 206;
            d[idx + 2] = 132;
            d[idx + 3] = a;
        }
    }
    g.putImageData(img, 0, 0);
    const tex = new THREE.CanvasTexture(canvas);
    tex.colorSpace = THREE.SRGBColorSpace;
    return tex;
}

/**
 * Dựng 1 cột đèn lồng gỗ nhỏ nhắn ven rìa Tây-Nam của mỗi bãi trống (ngoài vùng đặt quân & ô xây dựng).
 * Ban ngày là đèn gỗ trang trí; sang buổi tối (Evening) đèn tự thắp lửa vàng cam ấm áp và hắt quầng sáng lên mặt bãi!
 */
function addClearingLantern(scene, pos, radius, clearingId, isBurrow) {
    if (!ctx.atmosphere._sharedLantern) {
        ctx.atmosphere._sharedLantern = {
            woodMat: new THREE.MeshStandardMaterial({ color: 0x3b2616, roughness: 0.92 }),
            ironMat: new THREE.MeshStandardMaterial({ color: 0x242124, roughness: 0.65, metalness: 0.35 }),
            postGeo: new THREE.CylinderGeometry(0.036, 0.048, 0.72, 7),
            armGeo: new THREE.BoxGeometry(0.24, 0.038, 0.038),
            capGeo: new THREE.ConeGeometry(0.115, 0.085, 6),
            bulbGeo: new THREE.CylinderGeometry(0.068, 0.056, 0.15, 8),
            glowTex: makeSoftRadialTexture([
                [0.0, 'rgba(255, 232, 162, 1.0)'],
                [0.32, 'rgba(255, 168, 56, 0.68)'],
                [0.68, 'rgba(255, 120, 24, 0.18)'],
                [1.0, 'rgba(255, 100, 12, 0.0)']
            ])
        };
    }

    const sh = ctx.atmosphere._sharedLantern;
    const baseY = isBurrow ? 0.19 : 0.012;
    const group = new THREE.Group();
    group.position.set(pos.x - radius * 1.04, baseY, pos.z + radius * 0.34);
    group.rotation.y = -0.35;

    const post = new THREE.Mesh(sh.postGeo, sh.woodMat);
    post.position.y = 0.36;
    post.castShadow = true;

    const arm = new THREE.Mesh(sh.armGeo, sh.woodMat);
    arm.position.set(0.09, 0.70, 0);
    arm.castShadow = true;

    const cap = new THREE.Mesh(sh.capGeo, sh.ironMat);
    cap.position.set(0.17, 0.655, 0);

    const bulbMat = new THREE.MeshStandardMaterial({
        color: _lanternUnlitColor.clone(),
        emissive: new THREE.Color(0xff9624),
        emissiveIntensity: 0,
        roughness: 0.32
    });
    const bulb = new THREE.Mesh(sh.bulbGeo, bulbMat);
    bulb.position.set(0.17, 0.555, 0);

    const haloMat = new THREE.SpriteMaterial({
        map: sh.glowTex,
        color: 0xffb84d,
        transparent: true,
        opacity: 0,
        blending: THREE.AdditiveBlending,
        depthWrite: false
    });
    const halo = new THREE.Sprite(haloMat);
    halo.position.set(0.17, 0.555, 0);
    halo.scale.set(0.88, 0.88, 1);
    halo.visible = false;

    group.add(post, arm, cap, bulb, halo);
    scene.add(group);

    // Quầng sáng ấm áp hắt tròn trên nền đất của bãi trống vào buổi tối
    const poolMat = new THREE.MeshBasicMaterial({
        map: sh.glowTex,
        color: 0xffab40,
        transparent: true,
        opacity: 0,
        blending: THREE.AdditiveBlending,
        depthWrite: false
    });
    const pool = new THREE.Mesh(new THREE.PlaneGeometry(radius * 2.55, radius * 2.55), poolMat);
    pool.rotation.x = -Math.PI / 2;
    pool.position.set(pos.x, isBurrow ? 0.205 : 0.022, pos.z);
    pool.visible = false;
    scene.add(pool);

    ctx.atmosphere.lanterns.push({
        bulbMat,
        halo,
        haloMat,
        pool,
        poolMat,
        seed: clearingId * 1.91 + 0.7
    });
}

function buildPhaseAtmosphereProps(scene, riverPoints) {
    const atm = ctx.atmosphere;

    // 1. Bốn nguồn PointLight lửa đèn lồng ấm áp phủ đều 4 cụm bãi trống vào pha Evening (tối ưu shader, giữ 60 FPS)
    const nightLightCoords = [
        [-13.4, 3.0, 0.2],   // Cụm Hang ngầm Burrow & rìa Tây
        [-4.5, 3.4, -3.6],   // Cụm Tây-Bắc / Trung tâm
        [4.2, 3.4, -3.4],    // Cụm Đông-Bắc
        [0.8, 3.4, 4.6]      // Cụm Nam & Đông-Nam
    ];
    for (let i = 0; i < nightLightCoords.length; i++) {
        const [lx, ly, lz] = nightLightCoords[i];
        const pl = new THREE.PointLight(0xffa43b, 0, 17.5, 1.45);
        pl.position.set(lx, ly, lz);
        scene.add(pl);
        atm.nightLights.push({ light: pl, seed: i * 2.13 });
    }

    // 2. Các luồng tia nắng Bình minh (Birdsong) chiếu xiên từ chân trời phía Đông (+X, +Y) xuống tán rừng
    const beamTex = makeSunbeamTexture();
    const beamSpecs = [
        { x: 8.5, y: 6.2, z: -7.2, w: 4.8, h: 16.5, op: 0.20 },
        { x: 5.2, y: 5.8, z: -2.4, w: 5.4, h: 15.8, op: 0.18 },
        { x: 9.4, y: 6.0, z: 3.1, w: 4.6, h: 16.2, op: 0.19 },
        { x: 1.4, y: 5.6, z: -5.8, w: 4.4, h: 15.2, op: 0.16 },
        { x: 2.8, y: 5.5, z: 4.6, w: 4.8, h: 15.0, op: 0.16 },
        { x: -3.5, y: 5.4, z: -0.8, w: 4.5, h: 14.6, op: 0.14 }
    ];
    for (let i = 0; i < beamSpecs.length; i++) {
        const b = beamSpecs[i];
        const mat = new THREE.MeshBasicMaterial({
            map: beamTex,
            color: 0xffcb85,
            transparent: true,
            opacity: 0,
            blending: THREE.AdditiveBlending,
            depthWrite: false,
            side: THREE.DoubleSide
        });
        const mesh = new THREE.Mesh(new THREE.PlaneGeometry(b.w, b.h), mat);
        mesh.position.set(b.x, b.y, b.z);
        mesh.rotation.z = -0.58; // Nghiêng xiên từ mặt trời mọc hướng Đông (+X) đổ xuống hướng Tây (-X)
        mesh.rotation.y = 0.16 * ((i % 3) - 1);
        mesh.visible = false;
        scene.add(mesh);
        atm.sunbeams.push({ mesh, mat, baseOp: b.op, seed: i * 1.37 });
    }

    // 3. Các dải sương mù bình minh là là trên dòng sông, hồ nước & bìa rừng vào pha Birdsong
    const mistTex = makeSoftRadialTexture([
        [0.0, 'rgba(255, 226, 198, 0.58)'],
        [0.45, 'rgba(245, 204, 176, 0.28)'],
        [1.0, 'rgba(235, 190, 165, 0.0)']
    ]);
    const mistCoords = [
        [-9.8, 0.42, 7.6, 10.5],
        [-5.2, 0.38, 6.2, 8.6],
        [1.2, 0.40, 2.8, 8.2],
        [0.8, 0.38, -3.5, 8.5],
        [1.8, 0.44, -8.5, 9.5],
        [-10.5, 0.48, -7.8, 11.0],
        [9.8, 0.46, -6.5, 10.2],
        [10.4, 0.45, 5.8, 10.4],
        [-13.2, 0.44, -1.5, 9.6],
        [-3.5, 0.50, -10.2, 11.5]
    ];
    if (riverPoints && riverPoints.length > 10) {
        for (let k = 12; k < riverPoints.length; k += 24) {
            const rp = riverPoints[k];
            mistCoords.push([rp.x, 0.34, rp.z, 7.4]);
        }
    }
    for (let i = 0; i < mistCoords.length; i++) {
        const [mx, my, mz, mSize] = mistCoords[i];
        const mat = new THREE.MeshBasicMaterial({
            map: mistTex,
            color: 0xffdfc4,
            transparent: true,
            opacity: 0,
            depthWrite: false
        });
        const plane = new THREE.Mesh(new THREE.PlaneGeometry(mSize, mSize * 0.72), mat);
        plane.rotation.x = -Math.PI / 2;
        plane.rotation.z = (i * 0.7) % Math.PI;
        plane.position.set(mx, my, mz);
        plane.visible = false;
        scene.add(plane);
        atm.mistClouds.push({ mesh: plane, mat, baseX: mx, baseZ: mz, seed: i * 1.19 });
    }

    // 4. Hạt bụi nắng vàng bay lơ lửng trong nắng sớm Birdsong (96 hạt)
    const particleTex = makeSoftRadialTexture([
        [0.0, 'rgba(255, 255, 240, 1.0)'],
        [0.35, 'rgba(255, 232, 150, 0.75)'],
        [1.0, 'rgba(255, 200, 90, 0.0)']
    ]);
    let pSeed = 7719;
    const prand = () => (pSeed = (pSeed * 16807) % 2147483647) / 2147483647;

    const dawnCount = 96;
    const dawnPos = new Float32Array(dawnCount * 3);
    const dawnBase = [];
    for (let i = 0; i < dawnCount; i++) {
        const x = -15 + prand() * 28;
        const y = 0.5 + prand() * 5.2;
        const z = -11 + prand() * 22;
        dawnPos[i * 3] = x;
        dawnPos[i * 3 + 1] = y;
        dawnPos[i * 3 + 2] = z;
        dawnBase.push({ x, y, z, phase: prand() * Math.PI * 2, speed: 0.25 + prand() * 0.35 });
    }
    const dawnGeo = new THREE.BufferGeometry();
    dawnGeo.setAttribute('position', new THREE.BufferAttribute(dawnPos, 3));
    const dawnMat = new THREE.PointsMaterial({
        map: particleTex,
        color: 0xffd28a,
        size: 0.42,
        transparent: true,
        opacity: 0,
        blending: THREE.AdditiveBlending,
        depthWrite: false
    });
    const dawnPoints = new THREE.Points(dawnGeo, dawnMat);
    dawnPoints.visible = false;
    scene.add(dawnPoints);
    atm.dawnMotes = { points: dawnPoints, geo: dawnGeo, mat: dawnMat, base: dawnBase };

    // 5. Đàn đom đóm rừng đêm (120 con) lập lòe xanh vàng khắp rừng & ven sông vào pha Evening
    const fireflyTex = makeSoftRadialTexture([
        [0.0, 'rgba(255, 255, 210, 1.0)'],
        [0.32, 'rgba(212, 255, 98, 0.85)'],
        [0.72, 'rgba(136, 230, 64, 0.25)'],
        [1.0, 'rgba(90, 200, 40, 0.0)']
    ]);
    const ffCount = 120;
    const ffPos = new Float32Array(ffCount * 3);
    const ffBase = [];
    for (let i = 0; i < ffCount; i++) {
        const x = -16 + prand() * 30;
        const y = 0.45 + prand() * 3.6;
        const z = -12 + prand() * 24;
        ffPos[i * 3] = x;
        ffPos[i * 3 + 1] = y;
        ffPos[i * 3 + 2] = z;
        ffBase.push({
            x, y, z,
            rx: 0.5 + prand() * 1.1,
            rz: 0.5 + prand() * 1.1,
            phase: prand() * Math.PI * 2,
            speed: 0.45 + prand() * 0.65
        });
    }
    const ffGeo = new THREE.BufferGeometry();
    ffGeo.setAttribute('position', new THREE.BufferAttribute(ffPos, 3));
    const ffMat = new THREE.PointsMaterial({
        map: fireflyTex,
        color: 0xdcff78,
        size: 0.52,
        transparent: true,
        opacity: 0,
        blending: THREE.AdditiveBlending,
        depthWrite: false
    });
    const ffPoints = new THREE.Points(ffGeo, ffMat);
    ffPoints.visible = false;
    scene.add(ffPoints);
    atm.fireflies = { points: ffPoints, geo: ffGeo, mat: ffMat, base: ffBase };
}

function updateAtmosphere(dt, timeSec) {
    if (!ctx || !ctx.atmosphere) return;
    const atm = ctx.atmosphere;
    const preset = PHASE_ATMOSPHERES[atm.targetPhase] || PHASE_ATMOSPHERES.Daylight;
    const k = 1 - Math.exp(-2.6 * dt);

    // 1. Chuyển mượt bầu trời, sương mù, hướng nắng/trăng (bóng đổ xoay theo buổi) & màu mặt nước sông/hồ
    ctx.scene.background.lerp(_tmpColor.setHex(preset.bgColor), k);
    ctx.scene.fog.color.lerp(_tmpColor.setHex(preset.fogColor), k);
    ctx.scene.fog.near = THREE.MathUtils.lerp(ctx.scene.fog.near, preset.fogNear, k);
    ctx.scene.fog.far = THREE.MathUtils.lerp(ctx.scene.fog.far, preset.fogFar, k);

    ctx.hemiLight.color.lerp(_tmpColor.setHex(preset.hemiSky), k);
    ctx.hemiLight.groundColor.lerp(_tmpColor.setHex(preset.hemiGround), k);
    ctx.hemiLight.intensity = THREE.MathUtils.lerp(ctx.hemiLight.intensity, preset.hemiIntensity, k);

    ctx.sun.color.lerp(_tmpColor.setHex(preset.sunColor), k);
    ctx.sun.intensity = THREE.MathUtils.lerp(ctx.sun.intensity, preset.sunIntensity, k);
    ctx.sun.position.lerp(_tmpVec.set(preset.sunPos[0], preset.sunPos[1], preset.sunPos[2]), k);

    ctx.rimLight.color.lerp(_tmpColor.setHex(preset.rimColor), k);
    ctx.rimLight.intensity = THREE.MathUtils.lerp(ctx.rimLight.intensity, preset.rimIntensity, k);
    ctx.rimLight.position.lerp(_tmpVec.set(preset.rimPos[0], preset.rimPos[1], preset.rimPos[2]), k);

    for (const wm of ctx.waterMaterials) {
        wm.color.lerp(_tmpColor.setHex(preset.waterColor), k);
        wm.emissive.lerp(_tmpColor.setHex(preset.waterEmissive), k);
    }

    atm.dawnWeight = THREE.MathUtils.lerp(atm.dawnWeight, preset.dawnWeight, k);
    atm.nightWeight = THREE.MathUtils.lerp(atm.nightWeight, preset.nightWeight, k);

    // 2. Hiệu ứng Bình minh (Birdsong): Tia nắng sớm xiên qua rừng + Sương sớm trôi nhẹ + Bụi nắng vàng
    const showDawn = atm.dawnWeight > 0.008;
    for (const b of atm.sunbeams) {
        b.mesh.visible = showDawn;
        if (showDawn) {
            const pulse = 0.82 + 0.18 * Math.sin(timeSec * 0.9 + b.seed);
            b.mat.opacity = b.baseOp * atm.dawnWeight * pulse;
        }
    }
    for (const m of atm.mistClouds) {
        m.mesh.visible = showDawn;
        if (showDawn) {
            m.mesh.position.x = m.baseX + Math.sin(timeSec * 0.22 + m.seed) * 0.85;
            m.mesh.position.z = m.baseZ + Math.cos(timeSec * 0.17 + m.seed) * 0.55;
            m.mat.opacity = 0.28 * atm.dawnWeight * (0.85 + 0.15 * Math.sin(timeSec * 0.5 + m.seed));
        }
    }
    if (atm.dawnMotes) {
        atm.dawnMotes.points.visible = showDawn;
        if (showDawn) {
            atm.dawnMotes.mat.opacity = 0.72 * atm.dawnWeight;
            const arr = atm.dawnMotes.geo.attributes.position.array;
            const base = atm.dawnMotes.base;
            for (let i = 0; i < base.length; i++) {
                const p = base[i];
                arr[i * 3] = p.x + Math.sin(timeSec * p.speed + p.phase) * 0.45;
                arr[i * 3 + 1] = 0.4 + ((p.y + timeSec * p.speed * 0.55) % 5.2);
                arr[i * 3 + 2] = p.z + Math.cos(timeSec * p.speed * 0.8 + p.phase) * 0.45;
            }
            atm.dawnMotes.geo.attributes.position.needsUpdate = true;
        }
    }

    // 3. Hiệu ứng Buổi tối (Evening): Thắp sáng 13 đèn lồng bãi trống + Ánh lửa bập bùng + Đom đóm bay lập lòe
    const showNight = atm.nightWeight > 0.008;
    for (const nl of atm.nightLights) {
        if (showNight) {
            const flicker = 0.92 + 0.08 * Math.sin(timeSec * 5.2 + nl.seed) + 0.04 * Math.sin(timeSec * 11.7 + nl.seed);
            nl.light.intensity = 2.35 * atm.nightWeight * flicker;
        } else {
            nl.light.intensity = 0;
        }
    }
    for (const lt of atm.lanterns) {
        lt.halo.visible = showNight;
        lt.pool.visible = showNight;
        lt.bulbMat.color.lerpColors(_lanternUnlitColor, _lanternLitColor, atm.nightWeight);
        if (showNight) {
            const flicker = 0.88 + 0.12 * Math.sin(timeSec * 6.4 + lt.seed) + 0.05 * Math.cos(timeSec * 13.1 + lt.seed);
            lt.bulbMat.emissiveIntensity = 2.5 * atm.nightWeight * flicker;
            lt.haloMat.opacity = 0.86 * atm.nightWeight * flicker;
            lt.poolMat.opacity = 0.28 * atm.nightWeight * flicker;
        } else {
            lt.bulbMat.emissiveIntensity = 0;
        }
    }
    if (atm.fireflies) {
        atm.fireflies.points.visible = showNight;
        if (showNight) {
            const twinkle = 0.78 + 0.22 * Math.sin(timeSec * 2.4);
            atm.fireflies.mat.opacity = 0.92 * atm.nightWeight * twinkle;
            const arr = atm.fireflies.geo.attributes.position.array;
            const base = atm.fireflies.base;
            for (let i = 0; i < base.length; i++) {
                const f = base[i];
                const t = timeSec * f.speed + f.phase;
                arr[i * 3] = f.x + Math.sin(t) * f.rx;
                arr[i * 3 + 1] = f.y + Math.sin(t * 1.6 + f.phase) * 0.36;
                arr[i * 3 + 2] = f.z + Math.cos(t * 0.85) * f.rz;
            }
            atm.fireflies.geo.attributes.position.needsUpdate = true;
        }
    }
}

// ----------------------------------------------------------------------------- Sông chảy động & Động vật hoang dã (Cá nhỏ · Chim nhỏ bay quanh cây · Thỏ chạy nhảy)

const _fishPos = new THREE.Vector3();
const _fishTng = new THREE.Vector3();
const _fishNrm = new THREE.Vector3();

function makeAmbientBirdMesh(bodyHex, bellyHex, beakHex = 0xf4b942) {
    const g = new THREE.Group();
    const bodyMat = new THREE.MeshStandardMaterial({ color: bodyHex, roughness: 0.72, flatShading: true });
    const bellyMat = new THREE.MeshStandardMaterial({ color: bellyHex, roughness: 0.78, flatShading: true });
    const beakMat = new THREE.MeshStandardMaterial({ color: beakHex, roughness: 0.55 });

    const body = new THREE.Mesh(new THREE.SphereGeometry(0.062, 8, 7), bodyMat);
    body.scale.set(0.82, 0.78, 1.32);
    body.castShadow = true;

    const belly = new THREE.Mesh(new THREE.SphereGeometry(0.050, 7, 6), bellyMat);
    belly.scale.set(0.75, 0.65, 1.05);
    belly.position.set(0, -0.014, 0.008);

    const head = new THREE.Mesh(new THREE.SphereGeometry(0.044, 8, 7), bodyMat);
    head.position.set(0, 0.032, 0.072);
    head.castShadow = true;

    const beak = new THREE.Mesh(new THREE.ConeGeometry(0.016, 0.048, 5), beakMat);
    beak.rotation.x = Math.PI / 2;
    beak.position.set(0, 0.030, 0.118);

    const tail = new THREE.Mesh(new THREE.BoxGeometry(0.052, 0.012, 0.078), bodyMat);
    tail.position.set(0, 0.015, -0.095);
    tail.rotation.x = 0.25;

    // Hai cánh khớp bản lề ở vai để đập cánh mượt
    const leftWingPivot = new THREE.Group();
    leftWingPivot.position.set(-0.038, 0.018, 0.01);
    const leftWing = new THREE.Mesh(new THREE.BoxGeometry(0.145, 0.012, 0.076), bodyMat);
    leftWing.position.set(-0.072, 0, -0.006);
    leftWing.rotation.y = 0.14;
    leftWing.castShadow = true;
    leftWingPivot.add(leftWing);

    const rightWingPivot = new THREE.Group();
    rightWingPivot.position.set(0.038, 0.018, 0.01);
    const rightWing = new THREE.Mesh(new THREE.BoxGeometry(0.145, 0.012, 0.076), bodyMat);
    rightWing.position.set(0.072, 0, -0.006);
    rightWing.rotation.y = -0.14;
    rightWing.castShadow = true;
    rightWingPivot.add(rightWing);

    g.add(body, belly, head, beak, tail, leftWingPivot, rightWingPivot);
    g.userData = { leftWingPivot, rightWingPivot };
    return g;
}

function makeAmbientRabbitMesh(furHex) {
    const g = new THREE.Group();
    const furMat = new THREE.MeshStandardMaterial({ color: furHex, roughness: 0.85, flatShading: true });
    const tailMat = new THREE.MeshStandardMaterial({ color: 0xfbf8f1, roughness: 0.9 });
    const noseMat = new THREE.MeshStandardMaterial({ color: 0xe29292, roughness: 0.7 });

    const bodyPivot = new THREE.Group();
    const body = new THREE.Mesh(new THREE.SphereGeometry(0.076, 8, 7), furMat);
    body.scale.set(0.84, 0.86, 1.26);
    body.position.set(0, 0.068, 0);
    body.castShadow = true;

    const head = new THREE.Mesh(new THREE.SphereGeometry(0.052, 8, 7), furMat);
    head.position.set(0, 0.112, 0.082);
    head.castShadow = true;

    const nose = new THREE.Mesh(new THREE.SphereGeometry(0.014, 6, 5), noseMat);
    nose.position.set(0, 0.108, 0.132);

    // Hai tai dài đặc trưng của thỏ rừng
    for (const sx of [-1, 1]) {
        const ear = new THREE.Mesh(new THREE.CylinderGeometry(0.011, 0.017, 0.105, 6), furMat);
        ear.scale.set(0.75, 1, 1.25);
        ear.position.set(sx * 0.023, 0.184, 0.066);
        ear.rotation.z = -sx * 0.16;
        ear.rotation.x = -0.18;
        ear.castShadow = true;
        bodyPivot.add(ear);
    }

    const tail = new THREE.Mesh(new THREE.SphereGeometry(0.030, 7, 6), tailMat);
    tail.position.set(0, 0.074, -0.096);

    bodyPivot.add(body, head, nose, tail);
    g.add(bodyPivot);
    g.userData = { bodyPivot };
    return g;
}

function makeAmbientFishMesh(colorHex) {
    const g = new THREE.Group();
    const fishMat = new THREE.MeshStandardMaterial({
        color: colorHex,
        emissive: colorHex,
        emissiveIntensity: 0.18,
        roughness: 0.35,
        metalness: 0.15,
        flatShading: true
    });
    const finMat = new THREE.MeshStandardMaterial({
        color: 0xfff1d0,
        roughness: 0.45,
        flatShading: true
    });

    const body = new THREE.Mesh(new THREE.SphereGeometry(0.042, 8, 6), fishMat);
    body.scale.set(0.55, 0.48, 1.65);

    const dorsal = new THREE.Mesh(new THREE.ConeGeometry(0.016, 0.038, 4), finMat);
    dorsal.position.set(0, 0.022, -0.008);
    dorsal.rotation.x = -0.35;

    const tailPivot = new THREE.Group();
    tailPivot.position.set(0, 0, -0.064);
    const tail = new THREE.Mesh(new THREE.ConeGeometry(0.032, 0.056, 4), finMat);
    tail.scale.set(0.32, 1.0, 1.0);
    tail.rotation.x = Math.PI / 2;
    tail.position.set(0, 0, -0.026);
    tailPivot.add(tail);

    g.add(body, dorsal, tailPivot);
    g.userData = { tailPivot };
    return g;
}

function buildWoodlandWildlife(scene, positions, map, riverData, plantedTreeSpots = []) {
    let seed = 31415;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

    const wildlife = {
        riverCurve: riverData.curve,
        rippleRings: riverData.rippleRings || [],
        fishes: [],
        birds: [],
        rabbits: []
    };

    // 1. Đàn cá nhỏ (18 con cá suối cam/vàng/bạc) bơi lượn lách dọc dòng sông & thỉnh thoảng búng nhẹ lên mặt nước
    const fishColors = [0xf47932, 0xffb338, 0xe85338, 0xd9eef7, 0xf59b42];
    for (let i = 0; i < 18; i++) {
        const mesh = makeAmbientFishMesh(fishColors[i % fishColors.length]);
        const scale = 0.85 + rand() * 0.45;
        mesh.scale.setScalar(scale);
        scene.add(mesh);

        const upstream = i % 4 === 0; // phần lớn bơi xuôi dòng hoặc lượn ngược nước nhẹ
        wildlife.fishes.push({
            mesh,
            t: (i / 18 + rand() * 0.04) % 0.94,
            speed: (0.018 + rand() * 0.016) * (upstream ? -0.65 : 1.0),
            laneOffset: (rand() - 0.5) * 0.56,
            swayAmp: 0.06 + rand() * 0.09,
            swayFreq: 2.2 + rand() * 1.8,
            tailFreq: 11 + rand() * 5,
            phase: rand() * Math.PI * 2,
            jumpPeriod: 6.5 + rand() * 7.5,
            jumpOffset: rand() * 12.0,
            upstream
        });
    }

    // 2. Những chú chim rừng nhỏ (14 con: sẻ xanh, cổ đỏ, vàng anh, chim trắng) bay lượn quanh các tán cây
    const birdPalettes = [
        [0x4ba3e3, 0xeaf6ff], // chim xanh lam
        [0xd95b43, 0xf7e6cf], // chim cổ đỏ mùa thu
        [0xf2c14e, 0xfff6dc], // chim vàng anh
        [0xf4f1ea, 0xd8d2c5], // chim sẻ trắng
        [0x636e7b, 0xdde4ec]  // chim bạc má
    ];

    // Chọn các ngọn cây nằm phân bố đều khắp bản đồ làm tâm lượn của chim
    const chosenTrees = [];
    if (plantedTreeSpots.length > 0) {
        const step = Math.max(1, Math.floor(plantedTreeSpots.length / 14));
        for (let idx = 0; idx < plantedTreeSpots.length && chosenTrees.length < 14; idx += step) {
            chosenTrees.push(plantedTreeSpots[idx]);
        }
    }
    while (chosenTrees.length < 14) {
        const a = (chosenTrees.length / 14) * Math.PI * 2;
        chosenTrees.push({ x: -1.5 + Math.cos(a) * 8.5, z: Math.sin(a) * 6.8, topY: 1.5 });
    }

    for (let i = 0; i < chosenTrees.length; i++) {
        const tree = chosenTrees[i];
        const [bodyCol, bellyCol] = birdPalettes[i % birdPalettes.length];
        const mesh = makeAmbientBirdMesh(bodyCol, bellyCol);
        mesh.scale.setScalar(0.92 + rand() * 0.28);
        scene.add(mesh);

        wildlife.birds.push({
            mesh,
            cx: tree.x,
            cz: tree.z,
            baseY: Math.max(1.65, tree.topY + 0.45 + rand() * 0.85),
            rx: 0.95 + rand() * 1.45,
            rz: 0.85 + rand() * 1.35,
            angSpeed: (0.65 + rand() * 0.55) * (i % 2 === 0 ? 1 : -1),
            bobAmp: 0.14 + rand() * 0.16,
            bobFreq: 1.3 + rand() * 0.9,
            flapFreq: 13 + rand() * 5,
            phase: rand() * Math.PI * 2
        });
    }

    // 3. Thỏ rừng nhỏ (10 chú thỏ trắng / kem / nâu hạt dẻ) nhảy lò cò trên các thảm cỏ trống giữa rừng
    const clearingNodes = map.clearings.map(c => ({
        pos: positions.get(c.id),
        safeR: (c.isBurrow ? CLEARING_RADIUS * 1.15 : CLEARING_RADIUS) + 0.65
    }));
    const roadSegs = [];
    for (const c of map.clearings) {
        if (c.isBurrow) continue;
        for (const n of c.connections) {
            if (positions.has(n)) roadSegs.push([positions.get(c.id), positions.get(n)]);
        }
    }
    const riverSamples = riverData.samples;

    const isSafeMeadowPoint = (x, z) => {
        if (x < -14.2 || x > 10.6 || z < -9.5 || z > 9.4) return false;
        const rldx = (x - (-13.09)) / 6.3;
        const rldz = (z - 8.80) / 4.9;
        if (rldx * rldx + rldz * rldz < 1.0) return false; // tránh trọn mặt hồ Tây-Nam
        const pt = _fishPos.set(x, 0, z);
        for (const cn of clearingNodes) {
            if (cn.pos && cn.pos.distanceTo(pt) < cn.safeR) return false;
        }
        for (const [ra, rb] of roadSegs) {
            if (distToSegment(pt, ra, rb) < 0.52) return false;
        }
        for (let k = 0; k < riverSamples.length; k += 2) {
            if (riverSamples[k].distanceTo(pt) < 0.88) return false;
        }
        return true;
    };

    const rabbitMeadowCenters = [];
    for (let tries = 0; tries < 1800 && rabbitMeadowCenters.length < 10; tries++) {
        const x = -1.6 + (rand() - 0.5) * 23.0;
        const z = (rand() - 0.5) * 18.0;
        if (!isSafeMeadowPoint(x, z)) continue;
        // Cũng kiểm tra một vòng bán kính nhỏ 0.55 quanh tâm bãi cỏ đều an toàn để thỏ nhảy không đạp xuống nước
        if (!isSafeMeadowPoint(x + 0.5, z) || !isSafeMeadowPoint(x - 0.5, z) ||
            !isSafeMeadowPoint(x, z + 0.5) || !isSafeMeadowPoint(x, z - 0.5)) {
            continue;
        }
        if (rabbitMeadowCenters.some( prev => Math.hypot(prev.x - x, prev.z - z) < 2.3 )) continue;
        rabbitMeadowCenters.push({ x, z });
    }

    const rabbitFurs = [0xf5efe4, 0xd8bea0, 0xc29b75, 0xede5d8, 0xb58d67];
    for (let i = 0; i < rabbitMeadowCenters.length; i++) {
        const spot = rabbitMeadowCenters[i];
        const mesh = makeAmbientRabbitMesh(rabbitFurs[i % rabbitFurs.length]);
        mesh.scale.setScalar(0.92 + rand() * 0.22);
        mesh.position.set(spot.x, 0, spot.z);
        scene.add(mesh);

        const initAngle = rand() * Math.PI * 2;
        wildlife.rabbits.push({
            mesh,
            homeX: spot.x,
            homeZ: spot.z,
            roamR: 0.55 + rand() * 0.42,
            fromX: spot.x,
            fromZ: spot.z,
            toX: spot.x + Math.cos(initAngle) * 0.45,
            toZ: spot.z + Math.sin(initAngle) * 0.45,
            heading: initAngle,
            hopTimer: 0,
            hopDuration: 0.42 + rand() * 0.14,
            pauseTimer: rand() * 1.8, // đứng gặm cỏ / vểnh tai một nhịp rồi nhảy tiếp
            seed: rand() * 10
        });
    }

    ctx.wildlife = wildlife;
}

function updateRiverAndWildlife(dt, timeSec) {
    if (!ctx) return;

    // 1. Dòng sông chảy liên tục từ Đông-Bắc xuống hồ Tây-Nam
    if (ctx.riverFlowTex) {
        ctx.riverFlowTex.offset.y -= dt * 0.36;
    }

    const wl = ctx.wildlife;
    if (!wl) return;

    // Vòng sóng lan nhẹ tại cửa sông đổ ra hồ
    for (const rr of wl.rippleRings) {
        const p = (timeSec * 0.38 + rr.phase) % 1;
        const s = 0.65 + p * 2.6;
        rr.mesh.scale.set(s, s, 1);
        rr.mesh.material.opacity = (1 - p) * 0.32;
    }

    const nightSleep = ctx.atmosphere ? ctx.atmosphere.nightWeight : 0;
    const dayActivity = Math.max(0.18, 1 - nightSleep * 0.68);

    // 2. Cá nhỏ bơi lượn & quẫy đuôi dưới dòng sông trong
    const curve = wl.riverCurve;
    if (curve) {
        for (const f of wl.fishes) {
            f.t += f.speed * dt;
            if (f.t > 0.93) f.t -= 0.91;
            if (f.t < 0.02) f.t += 0.91;

            curve.getPointAt(f.t, _fishPos);
            curve.getTangentAt(f.t, _fishTng);
            _fishNrm.set(-_fishTng.z, 0, _fishTng.x).normalize();

            const sway = f.laneOffset * 0.55 + Math.sin(timeSec * f.swayFreq + f.phase) * f.swayAmp;
            const x = _fishPos.x + _fishNrm.x * sway;
            const z = _fishPos.z + _fishNrm.z * sway;

            // Thỉnh thoảng cá búng nhẹ lên khỏi mặt nước rồi lặn xuống
            const jCycle = (timeSec + f.jumpOffset) % f.jumpPeriod;
            let y = -0.002;
            let pitch = 0;
            if (jCycle < 0.52) {
                const u = jCycle / 0.52;
                y = Math.sin(u * Math.PI) * 0.16 - 0.002;
                pitch = Math.cos(u * Math.PI) * -0.55;
            }

            f.mesh.position.set(x, y, z);
            const dirSign = f.upstream ? -1 : 1;
            const yaw = Math.atan2(_fishTng.x * dirSign, _fishTng.z * dirSign) +
                        Math.cos(timeSec * f.swayFreq + f.phase) * 0.22 * dirSign;
            f.mesh.rotation.set(pitch, yaw, 0);
            f.mesh.userData.tailPivot.rotation.y = Math.sin(timeSec * f.tailFreq + f.phase) * 0.48;
        }
    }

    // 3. Chim nhỏ bay lượn vòng số 8 / elip quanh các tán cây & vỗ cánh
    const showBirds = nightSleep < 0.82;
    for (const b of wl.birds) {
        b.mesh.visible = showBirds;
        if (!showBirds) continue;

        const a = timeSec * b.angSpeed + b.phase;
        const nextA = a + (b.angSpeed >= 0 ? 0.06 : -0.06);

        const x = b.cx + Math.cos(a) * b.rx;
        const z = b.cz + Math.sin(a) * b.rz + Math.sin(a * 2) * 0.22;
        const y = b.baseY + Math.sin(timeSec * b.bobFreq + b.phase) * b.bobAmp;

        const nx = b.cx + Math.cos(nextA) * b.rx;
        const nz = b.cz + Math.sin(nextA) * b.rz + Math.sin(nextA * 2) * 0.22;

        b.mesh.position.set(x, y, z);
        const heading = Math.atan2(nx - x, nz - z);
        // Khi lượn xuống thì xoè cánh trượt gió, khi bay lên thì vỗ cánh nhanh sinh động
        const climbing = Math.cos(timeSec * b.bobFreq + b.phase) > -0.25;
        const flap = climbing
            ? Math.sin(timeSec * b.flapFreq + b.phase) * 0.68
            : 0.14 + Math.sin(timeSec * 3.2 + b.phase) * 0.08;

        b.mesh.rotation.set(0, heading, (b.angSpeed >= 0 ? -0.22 : 0.22));
        b.mesh.userData.leftWingPivot.rotation.z = flap;
        b.mesh.userData.rightWingPivot.rotation.z = -flap;
    }

    // 4. Thỏ rừng nhảy lò cò trên thảm cỏ, dừng lại ngửi cỏ rồi nhảy sang hướng mới
    const showRabbits = nightSleep < 0.88;
    for (const rb of wl.rabbits) {
        rb.mesh.visible = showRabbits;
        if (!showRabbits) continue;

        if (rb.pauseTimer > 0) {
            rb.pauseTimer -= dt * dayActivity;
            rb.mesh.position.y = 0;
            // Nhúc nhích nhẹ mũi/đầu khi đứng gặm cỏ
            rb.mesh.userData.bodyPivot.rotation.x = Math.sin(timeSec * 7.5 + rb.seed) * 0.05;
            if (rb.pauseTimer <= 0) {
                rb.fromX = rb.mesh.position.x;
                rb.fromZ = rb.mesh.position.z;
                const nextAng = rb.heading + (Math.sin(timeSec * 2.7 + rb.seed) * 1.9);
                const rad = (0.32 + 0.68 * Math.abs(Math.cos(timeSec * 1.3 + rb.seed))) * rb.roamR;
                rb.toX = rb.homeX + Math.cos(nextAng) * rad;
                rb.toZ = rb.homeZ + Math.sin(nextAng) * rad;
                rb.heading = Math.atan2(rb.toX - rb.fromX, rb.toZ - rb.fromZ);
                rb.hopTimer = 0;
            }
        } else {
            rb.hopTimer += dt * dayActivity;
            const u = Math.min(1, rb.hopTimer / rb.hopDuration);
            const x = THREE.MathUtils.lerp(rb.fromX, rb.toX, u);
            const z = THREE.MathUtils.lerp(rb.fromZ, rb.toZ, u);
            const hopY = Math.sin(u * Math.PI) * 0.22;

            rb.mesh.position.set(x, hopY, z);
            rb.mesh.rotation.y = rb.heading;
            rb.mesh.userData.bodyPivot.rotation.x = -Math.cos(u * Math.PI) * 0.28;

            if (u >= 1) {
                rb.mesh.position.y = 0;
                rb.mesh.userData.bodyPivot.rotation.x = 0;
                // Đôi khi nhảy liền 2 nhịp liên tiếp như thỏ thật, rồi mới dừng nghỉ 1–2.4 giây
                const doubleHop = Math.sin(timeSec * 4.1 + rb.seed) > 0.25;
                rb.pauseTimer = doubleHop ? 0.12 : (1.1 + Math.abs(Math.sin(timeSec + rb.seed)) * 1.5);
            }
        }
    }
}
