// Tự động kiểm tra toàn bộ phần tử có style="background-image:url('...')" trong toàn hệ thống:
// - Nếu ảnh PNG tồn tại thực sự -> gắn class 'has-bg-art' để CSS tự xóa nền màu đặc, viền đen và khung chữ nhật fallback cũ.
// - Nếu ảnh chưa được thêm (404 / SPA fallback HTML) -> gỡ 'has-bg-art' để giữ nguyên khung vẽ CSS mặc định.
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

    function checkElement(el) {
        if (!el || el.nodeType !== 1) return;
        const inlineBg = el.style && el.style.backgroundImage;
        const url = extractUrl(inlineBg);
        if (!url) {
            el.classList.remove('has-bg-art');
            delete el.dataset.bgArtUrl;
            return;
        }
        el.dataset.bgArtUrl = url;
        probeImage(url).then(exists => {
            if (el.dataset.bgArtUrl !== url) return;
            el.classList.toggle('has-bg-art', exists);
        });
    }

    function scanTree(root) {
        if (!root || root.nodeType !== 1) return;
        if (root.hasAttribute && root.hasAttribute('style')) checkElement(root);
        const list = root.querySelectorAll ? root.querySelectorAll('[style*="background-image"]') : [];
        for (const el of list) checkElement(el);
    }

    function start() {
        scanTree(document.body);
        const obs = new MutationObserver(mutations => {
            for (const m of mutations) {
                if (m.type === 'attributes' && m.target) {
                    checkElement(m.target);
                } else if (m.type === 'childList') {
                    for (const node of m.addedNodes) scanTree(node);
                }
            }
        });
        obs.observe(document.body, {
            subtree: true,
            childList: true,
            attributes: true,
            attributeFilter: ['style']
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start, { once: true });
    } else {
        start();
    }
})();
