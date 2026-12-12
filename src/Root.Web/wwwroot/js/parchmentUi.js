// Hệ thống Khung Da / Cuộn Giấy (Parchment Banner & Delayed Hover Tooltip) dùng chung toàn hệ thống chỉ với 2 ảnh:
//   1. models/common/ui/banner_scroll_bg.png     -> Cuộn da thông báo trên đỉnh màn hình (Hình 1)
//   2. models/common/ui/tooltip_parchment_bg.png -> Khung da giải thích khi rê chuột lâu vào icon (Hình 2 & Hình 3)
// Tự động cắt bỏ phần viền trong suốt thừa (Photoroom/AI PNG) rồi gắn vào CSS 9-slice (border-image)
// giúp 2 ảnh co giãn mượt cho mọi độ dài câu (từ 1 chữ đến nhiều dòng) mà không méo góc hay viền.
(function () {
    const HOVER_DELAY_MS = 340;
    let hoverTimer = null;
    let activeTarget = null;
    let tooltipEl = null;

    function trimTransparentPngToDataUrl(img) {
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
            const out = document.createElement('canvas');
            out.width = cw;
            out.height = ch;
            const outCtx = out.getContext('2d');
            if (!outCtx) return null;

            outCtx.drawImage(canvas, minX, minY, cw, ch, 0, 0, cw, ch);
            return out.toDataURL('image/png');
        } catch {
            return null;
        }
    }

    function probeAndSliceArt(srcUrl, cssVarName, htmlClass) {
        const img = new Image();
        img.decoding = 'async';
        img.onload = function () {
            if (img.naturalWidth <= 0) return;
            const trimmedUrl = trimTransparentPngToDataUrl(img) || srcUrl;
            document.documentElement.style.setProperty(cssVarName, 'url("' + trimmedUrl + '")');
            document.documentElement.classList.add(htmlClass);
        };
        img.onerror = function () { /* Giữ nguyên khung da CSS vẽ sẵn cho tới khi người dùng thêm ảnh */ };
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

    function extractTipText(el) {
        if (!el || el.nodeType !== 1) return '';
        const rawTitle = el.getAttribute('title');
        if (rawTitle !== null) {
            const trimmed = rawTitle.trim();
            if (trimmed) {
                el.setAttribute('data-tip', trimmed);
            }
            el.removeAttribute('title');
        }
        return (el.getAttribute('data-tip') || '').trim();
    }

    function findTipTarget(node) {
        if (!node || node.nodeType !== 1) return null;
        const candidate = node.closest('[title], [data-tip]');
        if (!candidate) return null;
        const txt = extractTipText(candidate);
        return txt ? candidate : null;
    }

    function renderTooltipContent(el, text) {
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
            // Khung phe mình góc trái dưới -> hiện khung da sát bên phải hoặc phía trên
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

    function boot() {
        probeAndSliceArt('models/common/ui/banner_scroll_bg.png', '--banner-scroll-slice-url', 'has-banner-scroll-art');
        probeAndSliceArt('models/common/ui/tooltip_parchment_bg.png', '--tooltip-parchment-slice-url', 'has-tooltip-parchment-art');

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
