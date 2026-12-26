// This module runs in the extension's isolated world and service worker.
const Media = (() => {
  const endpoint = "http://127.0.0.1:38124";
  function parse(value) {
    if (typeof value !== "string" || !value.trim() || value.length > 8192 || /[\x00-\x1f]/.test(value)) return null;
    try {
      const url = new URL(value);
      return /^https?:$/.test(url.protocol) && !url.username && !url.password ? url : null;
    } catch { return null; }
  }

  function known(url) {
    const host = parse(url)?.hostname ?? "";
    return ["youtube.com", "youtu.be", "youtube-nocookie.com", "tiktok.com", "instagram.com", "spotify.com", "twitter.com", "x.com", "vimeo.com"]
      .some(base => host === base || host.endsWith("." + base));
  }

  function classify(value, mime = "", hint = "") {
    const url = parse(value);
    if (!url) return "";
    const type = mime.split(";")[0].trim().toLowerCase();
    const path = url.pathname.toLowerCase();
    if (/^(text\/html|application\/json|image\/)/.test(type)) return "";
    if (type.includes("mpegurl") || path.endsWith(".m3u8")) return "hls";
    if (type.includes("dash+xml") || path.endsWith(".mpd")) return "dash";
    if (/\.(m4s|ts|vtt|srt|key|cmfv|cmfa)$/.test(path) || type === "video/mp2t") return "";
    if (/\/(?:chunk|segment|frag|init)[-_]?\d*\.(m4a|mp4|aac|webm)$/.test(path)) return "";
    if (type.startsWith("audio/") || /\.(mp3|m4a|ogg|oga|opus|flac|wav|weba|aiff)$/.test(path)) return "audio";
    if (type.startsWith("video/") || /\.(mp4|mkv|m4v|mov|avi|webm|ogv|flv|3gp)$/.test(path)) return "video";
    return ["audio", "video"].includes(hint) ? hint : "";
  }

  function combine(list, entries) {
    const result = new Map(list.map(x => [x.url, x]));
    for (const item of entries) {
      if (!parse(item.url) || !["audio", "video", "dash", "hls"].includes(item.kind)) continue;
      const prior = result.get(item.url);
      if (prior && prior.kind !== item.kind && ["hls", "dash"].includes(prior.kind)) continue;
      if (prior && prior.kind === item.kind && (!item.size || item.size === prior.size)) continue;
      result.set(item.url, { ...prior, ...item, size: item.size || prior?.size || 0 });
    }
    const rank = item => ["hls", "dash"].includes(item.kind) ? 1 : 0;
    return [...result.values()].sort((a, b) => rank(b) - rank(a) || b.time - a.time).slice(0, 24);
  }
  async function ping() {
    try {
      const response = await fetch(endpoint + "/ping", { cache: "no-store", signal: AbortSignal.timeout(2200) });
      return response.ok && (await response.json()).version === 2;
    } catch { return false; }
  }
  async function send(item, tab) {
    const url = parse(item.url);
    if (!url) return { ok: false, text: "Geçerli bir HTTP veya HTTPS bağlantısı gir." };
    try {
      const response = await fetch(endpoint + "/download", {
        method: "POST", headers: { "Content-Type": "application/json", "X-Cander": "2" },
        body: JSON.stringify({
          url: url.href, referer: parse(item.referer)?.origin || "",
          title: (tab?.title || "").slice(0, 150), kind: item.kind || "page"
        }),
        signal: AbortSignal.timeout(5000)
      });
      const messages = {
        202: "Kuyruğa eklendi.", 409: "Bu medya zaten kuyrukta.", 429: "Kuyruk dolu. Biraz sonra tekrar dene.",
        400: "Bağlantı geçersiz.", 403: "Bağlantı reddedildi.", 413: "Bağlantı çok uzun."
      };
      return { ok: response.status === 202, text: messages[response.status] || "Masaüstü uygulaması yanıt veremedi." };
    } catch { return { ok: false, text: "Cander 2.0’ı açıp tekrar dene." }; }
  }
  return { parse, classify, combine, known, ping, send };
})();
