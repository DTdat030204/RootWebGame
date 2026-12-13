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

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start, { once: true });
    } else {
        start();
    }
})();
