// Tự động kiểm tra & giữ bền vững trạng thái ảnh tuỳ chỉnh trên toàn hệ thống ngay cả khi Blazor re-render lại thuộc tính class="..."
// - Phần tử có style="background-image:url('...')" -> tự gắn & duy trì 'has-bg-art'
// - Phần tử cha chứa <img data-art-ok="1"> -> tự khôi phục 'has-art' / 'has-deco-art' nếu Blazor vừa ghi đè class (vd: bấm chọn nút .active)
(() => {
    const cache = new Map(); // url -> Promise<boolean>

    function extractUrl(bgValue) {
        if (!bgValue || bgValue === 'none') return null;
        const m = /url\((['"]?)(.*?)\1\)/i.exec(bgValue);
        return m && m[2] ? m[2].trim() : null;
    }

    function probeImage(url) {
        if (cache.has(url)) return cache.get(url);
        const p = new Promise(resolve => {
            const img = new Image();
            img.onload = () => resolve(img.naturalWidth > 0);
            img.onerror = () => resolve(false);
            img.src = url;
        });
        cache.set(url, p);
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
        el.dataset.bgArtUrl = url;
        probeImage(url).then(exists => {
            if (el.dataset.bgArtUrl !== url) return;
            if (exists) {
                el.dataset.bgArtOk = '1';
                if (!el.classList.contains('has-bg-art')) el.classList.add('has-bg-art');
                return;
            }
            const fb = el.dataset.bgFallback ? el.dataset.bgFallback.trim() : '';
            if (fb && fb !== url) {
                probeImage(fb).then(fbExists => {
                    if (el.dataset.bgArtUrl !== url) return;
                    if (fbExists) {
                        const fbValue = "url('" + fb + "')";
                        el.dataset.bgArtUrl = fb;
                        el.dataset.bgArtOk = '1';
                        el.style.backgroundImage = fbValue;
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
                if (child.classList.contains('bdo-box-frame')) continue;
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
