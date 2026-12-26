importScripts("media.js");

const patterns = ["http://*/*", "https://*/*"];
const key = id => "streams:" + id;
const pending = new Map();

// Serialize updates within a tab, independently across tabs.
function enqueue(id, action) {
  const next = (pending.get(id) || Promise.resolve()).then(action).catch(err => console.warn("Cander", err.message));
  pending.set(id, next);
  next.finally(() => { if (pending.get(id) === next) pending.delete(id); });
  return next;
}

async function read(id) {
  const data = await chrome.storage.session.get(key(id));
  return data[key(id)] || [];
}

function save(id, items) {
  if (id < 0 || !items.length) return;
  enqueue(id, async () => {
    const previous = await read(id);
    const list = Media.combine(previous, items);
    if (list.length === previous.length && list.every((x, i) => x === previous[i])) return;
    await chrome.storage.session.set({ [key(id)]: list });
    await chrome.action.setBadgeText({ tabId: id, text: String(list.length) });
    await chrome.action.setBadgeBackgroundColor({ tabId: id, color: "#117C6C" });
  });
}

function clear(id, closed = false) {
  return enqueue(id, async () => {
    await chrome.storage.session.remove(key(id));
    if (!closed) await chrome.action.setBadgeText({ tabId: id, text: "" });
  });
}
chrome.tabs.onRemoved.addListener(id => clear(id, true));
chrome.tabs.onUpdated.addListener((id, changes) => {
  if (changes.status === "loading" || changes.url) clear(id);
});

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.removeAll(() => {
    chrome.contextMenus.create({
      id: "send", title: "Cander ile indir", contexts: ["audio", "video", "link", "page", "frame"],
      documentUrlPatterns: patterns
    });
  });
});

function header(headers, name) {
  return headers?.find(h => h.name.toLowerCase() === name)?.value || "";
}
chrome.webRequest.onHeadersReceived.addListener(d => {
  if (d.tabId < 0 || d.statusCode < 200 || d.statusCode >= 300 || d.method !== "GET") return;
  const h = d.responseHeaders;
  const kind = Media.classify(d.url, header(h, "content-type"));
  if (!kind) return;
  const size = Number(header(h, "content-range").split("/")[1]) || Number(header(h, "content-length")) || 0;
  save(d.tabId, [{ url: d.url, referer: Media.parse(d.initiator)?.origin || "", kind, size, time: Date.now() }]);
}, { urls: patterns, types: ["media", "xmlhttprequest", "main_frame", "sub_frame", "other"] }, ["responseHeaders"]);

chrome.runtime.onMessage.addListener((msg, sender, reply) => {
  if (msg.action === "media" && sender.tab && Array.isArray(msg.entries)) {
    const referer = Media.parse(sender.url)?.origin || "";
    save(sender.tab.id, msg.entries.slice(0, 24).map(item => ({
      url: item.url, kind: Media.classify(item.url, "", item.kind), referer, time: Date.now()
    })));
    return;
  }
  if (sender.url !== chrome.runtime.getURL("popup.html") || !Number.isInteger(msg.tabId)) return;
  if (msg.action === "list") {
    enqueue(msg.tabId, async () => reply(await read(msg.tabId)));
    return true;
  }
  if (msg.action === "clear") {
    clear(msg.tabId).then(() => reply(true));
    return true;
  }
});

function notify(message) {
  chrome.notifications.create({ type: "basic", iconUrl: "icons/icon128.png", title: "Cander Downloader", message });
}

chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  if (info.menuItemId !== "send" || tab?.id == null) return;
  let nearby;
  try {
    nearby = await chrome.tabs.sendMessage(tab.id, { action: "context" }, { frameId: info.frameId ?? 0 });
  } catch { /* User may have disabled script access on this page. */ }
  const page = Media.parse(info.frameUrl) || Media.parse(tab.url);
  const direct = Media.parse(info.srcUrl);
  let url = Media.parse(info.linkUrl)?.href;
  if (!url && Media.known(page?.href)) url = Media.parse(nearby?.url)?.href || page.href;
  if (!url) url = direct?.href || Media.parse(nearby?.url)?.href;
  if (!url && info.srcUrl?.startsWith("blob:")) {
    await pending.get(tab.id);
    const list = await read(tab.id);
    if (list.length > 1) { notify("Birden fazla kaynak bulundu. Eklenti simgesinden seçim yap."); return; }
    url = list[0]?.url;
  }
  url ||= page?.href;
  const kind = Media.classify(url, "", info.mediaType) || "page";
  const result = await Media.send({ url, kind, referer: page?.origin }, tab);
  notify(result.text);
});
