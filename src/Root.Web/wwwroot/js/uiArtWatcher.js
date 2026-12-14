// Tự động kiểm tra & giữ bền vững trạng thái ảnh tuỳ chỉnh trên toàn hệ thống ngay cả khi Blazor re-render lại thuộc tính class="..."
// - Phần tử có style="background-image:url('...')" -> tự gắn & duy trì 'has-bg-art'
// - Phần tử cha chứa <img data-art-ok="1"> -> tự khôi phục 'has-art' / 'has-deco-art' nếu Blazor vừa ghi đè class (vd: bấm chọn nút .active)
(() => {
    const cache = new Map(); // url -> Promise<string | null> (resolved trimmed/original URL when valid, or null on 404)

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
            // Nếu ảnh đã cắt sát mép sẵn (như Chim / Mèo > 92%) thì giữ nguyên URL gốc, không tốn bộ nhớ tạo ảnh mới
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

    // Các bảng đã được căn tỷ lệ thủ công riêng (Mèo) thì giữ nguyên không cắt tự động để không lệch tỷ lệ đã chốt
    function shouldSkipAutoTrim(el, url) {
        if (!el || !url) return true;
        if (url.startsWith('data:')) return true;
        if (el.classList.contains('cat-board-modal') ||
            el.classList.contains('cat-left-card') ||
            el.classList.contains('cat-action-tray')) {
            return true;
        }
        return false;
    }

    function probeImage(url, allowTrim) {
        const key = (allowTrim ? 'trim:' : 'raw:') + url;
        if (cache.has(key)) return cache.get(key);
        const p = new Promise(resolve => {
            const img = new Image();
            img.onload = () => {
                if (img.naturalWidth <= 0) {
                    resolve(null);
                    return;
                }
                resolve(allowTrim ? trimTransparentMargins(img, url) : url);
            };
            img.onerror = () => resolve(null);
            img.src = url;
        });
        cache.set(key, p);
        return p;
    }

    function checkBgElement(el) {
        if (!el || el.nodeType !== 1) return;
        const inlineBg = el.style && el.style.backgroundImage;
        const url = extractUrl(inlineBg);
        if (!url) {
            delete el.dataset.bgArtUrl;
            delete el.dataset.bgArtOk;
            if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
            return;
        }
        if (el.dataset.bgArtUrl === url && el.dataset.bgArtOk !== undefined) {
            const shouldHave = el.dataset.bgArtOk === '1';
            if (el.classList.contains('has-bg-art') !== shouldHave) {
                el.classList.toggle('has-bg-art', shouldHave);
            }
            return;
        }
        const allowTrim = !shouldSkipAutoTrim(el, url);
        el.dataset.bgArtUrl = url;
        probeImage(url, allowTrim).then(resolvedUrl => {
            if (el.dataset.bgArtUrl !== url) return;
            if (resolvedUrl) {
                el.dataset.bgArtOk = '1';
                if (resolvedUrl !== url) {
                    el.dataset.bgArtUrl = resolvedUrl;
                    el.style.backgroundImage = "url('" + resolvedUrl + "')";
                }
                if (!el.classList.contains('has-bg-art')) el.classList.add('has-bg-art');
                return;
            }
            const fb = el.dataset.bgFallback ? el.dataset.bgFallback.trim() : '';
            if (fb && fb !== url) {
                probeImage(fb, !shouldSkipAutoTrim(el, fb)).then(fbResolved => {
                    if (el.dataset.bgArtUrl !== url) return;
                    if (fbResolved) {
                        el.dataset.bgArtUrl = fbResolved;
                        el.dataset.bgArtOk = '1';
                        el.style.backgroundImage = "url('" + fbResolved + "')";
                        if (!el.classList.contains('has-bg-art')) el.classList.add('has-bg-art');
                    } else {
                        el.dataset.bgArtOk = '0';
                        if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
                    }
                });
                return;
            }
            el.dataset.bgArtOk = '0';
            if (el.classList.contains('has-bg-art')) el.classList.remove('has-bg-art');
        });
    }

    function restoreChildImgArtClass(el) {
        if (!el || el.nodeType !== 1 || !el.children) return;
        if (el.dataset && el.dataset.bgArtOk === '1' && !el.classList.contains('has-bg-art')) {
            el.classList.add('has-bg-art');
        }
        for (let i = 0; i < el.children.length; i++) {
            const child = el.children[i];
            if (child.tagName === 'IMG' && child.dataset && child.dataset.artOk === '1') {
                if (child.classList.contains('bdo-box-frame') || child.classList.contains('dmr-ready-frame')) continue;
                const prev = child.previousElementSibling;
                const cls = (prev && prev.tagName === 'SPAN') ? 'has-art' : 'has-deco-art';
                if (!el.classList.contains(cls)) el.classList.add(cls);
                if (prev && prev.tagName === 'SPAN' && prev.style.display !== 'none') {
                    prev.style.display = 'none';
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

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start, { once: true });
    } else {
        start();
    }
})();
