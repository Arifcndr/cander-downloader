const $ = id => document.getElementById(id);
let tab, selected, manual = false;
const labels = { audio:"SES", video:"VİDEO", hls:"HLS", dash:"DASH", page:"SAYFA" };

async function statusCheck() {
  const ok = await Media.ping();
  $("status").className = ok ? "online" : "offline";
  $("status").textContent = ok ? "Bağlı" : "Çevrimdışı";
}

function sizeLabel(item) {
  if (!item.size || ["dash", "hls"].includes(item.kind)) return "";
  const megabytes = item.size >= 1048576;
  const number = item.size / (megabytes ? 1048576 : 1024);
  return " · " + Math.max(1, number).toLocaleString("tr-TR", { maximumFractionDigits: 1 }) + (megabytes ? " MB" : " KB");
}

function nameOf(url) {
  const part = url.pathname.split("/").pop() || url.hostname;
  try { return decodeURIComponent(part); } catch { return part; }
}

function choose(item) {
  manual = false;
  selected = item;
  $("url").value = item.url;
  $("result").textContent = "";
}

async function render(reset = false) {
  const page = Media.parse(tab?.url);
  const list = tab?.id == null ? [] : await chrome.runtime.sendMessage({ action: "list", tabId: tab.id }) || [];
  const items = page && !list.some(x => x.url === page.href) ? [{ url: page.href, kind: "page" }, ...list] : list;
  const current = items.find(x => x.url === selected?.url);
  const preferred = (!reset && current) || (page && Media.known(page.href) ? items[0] : list[0] || items[0]);
  $("sources").replaceChildren();
  if (preferred && !manual) choose(preferred);
  else if (!manual) { selected = null; $("url").value = ""; }
  for (const item of items) {
    const url = Media.parse(item.url);
    if (!url) continue;
    const node = document.createElement("label");
    node.className = "source";
    const type = document.createElement("span");
    type.className = "type";
    type.textContent = labels[item.kind];
    const details = document.createElement("div");
    const name = document.createElement("strong");
    name.textContent = item.kind === "page" ? tab.title || "Geçerli sayfa" : nameOf(url);
    name.title = name.textContent;
    const host = document.createElement("small");
    host.textContent = url.hostname + (sizeLabel(item));
    details.append(name, host);
    const input = document.createElement("input");
    input.type = "radio";
    input.name = "source";
    input.checked = !manual && selected?.url === item.url;
    input.onchange = () => choose(item);
    node.append(type, details, input);
    $("sources").append(node);
  }
  $("hint").textContent = list.length ? list.length + " medya kaynağı bulundu." :
    page ? "Medya için oynatmayı başlatıp yenile." : "Bu sekme desteklenmiyor. Bir bağlantı gir.";
  $("clear").hidden = !list.length;
}

async function refresh() {
  $("refresh").disabled = true;
  try {
    [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (tab?.id != null) {
      try { await chrome.tabs.sendMessage(tab.id, { action: "scan" }); } catch { /* Restricted tab */ }
    }
    await render();
  } catch { $("hint").textContent = "Sekmeyi yenile veya bir bağlantı gir."; }
  finally { $("refresh").disabled = false; }
}
$("url").oninput = () => {
  selected = null;
  manual = true;
  $("result").textContent = "";
  document.querySelectorAll("input[name=source]").forEach(x => { x.checked = false; });
};
$("clear").onclick = async () => {
  await chrome.runtime.sendMessage({ action: "clear", tabId: tab.id });
  await render(true);
};
$("status").onclick = statusCheck;
$("refresh").onclick = refresh;
$("send").onclick = async () => {
  if ($("send").disabled) return;
  $("send").disabled = true;
  $("action").textContent = "Gönderiliyor…";
  const url = $("url").value.trim();
  const item = !manual && selected?.url === url ? selected : { url, kind: Media.classify(url) || "page" };
  const answer = await Media.send(item, manual ? null : tab);
  $("result").textContent = answer.text;
  $("result").className = answer.ok ? "ok" : "error";
  $("action").textContent = "Kuyruğa ekle";
  $("send").disabled = false;
  statusCheck();
};
$("url").onkeydown = event => { if (event.key === "Enter") $("send").click(); };
statusCheck();
refresh();
