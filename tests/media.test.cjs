const assert = require("node:assert/strict");
const fs = require("node:fs");
const vm = require("node:vm");
const path = require("node:path");
const source = fs.readFileSync(path.join(__dirname, "../chrome-extension/media.js"), "utf8");
const media = vm.runInNewContext(source + "\nMedia", { URL });
const base = "https://media.example.org/";
for (const [resource, mime, kind] of [
  ["main.m3u8?token=123", "", "hls"], ["main.MPD", "", "dash"],
  ["playlist", "application/vnd.apple.mpegurl; charset=utf-8", "hls"],
  ["play", "application/dash+xml", "dash"], ["movie.m4s", "video/mp4", ""],
  ["segment123.mp4", "video/mp4", ""], ["main.ts", "video/mp2t", ""],
  ["sample", "audio/mpeg", "audio"], ["music.flac", "", "audio"],
  ["film.mp4", "text/html", ""], ["video.webm", "", "video"], ["index.php", "text/html", ""]
]) assert.equal(media.classify(base + resource, mime), kind, resource);

assert(media.known("https://www.youtube.com/watch?v=ab"));
assert(!media.known("https://example.org/youtube.com"));
for (const bad of ["blob:https://example.org/abc", "file:///C:/x", "javascript:void(0)", "https://u:p@example.org"])
  assert.equal(media.parse(bad), null);
const videos = Array.from({length: 50}, (_, i) => ({url:base + i, kind:"video", time:i}));
const merged = media.combine([], [...videos, { url:base + "manifest", kind:"hls", time:0 }, videos[49]]);
assert.equal(merged.length, 24);
assert.equal(merged[0].kind, "hls");
assert.equal(new Set(merged.map(x => x.url)).size, 24);
console.log("OK media, manifests, filters, URLs, ranking, duplicates and limits");
