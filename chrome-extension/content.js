// Look only at media events and explicit user requests. No page-wide mutation observer.
(() => {
  let lastClick = null;
  const sent = new Set();
  let page = location.href;
  let since = 0;
  function updatePage() {
    if (page === location.href) return;
    sent.clear();
    page = location.href;
    since = performance.now();
  }
  const items = el => {
    if (!(el instanceof HTMLMediaElement) || el.mediaKeys) return [];
    const hint = el.tagName === "AUDIO" ? "audio" : "video";
    const sources = [el.currentSrc, el.src, ...Array.from(el.querySelectorAll("source[src]"), s => s.src)];
    return [...new Set(sources)].map(url => ({ url, kind: Media.classify(url, "", hint) })).filter(x => x.kind);
  };

  function report(elements, fresh = false, includeResources = false) {
    updatePage();
    const entries = [];
    for (const el of elements) {
      for (const item of items(el)) {
        if (!fresh && sent.has(item.url)) continue;
        entries.push(item);
        sent.add(item.url);
        if (sent.size > 48) sent.delete(sent.values().next().value);
        if (entries.length >= 24) break;
      }
      if (entries.length >= 24) break;
    }
    // Restore manifest URLs that loaded before the worker was ready.
    if (fresh || includeResources) {
      for (const resource of performance.getEntriesByType("resource").slice(-150).reverse()) {
        if (entries.length >= 24) break;
        if (resource.startTime < since) continue;
        const kind = Media.classify(resource.name);
        if ((kind === "hls" || kind === "dash") && (!sent.has(resource.name) || fresh)) {
          entries.push({ url: resource.name, kind });
          sent.add(resource.name);
          if (sent.size > 48) sent.delete(sent.values().next().value);
        }
      }
    }
    if (entries.length) {
      try { chrome.runtime.sendMessage({ action: "media", entries }).catch(() => {}); }
      catch { /* Extension was reloaded. */ }
    }
  }
  for (const name of ["loadedmetadata", "playing", "loadstart"]) {
    document.addEventListener(name, e => report([e.target]), true);
  }
  document.addEventListener("DOMContentLoaded", () => report(document.querySelectorAll("video,audio"), false, true), { once: true });

  document.addEventListener("contextmenu", e => {
    const el = e.composedPath().find(node => node instanceof Element);
    const anchor = el?.closest("a[href]");
    let url = Media.parse(anchor?.href)?.href;
    if (!url && Media.known(location.href)) {
      const parent = el?.closest('article, [role="dialog"], ytd-rich-item-renderer, ytd-video-renderer, [data-e2e="recommend-list-item-container"]');
      const link = parent?.querySelector('a[href*="/video/"],a[href*="/watch?"],a[href*="/shorts/"],a[href*="/reel/"],a[href*="/p/"],a[href*="/track/"],a[href*="/status/"]');
      if (link?.origin === location.origin) url = link.href;
    }
    const media = items(el)[0];
    lastClick = { url: url || (Media.known(location.href) ? location.href : media?.url), time: Date.now(), page: location.href };
  }, true);

  chrome.runtime.onMessage.addListener((message, _, reply) => {
    if (message.action === "scan") {
      report(document.querySelectorAll("video,audio"), true);
      reply({ ok: true });
    } else if (message.action === "context") {
      reply({ url: lastClick?.page === location.href && Date.now() - lastClick.time < 15000 ? lastClick.url : "" });
    }
  });
})();
