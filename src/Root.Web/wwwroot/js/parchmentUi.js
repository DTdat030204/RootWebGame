// Hệ thống Khung Da / Cuộn Giấy (Parchment Banner & Delayed Hover Tooltip) dùng chung toàn hệ thống chỉ với 2 ảnh:
//   1. models/common/ui/banner_scroll_bg.png     -> Cuộn da thông báo trên đỉnh màn hình (Hình 1)
//   2. models/common/ui/tooltip_parchment_bg.png -> Khung da giải thích khi rê chuột lâu vào icon (Hình 2 & Hình 3)
// Tự động cắt bỏ phần viền trong suốt thừa (Photoroom/AI PNG), thu gọn về độ phân giải UI tối ưu (<= 680px)
// để tránh giới hạn 2MB của biến CSS trên Chromium, rồi gắn trực tiếp rule CSS 9-slice (border-image) theo pixel.
(function () {
    const HOVER_DELAY_MS = 340;
    const MAX_SLICE_TEX_WIDTH = 680;
    let hoverTimer = null;
    let activeTarget = null;
    let tooltipEl = null;
    const dynamicRules = { banner: '', tooltip: '', laurel: '' };

    function updateInjectedArtStyles() {
        let styleEl = document.getElementById('root-parchment-art-css');
        if (!styleEl) {
            styleEl = document.createElement('style');
            styleEl.id = 'root-parchment-art-css';
            document.head.appendChild(styleEl);
        }
        styleEl.textContent = (dynamicRules.banner || '') + '\n' + (dynamicRules.tooltip || '') + '\n' + (dynamicRules.laurel || '');
    }

    function trimAndDownscalePng(img) {
        try {
            const w = img.naturalWidth;
            const h = img.naturalHeight;
            if (!w || !h) return null;

            const canvas = document.createElement('canvas');
            canvas.width = w;
            canvas.height = h;
            const ctx = canvas.getContext('2d', { willReadFrequently: true });
            if (!ctx) return null;

            ctx.drawImage(img, 0, 0);
            const data = ctx.getImageData(0, 0, w, h).data;

            let minX = w, minY = h, maxX = -1, maxY = -1;
            for (let y = 0; y < h; y++) {
                const rowOffset = y * w * 4;
                for (let x = 0; x < w; x++) {
                    if (data[rowOffset + x * 4 + 3] > 18) {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY) return null;

            const cw = maxX - minX + 1;
            const ch = maxY - minY + 1;
            const scale = Math.min(1, MAX_SLICE_TEX_WIDTH / cw);
            const dw = Math.max(32, Math.round(cw * scale));
            const dh = Math.max(24, Math.round(ch * scale));

            const out = document.createElement('canvas');
            out.width = dw;
            out.height = dh;
            const outCtx = out.getContext('2d');
            if (!outCtx) return null;

            outCtx.imageSmoothingEnabled = true;
            outCtx.imageSmoothingQuality = 'high';
            outCtx.drawImage(canvas, minX, minY, cw, ch, 0, 0, dw, dh);

            return {
                dataUrl: out.toDataURL('image/png'),
                width: dw,
                height: dh
            };
        } catch {
            return null;
        }
    }

    function probeBannerArt(srcUrl) {
        const img = new Image();
        img.decoding = 'async';
        img.onload = function () {
            if (img.naturalWidth <= 0) return;
            const res = trimAndDownscalePng(img);
            if (!res) return;

            // Tỉ lệ cắt 9-slice chuẩn cho cuộn giấy có 2 tai ruy-băng thòng xuống ở 2 đầu trái/phải
            const sTop = Math.max(4, Math.round(res.height * 0.14));
            const sRight = Math.max(8, Math.round(res.width * 0.115));
            const sBottom = Math.max(6, Math.round(res.height * 0.28));
            const sLeft = Math.max(8, Math.round(res.width * 0.115));

            dynamicRules.banner =
                'html.has-banner-scroll-art .parchment-scroll-banner {' +
                '  background: none !important;' +
                '  border-radius: 0 !important;' +
                '  box-shadow: none !important;' +
                '  border-style: solid !important;' +
                '  border-color: transparent !important;' +
                '  border-width: 11px 34px 20px 34px !important;' +
                '  border-image-source: url("' + res.dataUrl + '") !important;' +
                '  border-image-slice: ' + sTop + ' ' + sRight + ' ' + sBottom + ' ' + sLeft + ' fill !important;' +
                '  border-image-width: 11px 34px 20px 34px !important;' +
                '  border-image-outset: 0 !important;' +
                '  border-image-repeat: stretch !important;' +
                '  padding: 5px 14px 3px !important;' +
                '  filter: drop-shadow(0 6px 14px rgba(0, 0, 0, .52));' +
                '}' +
                'html.has-banner-scroll-art .parchment-scroll-banner::before,' +
                'html.has-banner-scroll-art .parchment-scroll-banner::after {' +
                '  display: none !important;' +
                '}';

            updateInjectedArtStyles();
            document.documentElement.classList.add('has-banner-scroll-art');
        };
        img.onerror = function () { /* Giữ nguyên khung cuộn da CSS mặc định khi chưa có ảnh */ };
        img.src = srcUrl;
    }

    function probeTooltipArt(srcUrl) {
        const img = new Image();
        img.decoding = 'async';
        img.onload = function () {
            if (img.naturalWidth <= 0) return;
            const res = trimAndDownscalePng(img);
            if (!res) return;

            // Tỉ lệ cắt 9-slice giữ nguyên 4 góc rách & lỗ ghim của mảnh da, chỉ kéo giãn vùng da phẳng ở giữa
            const sTop = Math.max(4, Math.round(res.height * 0.16));
            const sRight = Math.max(6, Math.round(res.width * 0.10));
            const sBottom = Math.max(4, Math.round(res.height * 0.16));
            const sLeft = Math.max(6, Math.round(res.width * 0.10));

            dynamicRules.tooltip =
                'html.has-tooltip-parchment-art .parchment-tooltip,' +
                'html.has-tooltip-parchment-art .hud-vp-popup {' +
                '  background: none !important;' +
                '  border-radius: 0 !important;' +
                '  box-shadow: none !important;' +
                '  border-style: solid !important;' +
                '  border-color: transparent !important;' +
                '  border-width: 13px 18px !important;' +
                '  border-image-source: url("' + res.dataUrl + '") !important;' +
                '  border-image-slice: ' + sTop + ' ' + sRight + ' ' + sBottom + ' ' + sLeft + ' fill !important;' +
                '  border-image-width: 13px 18px !important;' +
                '  border-image-outset: 0 !important;' +
                '  border-image-repeat: stretch !important;' +
                '  padding: 4px 8px !important;' +
                '  filter: drop-shadow(0 1px 0 rgba(28, 18, 8, .55)) drop-shadow(0 -1px 0 rgba(28, 18, 8, .45)) drop-shadow(1px 0 0 rgba(28, 18, 8, .5)) drop-shadow(-1px 0 0 rgba(28, 18, 8, .5)) drop-shadow(0 7px 16px rgba(0, 0, 0, .55));' +
                '}' +
                'html.has-tooltip-parchment-art .hud-vp-popup {' +
                '  border-width: 8px 13px !important;' +
                '  border-image-width: 8px 13px !important;' +
                '  padding: 1px 6px 1px 3px !important;' +
                '}';

            updateInjectedArtStyles();
            document.documentElement.classList.add('has-tooltip-parchment-art');
        };
        img.onerror = function () { /* Giữ nguyên khung da CSS mặc định khi chưa có ảnh */ };
        img.src = srcUrl;
    }

    function ensureTooltipEl() {
        if (tooltipEl && tooltipEl.isConnected) return tooltipEl;
        tooltipEl = document.getElementById('root-parchment-tooltip');
        if (!tooltipEl) {
            tooltipEl = document.createElement('div');
            tooltipEl.id = 'root-parchment-tooltip';
            tooltipEl.className = 'parchment-tooltip';
            tooltipEl.setAttribute('role', 'tooltip');
            document.body.appendChild(tooltipEl);
        }
        return tooltipEl;
    }

    function normalizeVi(str) {
        if (!str) return '';
        return typeof str.normalize === 'function' ? str.normalize('NFC') : str;
    }

    function extractTipText(el) {
        if (!el || el.nodeType !== 1) return '';
        const rawTitle = el.getAttribute('title');
        if (rawTitle !== null) {
            const trimmed = normalizeVi(rawTitle.trim());
            if (trimmed) {
                el.setAttribute('data-tip', trimmed);
            }
            el.removeAttribute('title');
        }
        return normalizeVi((el.getAttribute('data-tip') || '').trim());
    }

    function findTipTarget(node) {
        if (!node || node.nodeType !== 1) return null;
        const candidate = node.closest('[title], [data-tip]');
        if (!candidate) return null;
        const txt = extractTipText(candidate);
        return txt ? candidate : null;
    }

    function renderTooltipContent(el, rawText) {
        const text = normalizeVi(rawText);
        el.textContent = '';
        let titlePart = '';
        let bodyPart = '';

        const colonIdx = text.indexOf(': ');
        const dashIdx = text.indexOf(' — ');
        if (colonIdx > 0 && colonIdx <= 44) {
            titlePart = text.slice(0, colonIdx).trim();
            bodyPart = text.slice(colonIdx + 2).trim();
        } else if (dashIdx > 0 && dashIdx <= 38) {
            titlePart = text.slice(0, dashIdx).trim();
            bodyPart = text.slice(dashIdx + 3).trim();
        }

        if (titlePart && bodyPart) {
            const t = document.createElement('div');
            t.className = 'pt-title';
            t.textContent = titlePart;
            const b = document.createElement('div');
            b.className = 'pt-body';
            b.textContent = bodyPart;
            el.appendChild(t);
            el.appendChild(b);
        } else if (text.length <= 36) {
            const t = document.createElement('div');
            t.className = 'pt-title only';
            t.textContent = text;
            el.appendChild(t);
        } else {
            const b = document.createElement('div');
            b.className = 'pt-body only';
            b.textContent = text;
            el.appendChild(b);
        }
    }

    function positionTooltip(tip, target) {
        const rect = target.getBoundingClientRect();
        if (rect.width === 0 && rect.height === 0) {
            hideTooltip();
            return;
        }

        tip.style.left = '0px';
        tip.style.top = '0px';
        const tipW = tip.offsetWidth;
        const tipH = tip.offsetHeight;
        const vw = window.innerWidth;
        const vh = window.innerHeight;
        const margin = 10;

        let left = 0;
        let top = 0;

        const inBottomRightCorner = rect.right > vw * 0.62 && rect.bottom > vh * 0.55;
        const inBottomLeftCorner = rect.left < vw * 0.32 && rect.bottom > vh * 0.58;

        if (inBottomRightCorner && rect.left - tipW - 10 >= margin) {
            // Giống Hình 2: icon nằm ở khay góc phải dưới -> hiện khung da sát bên trái icon
            left = rect.left - tipW - 8;
            top = rect.top + (rect.height - tipH) / 2;
        } else if (inBottomLeftCorner && rect.right + tipW + 10 <= vw - margin) {
            left = rect.right + 8;
            top = rect.top + (rect.height - tipH) / 2;
        } else if (rect.top - tipH - 10 >= margin) {
            left = rect.left + (rect.width - tipW) / 2;
            top = rect.top - tipH - 9;
        } else {
            left = rect.left + (rect.width - tipW) / 2;
            top = rect.bottom + 9;
        }

        left = Math.max(margin, Math.min(vw - tipW - margin, left));
        top = Math.max(margin, Math.min(vh - tipH - margin, top));

        tip.style.left = Math.round(left) + 'px';
        tip.style.top = Math.round(top) + 'px';
    }

    function showTooltipFor(target) {
        if (!target || !target.isConnected) return;
        const txt = extractTipText(target);
        if (!txt) return;

        const tip = ensureTooltipEl();
        renderTooltipContent(tip, txt);
        tip.classList.add('visible');
        positionTooltip(tip, target);
    }

    function clearHoverTimer() {
        if (hoverTimer !== null) {
            clearTimeout(hoverTimer);
            hoverTimer = null;
        }
    }

    function hideTooltip() {
        clearHoverTimer();
        activeTarget = null;
        if (tooltipEl) {
            tooltipEl.classList.remove('visible');
        }
    }

    function probeLaurelVpArt(srcUrl) {
        const img = new Image();
        img.decoding = 'async';
        img.onload = function () {
            if (img.naturalWidth <= 0) return;
            try {
                // Giữ nguyên tỉ lệ khung vuông 1:1 gốc (không trim viền) để tâm vòng tròn .bfp-vp-fill (50%, 54.15%, 59%) khớp tuyệt đối,
                // đồng thời thu từ 2048x2048 (4.3MB) về 192x192 (~20KB) và ghim sẵn vào GPU cache để hiện tức thì 0ms cùng lúc với .bfp-vp-fill!
                const size = 192;
                const cv = document.createElement('canvas');
                cv.width = size;
                cv.height = size;
                const c = cv.getContext('2d');
                if (!c) return;
                c.imageSmoothingEnabled = true;
                c.imageSmoothingQuality = 'high';
                c.drawImage(img, 0, 0, size, size);
                const dataUrl = cv.toDataURL('image/png');

                dynamicRules.laurel =
                    'html.has-laurel-vp-art .bfp-vp-badge::before {' +
                    '  content: "";' +
                    '  position: absolute;' +
                    '  inset: 0;' +
                    '  background: url("' + dataUrl + '") center / contain no-repeat;' +
                    '  z-index: 1;' +
                    '  pointer-events: none;' +
                    '}' +
                    'html.has-laurel-vp-art .bfp-vp-laurel {' +
                    '  display: none !important;' +
                    '}';

                updateInjectedArtStyles();
                document.documentElement.classList.add('has-laurel-vp-art');

                // Giữ 1 phần tử ẩn 1x1px đã sơn sẵn texture để trình duyệt không bao giờ giải phóng bitmap khỏi GPU cache
                if (!document.getElementById('root-laurel-gpu-pin')) {
                    const pin = document.createElement('div');
                    pin.id = 'root-laurel-gpu-pin';
                    pin.style.cssText = 'position:fixed;left:-9999px;top:-9999px;width:2px;height:2px;pointer-events:none;opacity:0.01;background:url("' + dataUrl + '") center/contain no-repeat;';
                    document.body.appendChild(pin);
                }
            } catch { /* fallback giữ nguyên <img> */ }
        };
        img.src = srcUrl;
    }

    function boot() {
        probeBannerArt('models/common/ui/banner_scroll_bg.png');
        probeTooltipArt('models/common/ui/tooltip_parchment_bg.png');
        probeLaurelVpArt('models/common/ui/laurel_vp.png');

        document.addEventListener('pointerover', function (e) {
            if (e.pointerType === 'touch') return;
            const target = findTipTarget(e.target);
            if (target === activeTarget) return;

            hideTooltip();
            if (!target) return;

            activeTarget = target;
            hoverTimer = setTimeout(function () {
                hoverTimer = null;
                if (activeTarget === target) {
                    showTooltipFor(target);
                }
            }, HOVER_DELAY_MS);
        }, true);

        document.addEventListener('pointerout', function (e) {
            if (!activeTarget) return;
            const related = e.relatedTarget;
            if (related && activeTarget.contains && activeTarget.contains(related)) return;
            if (e.target === activeTarget || (activeTarget.contains && activeTarget.contains(e.target))) {
                hideTooltip();
            }
        }, true);

        document.addEventListener('pointerdown', hideTooltip, true);
        document.addEventListener('wheel', hideTooltip, { passive: true, capture: true });
        window.addEventListener('blur', hideTooltip);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();
