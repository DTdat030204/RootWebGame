// Tự động kiểm tra, TẢI TRƯỚC (Preload ngay tại Lobby) & giữ bền vững trạng thái ảnh tuỳ chỉnh trên toàn hệ thống
// - Mặc định ẩn toàn bộ chữ/emoji/nền fallback cũ; chỉ khi ảnh báo lỗi 404 mới bật fallback ('has-art-err' / 'has-bg-err')
// - Cache đồng bộ resolvedCache giúp gắn 'has-bg-art' ngay tức thì (0ms, không chờ microtask) khi ảnh đã được preload ở Lobby!
(() => {
    const cache = new Map();         // key -> Promise<string | null>
    const resolvedCache = new Map(); // key -> string | null (tra cứu đồng bộ 0ms)

    function extractUrl(bgValue) {
        if (!bgValue || bgValue === 'none') return null;
        const m = /url\((['"]?)(.*?)\1\)/i.exec(bgValue);
        return m && m[2] ? m[2].trim() : null;
    }

    // Tự động cắt bỏ phần lề trong suốt thừa (> 4% mỗi cạnh, vd các khung 2400x975 chỉ vẽ ở 55% giữa của Quạ)
    // để background-size: 100% 100% luôn bọc đúng tỷ lệ & vừa khít toàn bộ nội dung bên trong khung!
    function trimTransparentMargins(img, originalUrl) {
        try {
            const w = img.naturalWidth, h = img.naturalHeight;
            if (w <= 0 || h <= 0) return originalUrl;

            const scale = Math.min(1, 512 / Math.max(w, h));
            const sw = Math.max(1, Math.round(w * scale));
            const sh = Math.max(1, Math.round(h * scale));
            const cv = document.createElement('canvas');
            cv.width = sw;
            cv.height = sh;
            const ctx = cv.getContext('2d', { willReadFrequently: true });
            ctx.drawImage(img, 0, 0, sw, sh);
            const data = ctx.getImageData(0, 0, sw, sh).data;

            let minX = sw, minY = sh, maxX = -1, maxY = -1;
            for (let y = 0; y < sh; y++) {
                const row = y * sw * 4;
                for (let x = 0; x < sw; x++) {
                    if (data[row + x * 4 + 3] > 20) {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY) return originalUrl;

            const contentWFrac = (maxX - minX + 1) / sw;
            const contentHFrac = (maxY - minY + 1) / sh;
            if (contentWFrac >= 0.92 && contentHFrac >= 0.92) {
                return originalUrl;
            }

            const cropX = Math.max(0, Math.floor(minX / scale) - 2);
            const cropY = Math.max(0, Math.floor(minY / scale) - 2);
            const cropW = Math.min(w - cropX, Math.ceil((maxX - minX + 1) / scale) + 4);
            const cropH = Math.min(h - cropY, Math.ceil((maxY - minY + 1) / scale) + 4);

            const maxOut = 1400;
            const outScale = Math.min(1, maxOut / Math.max(cropW, cropH));
            const outW = Math.max(1, Math.round(cropW * outScale));
            const outH = Math.max(1, Math.round(cropH * outScale));

            const out = document.createElement('canvas');
            out.width = outW;
            out.height = outH;
            out.getContext('2d').drawImage(img, cropX, cropY, cropW, cropH, 0, 0, outW, outH);
            return out.toDataURL('image/png');
        } catch {
            return originalUrl;
        }
    }

    function isUntrimmedCatBgUrl(url) {
        return url === 'models/cat/ui/board_bg.png' ||
               url === 'models/cat/ui/left_panel_bg.png' ||
               url === 'models/cat/ui/action_tray_bg.png';
    }

    // Các bảng đã được căn tỷ lệ thủ công riêng (Mèo) thì giữ nguyên không cắt tự động để không lệch tỷ lệ đã chốt
    function shouldSkipAutoTrim(el, url) {
        if (!url || url.startsWith('data:')) return true;
        if (isUntrimmedCatBgUrl(url)) return true;
        if (el && (el.classList.contains('cat-board-modal') ||
                   el.classList.contains('cat-left-card') ||
                   el.classList.contains('cat-action-tray'))) {
            return true;
        }
        return false;
    }

    function probeImage(url, allowTrim) {
        const key = (allowTrim ? 'trim:' : 'raw:') + url;
        if (cache.has(key)) return cache.get(key);
        const p = new Promise(resolve => {
            const img = new Image();
            img.decoding = 'async';
            img.onload = () => {
                if (img.naturalWidth <= 0) {
                    resolvedCache.set(key, null);
                    resolve(null);
                    return;
                }
                const outUrl = allowTrim ? trimTransparentMargins(img, url) : url;
                resolvedCache.set(key, outUrl);
                resolve(outUrl);
            };
            img.onerror = () => {
                resolvedCache.set(key, null);
                resolve(null);
            };
            img.src = url;
        });
        cache.set(key, p);
        return p;
    }

    function applyBgSuccess(el, originalUrl, resolvedUrl) {
        el.dataset.bgArtOk = '1';
        if (resolvedUrl !== originalUrl) {
            el.dataset.bgArtUrl = resolvedUrl;
            el.style.backgroundImage = "url('" + resolvedUrl + "')";
        }
        if (el.classList.contains('has-bg-err')) el.classList.remove('has-bg-err');
        if (!el.classList.contains('has-bg-art')) el.classList.add('has-bg-art');
    }

    function applyBgError(el) {
        el.dataset.bgArtOk = '0';
        if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
        if (!el.classList.contains('has-bg-err')) el.classList.add('has-bg-err');
    }

    function checkBgElement(el) {
        if (!el || el.nodeType !== 1) return;
        const inlineBg = el.style && el.style.backgroundImage;
        const url = extractUrl(inlineBg);
        if (!url) {
            delete el.dataset.bgArtUrl;
            delete el.dataset.bgArtOk;
            if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
            if (el.classList.contains('has-bg-err')) el.classList.remove('has-bg-err');
            return;
        }
        if (el.dataset.bgArtUrl === url && el.dataset.bgArtOk !== undefined) {
            const ok = el.dataset.bgArtOk === '1';
            if (el.classList.contains('has-bg-art') !== ok) el.classList.toggle('has-bg-art', ok);
            if (el.classList.contains('has-bg-err') !== !ok) el.classList.toggle('has-bg-err', !ok);
            return;
        }

        const allowTrim = !shouldSkipAutoTrim(el, url);
        const key = (allowTrim ? 'trim:' : 'raw:') + url;
        const fb = el.dataset.bgFallback ? el.dataset.bgFallback.trim() : '';
        const fbAllowTrim = fb ? !shouldSkipAutoTrim(el, fb) : false;
        const fbKey = fb ? ((fbAllowTrim ? 'trim:' : 'raw:') + fb) : '';

        el.dataset.bgArtUrl = url;

        // Đường dẫn nhanh 0ms: nếu ảnh đã được preload từ màn hình Lobby, áp dụng đồng bộ ngay lập tức trước khi trình duyệt kịp vẽ!
        if (resolvedCache.has(key)) {
            const syncUrl = resolvedCache.get(key);
            if (syncUrl) {
                applyBgSuccess(el, url, syncUrl);
                return;
            }
            if (fb && fb !== url && resolvedCache.has(fbKey)) {
                const syncFb = resolvedCache.get(fbKey);
                if (syncFb) {
                    applyBgSuccess(el, url, syncFb);
                } else {
                    applyBgError(el);
                }
                return;
            }
            if (!fb || fb === url) {
                applyBgError(el);
                return;
            }
        }

        probeImage(url, allowTrim).then(resolvedUrl => {
            if (el.dataset.bgArtUrl !== url) return;
            if (resolvedUrl) {
                applyBgSuccess(el, url, resolvedUrl);
                return;
            }
            if (fb && fb !== url) {
                probeImage(fb, fbAllowTrim).then(fbResolved => {
                    if (el.dataset.bgArtUrl !== url) return;
                    if (fbResolved) {
                        applyBgSuccess(el, url, fbResolved);
                    } else {
                        applyBgError(el);
                    }
                });
                return;
            }
            applyBgError(el);
        });
    }

    function restoreChildImgArtClass(el) {
        if (!el || el.nodeType !== 1 || !el.children) return;
        if (el.dataset && el.dataset.bgArtOk === '1') {
            if (!el.classList.contains('has-bg-art')) el.classList.add('has-bg-art');
            if (el.classList.contains('has-bg-err')) el.classList.remove('has-bg-err');
        } else if (el.dataset && el.dataset.bgArtOk === '0') {
            if (!el.classList.contains('has-bg-err')) el.classList.add('has-bg-err');
            if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
        }
        for (let i = 0; i < el.children.length; i++) {
            const child = el.children[i];
            if (child.tagName === 'IMG' && child.dataset) {
                if (child.classList.contains('bdo-box-frame') || child.classList.contains('dmr-ready-frame')) continue;
                if (child.dataset.artOk === '1') {
                    const prev = child.previousElementSibling;
                    const cls = (prev && prev.tagName === 'SPAN') ? 'has-art' : 'has-deco-art';
                    if (!el.classList.contains(cls)) el.classList.add(cls);
                    if (el.classList.contains('has-art-err')) el.classList.remove('has-art-err');
                    if (prev && prev.tagName === 'SPAN' && prev.style.display !== 'none') {
                        prev.style.display = 'none';
                    }
                } else if (child.dataset.artErr === '1') {
                    if (!el.classList.contains('has-art-err')) el.classList.add('has-art-err');
                }
            }
        }
    }

    function scanTree(root) {
        if (!root || root.nodeType !== 1) return;
        if (root.hasAttribute && root.hasAttribute('style')) checkBgElement(root);
        restoreChildImgArtClass(root);
        const list = root.querySelectorAll ? root.querySelectorAll('[style*="background-image"]') : [];
        for (const el of list) checkBgElement(el);
    }

    function start() {
        scanTree(document.body);
        const obs = new MutationObserver(mutations => {
            for (const m of mutations) {
                if (m.type === 'attributes' && m.target) {
                    if (m.attributeName === 'style') checkBgElement(m.target);
                    else if (m.attributeName === 'class') restoreChildImgArtClass(m.target);
                } else if (m.type === 'childList') {
                    for (const node of m.addedNodes) scanTree(node);
                }
            }
        });
        obs.observe(document.body, {
            subtree: true,
            childList: true,
            attributes: true,
            attributeFilter: ['style', 'class']
        });
    }

    // Tự đo phần viền vẽ thực tế của ảnh PNG nền trong suốt (vd: models/bird/ui/decree_box_frame.png)
    // để khớp nền xanh đậm bên trong vừa khít đúng lòng khung trắng dù ảnh PNG có chừa lề trong suốt rộng hay sát mép.
    const trimBoxCache = new Map(); // src -> { topPct, rightPct, bottomPct, leftPct, trimmedDataUrl }

    function measureAndFitFrameImg(img) {
        if (!img || !img.complete || img.naturalWidth <= 0) return;
        const box = img.closest('.bdo-box');
        if (!box) return;
        const src = img.getAttribute('src') || img.currentSrc;
        if (!src) return;

        if (trimBoxCache.has(src)) {
            applyTrimmedFrame(img, box, trimBoxCache.get(src));
            return;
        }

        try {
            const w = img.naturalWidth, h = img.naturalHeight;
            const scale = Math.min(1, 512 / Math.max(w, h));
            const sw = Math.max(1, Math.round(w * scale));
            const sh = Math.max(1, Math.round(h * scale));
            const cv = document.createElement('canvas');
            cv.width = sw;
            cv.height = sh;
            const ctx = cv.getContext('2d', { willReadFrequently: true });
            ctx.drawImage(img, 0, 0, sw, sh);
            const data = ctx.getImageData(0, 0, sw, sh).data;

            let minX = sw, minY = sh, maxX = -1, maxY = -1;
            for (let y = 0; y < sh; y++) {
                const row = y * sw * 4;
                for (let x = 0; x < sw; x++) {
                    if (data[row + x * 4 + 3] > 20) {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY) return;

            // Cắt bỏ lề trong suốt bên ngoài khung trắng để khung trắng luôn ôm vừa khít đúng kích thước ô .bdo-box
            const cropX = Math.floor(minX / scale);
            const cropY = Math.floor(minY / scale);
            const cropW = Math.max(1, Math.ceil((maxX - minX + 1) / scale));
            const cropH = Math.max(1, Math.ceil((maxY - minY + 1) / scale));
            const out = document.createElement('canvas');
            out.width = cropW;
            out.height = cropH;
            out.getContext('2d').drawImage(img, cropX, cropY, cropW, cropH, 0, 0, cropW, cropH);

            const info = { trimmedDataUrl: out.toDataURL('image/png') };
            trimBoxCache.set(src, info);
            applyTrimmedFrame(img, box, info);
        } catch {
            // Giữ nguyên ảnh gốc nếu không đọc được canvas
        }
    }

    function applyTrimmedFrame(img, box, info) {
        if (info && info.trimmedDataUrl && img.dataset.trimmedApplied !== '1') {
            img.dataset.trimmedApplied = '1';
            img.src = info.trimmedDataUrl;
        }
        box.classList.add('has-custom-frame');
    }

    window.__fitDecreeBoxFrame = function (img) {
        if (!img) return;
        img.style.display = '';
        img.dataset.artOk = '1';
        measureAndFitFrameImg(img);
    };

    // =========================================================================
    // HỆ THỐNG TẢI TRƯỚC (PRELOAD) NGẦM NGAY KHI ĐANG Ở MÀN HÌNH LOBBY
    // - Nạp sẵn vào HTTP cache của trình duyệt & vào resolvedCache (kèm crop viền trước)
    // - Khi người chơi bấm Bắt đầu trận, toàn bộ khung nền + icon + bài hiện tức thì 0ms!
    // =========================================================================
    const LOBBY_BG_ASSETS = [
        // Dùng chung & Combat
        'models/common/ui/laurel_vp.png',
        'models/common/ui/move_counter_bg.png',
        'models/common/ui/move_confirm_bg.png',
        'models/common/ui/modal_btn_bg.png',
        'models/common/ui/modal_peek_btn.png',
        'models/combat/warrior_count_frame.png',
        'models/combat/bonus_hit_frame.png',
        // Mèo
        'models/cat/ui/left_panel_bg.png',
        'models/cat/ui/action_tray_bg.png',
        'models/cat/ui/build_picker_bg.png',
        'models/cat/ui/board_bg.png',
        'models/combat/theme_cat.png',
        'models/combat/score_bg_cat.png',
        // Chim
        'models/bird/ui/left_panel_bg.png',
        'models/bird/ui/mini_decree_bg.png',
        'models/bird/ui/parchment_col_bg.png',
        'models/bird/ui/decree_parchment_bg.png',
        'models/bird/ui/board_bg.png',
        'models/combat/theme_bird.png',
        'models/combat/score_bg_bird.png',
        // Quạ
        'models/corvid/ui/left_panel_bg.png',
        'models/corvid/ui/action_tray_bg.png',
        'models/corvid/ui/board_bg.png',
        'models/combat/theme_corvid.png',
        'models/combat/score_bg_corvid.png',
        // Chuột Chũi
        'models/duchy/ui/left_panel_bg.png',
        'models/duchy/ui/action_tray_bg.png',
        'models/duchy/ui/build_picker_bg.png',
        'models/duchy/ui/board_bg..png',
        // Chuột Đỏ (Lord of the Hundreds)
        'models/hundreds/ui/left_panel_bg.png',
        'models/hundreds/ui/action_tray_bg.png',
        'models/hundreds/ui/board_bg.png',
        'models/hundreds/ui/mood_modal_bg.png',
        'models/hundreds/ui/loot_modal_bg.png',
        'models/hundreds/ui/mob_die_bg.png',
        'models/combat/theme_hundreds.png',
        'models/combat/score_bg_hundreds.png',
        // Thằn Lằn
        'models/combat/theme_lizard.png',
        'models/combat/score_bg_lizard.png'
    ];

    const LOBBY_IMG_ASSETS = [
        // Dùng chung toàn bàn cờ
        'models/common/ui/icon_cards.png',
        'models/common/ui/act_move.png',
        'models/common/ui/act_battle.png',
        'models/common/ui/act_cancel.png',
        'models/common/ui/act_to_daylight.png',
        'models/common/ui/act_to_evening.png',
        'models/common/ui/act_end_turn.png',
        'models/common/ui/phase_birdsong.png',
        'models/common/ui/phase_daylight.png',
        'models/common/ui/phase_evening.png',
        'models/common/ui/suit_fox.png',
        'models/common/ui/suit_rabbit.png',
        'models/common/ui/suit_mouse.png',
        'models/common/ui/ruin_icon.png',
        'models/common/ui/score_tile_bg.png',
        'models/common/ui/score_laurel.png',
        'models/common/ui/score_current_frame.png',
        'models/common/ui/move_btn_minus.png',
        'models/common/ui/move_btn_plus.png',
        'models/common/ui/move_boot_icon.png',
        'models/common/ui/craft_hammer.png',
        'models/common/ui/item_bag.png',
        'models/common/ui/item_boot.png',
        'models/common/ui/item_crossbow.png',
        'models/common/ui/item_hammer.png',
        'models/common/ui/item_sword.png',
        'models/common/ui/item_tea.png',
        'models/common/ui/item_coin.png',
        // Mèo
        'models/cat/ui/cat_portrait.png',
        'models/cat/ui/icon_warrior.png',
        'models/cat/ui/icon_wood.png',
        'models/cat/ui/act_move.png',
        'models/cat/ui/act_build.png',
        'models/cat/ui/act_recruit.png',
        'models/cat/ui/act_battle.png',
        'models/cat/ui/act_hawks.png',
        'models/cat/ui/act_overwork.png',
        'models/cat/ui/bld_workshop.png',
        'models/cat/ui/bld_sawmill.png',
        'models/cat/ui/bld_recruiter.png',
        'models/cat/ui/score_tile_bg.png',
        'models/cat/ui/trait_field_hospital.png',
        'models/cat/ui/trait_keep.png',
        // Chim
        'models/bird/ui/icon_warrior.png',
        'models/bird/ui/leader_builder.png',
        'models/bird/ui/leader_charismatic.png',
        'models/bird/ui/leader_commander.png',
        'models/bird/ui/leader_despot.png',
        'models/bird/ui/act_move.png',
        'models/bird/ui/act_battle.png',
        'models/bird/ui/act_build_roost.png',
        'models/bird/ui/roost.png',
        'models/bird/ui/suit_fox.png',
        'models/bird/ui/suit_rabbit.png',
        'models/bird/ui/suit_mouse.png',
        'models/bird/ui/suit_bird.png',
        'models/bird/ui/decree_box_frame.png',
        'models/bird/ui/decree_quill.png',
        'models/bird/ui/trait_lords.png',
        'models/bird/ui/trait_disdain.png',
        // Quạ
        'models/corvid/ui/corvid_portrait.png',
        'models/corvid/ui/icon_warrior.png',
        'models/corvid/ui/plot_bomb.png',
        'models/corvid/ui/plot_extortion.png',
        'models/corvid/ui/plot_raid.png',
        'models/corvid/ui/plot_snare.png',
        'models/corvid/ui/plot_hidden_feather.png',
        'models/corvid/ui/plot-back.png',
        'models/corvid/ui/act_plot.png',
        'models/corvid/ui/act_trick.png',
        'models/corvid/ui/act_corvid.png',
        'models/corvid/ui/act_exert.png',
        'models/corvid/ui/trait_exposure.png',
        'models/corvid/ui/trait_embedded_agents.png',
        'models/corvid/ui/trait_nimble.png',
        // Chuột Chũi
        'models/duchy/ui/duchy_portrait.png',
        'models/duchy/ui/icon_crown_pillow.png',
        'models/duchy/ui/icon_market.png',
        'models/duchy/ui/icon_tunnel.png',
        'models/duchy/ui/icon_warrior.png',
        'models/duchy/ui/icon_citadel.png',
        'models/duchy/ui/icon_burrow.png',
        'models/duchy/ui/btn_revealed_cards.png',
        'models/duchy/ui/btn_unswayed_ministers.png',
        'models/duchy/ui/act_build.png',
        'models/duchy/ui/act_recruit.png',
        'models/duchy/ui/act_dig.png',
        'models/duchy/ui/build_picker_arrow.png',
        'models/duchy/ui/pick_citadel_1.png',
        'models/duchy/ui/pick_citadel_2.png',
        'models/duchy/ui/pick_citadel_3.png',
        'models/duchy/ui/pick_market_1.png',
        'models/duchy/ui/pick_market_2.png',
        'models/duchy/ui/pick_market_3.png',
        'models/duchy/ui/board_citadel_1.png',
        'models/duchy/ui/board_citadel_2.png',
        'models/duchy/ui/board_market.png',
        'models/duchy/ui/trait_burrow.png',
        'models/duchy/ui/trait_price_of_failure.png',
        'models/duchy/ui/min_Foremole.png',
        'models/duchy/ui/min_Captain.png',
        'models/duchy/ui/min_Marshal.png',
        'models/duchy/ui/min_Brigadier.png',
        'models/duchy/ui/min_Banker.png',
        'models/duchy/ui/min_Mayor.png',
        'models/duchy/ui/min_DuchessOfMud.png',
        'models/duchy/ui/min_BaronOfDirt.png',
        'models/duchy/ui/min_EarlOfStone.png',
        'models/duchy/ui/minister_card_Foremole.png',
        'models/duchy/ui/minister_card_Captain.png',
        'models/duchy/ui/minister_card_Marshal.png',
        'models/duchy/ui/minister_card_Brigadier.png',
        'models/duchy/ui/minister_card_Banker.png',
        'models/duchy/ui/minister_card_Mayor.png',
        'models/duchy/ui/minister_card_Duchess of Mud.png',
        'models/duchy/ui/minister_card_Baron of Dirt.png',
        'models/duchy/ui/minister_card_Earl of Stone.png',
        // Combat
        'models/combat/vs_badge.png',
        'models/combat/sword_divider.png',
        'models/combat/arrow_attacker.png',
        'models/combat/arrow_defender.png',
        'models/combat/dice_0.png',
        'models/combat/dice_1.png',
        'models/combat/dice_2.png',
        'models/combat/dice_3.png',
        'models/combat/portrait_cat.png',
        'models/combat/portrait_bird.png',
        'models/combat/portrait_corvid.png',
        'models/combat/portrait_hundreds.png',
        'models/combat/portrait_lizard.png',
        // Chuột Đỏ (Lord of the Hundreds)
        'models/hundreds/ui/hundreds_portrait.png',
        'models/hundreds/ui/icon_warrior.png',
        'models/hundreds/ui/icon_oppress.png',
        'models/hundreds/ui/icon_stronghold.png',
        'models/hundreds/ui/icon_mob.png',
        'models/hundreds/ui/icon_command.png',
        'models/hundreds/ui/icon_prowess.png',
        'models/hundreds/ui/act_build.png',
        'models/hundreds/ui/mood_portrait_grandiose.png',
        'models/hundreds/ui/mood_portrait_stubborn.png',
        'models/hundreds/ui/mood_portrait_bitter.png',
        'models/hundreds/ui/mood_portrait_lavish.png',
        'models/hundreds/ui/mood_portrait_relentless.png',
        'models/hundreds/ui/mood_portrait_rowdy.png',
        'models/hundreds/ui/mood_portrait_wrathful.png',
        'models/hundreds/ui/mood_portrait_jubilant.png',
        'models/hundreds/ui/mob_torch.png'
    ];

    let preloadStarted = false;

    function runIdleStep(fn) {
        if (typeof window.requestIdleCallback === 'function') {
            window.requestIdleCallback(fn, { timeout: 600 });
        } else {
            setTimeout(fn, 24);
        }
    }

    function warmSimpleImg(url) {
        return new Promise(resolve => {
            const img = new Image();
            img.decoding = 'async';
            img.onload = () => {
                if (url === 'models/bird/ui/decree_box_frame.png' && !trimBoxCache.has(url)) {
                    prewarmDecreeBoxFrame(img, url);
                }
                resolve();
            };
            img.onerror = () => resolve();
            img.src = url;
        });
    }

    function prewarmDecreeBoxFrame(img, src) {
        try {
            const w = img.naturalWidth, h = img.naturalHeight;
            if (w <= 0 || h <= 0) return;
            const scale = Math.min(1, 512 / Math.max(w, h));
            const sw = Math.max(1, Math.round(w * scale));
            const sh = Math.max(1, Math.round(h * scale));
            const cv = document.createElement('canvas');
            cv.width = sw;
            cv.height = sh;
            const ctx = cv.getContext('2d', { willReadFrequently: true });
            ctx.drawImage(img, 0, 0, sw, sh);
            const data = ctx.getImageData(0, 0, sw, sh).data;
            let minX = sw, minY = sh, maxX = -1, maxY = -1;
            for (let y = 0; y < sh; y++) {
                const row = y * sw * 4;
                for (let x = 0; x < sw; x++) {
                    if (data[row + x * 4 + 3] > 20) {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX <= minX || maxY <= minY) return;
            const cropX = Math.floor(minX / scale);
            const cropY = Math.floor(minY / scale);
            const cropW = Math.max(1, Math.ceil((maxX - minX + 1) / scale));
            const cropH = Math.max(1, Math.ceil((maxY - minY + 1) / scale));
            const out = document.createElement('canvas');
            out.width = cropW;
            out.height = cropH;
            out.getContext('2d').drawImage(img, cropX, cropY, cropW, cropH, 0, 0, cropW, cropH);
            trimBoxCache.set(src, { trimmedDataUrl: out.toDataURL('image/png') });
        } catch { }
    }

    function startBackgroundPreload() {
        if (preloadStarted) return;
        preloadStarted = true;

        const queue = [];
        for (const bgUrl of LOBBY_BG_ASSETS) {
            queue.push(() => probeImage(bgUrl, !shouldSkipAutoTrim(null, bgUrl)));
        }
        for (const imgUrl of LOBBY_IMG_ASSETS) {
            queue.push(() => warmSimpleImg(imgUrl));
        }
        // Tải ngầm luôn 50 lá bài ở ưu tiên cuối để quạt bài & phóng to bài mở tức thì
        for (let cid = 1; cid <= 50; cid++) {
            const cardUrl = 'ui/cards/' + cid + '.png';
            queue.push(() => warmSimpleImg(cardUrl));
        }

        const CONCURRENCY = 4;
        let idx = 0;

        function pump() {
            if (idx >= queue.length) return;
            const job = queue[idx++];
            runIdleStep(() => {
                job().finally(pump);
            });
        }

        for (let k = 0; k < CONCURRENCY; k++) {
            pump();
        }
    }

    window.__preloadRootUiAssets = startBackgroundPreload;

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', () => {
            start();
            setTimeout(startBackgroundPreload, 150);
        }, { once: true });
    } else {
        start();
        setTimeout(startBackgroundPreload, 150);
    }
})();
