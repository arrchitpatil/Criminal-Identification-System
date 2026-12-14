"use strict";
const CSRF = document.body.dataset.csrf;
const CAN_EDIT = document.body.dataset.edit === "1";

/** Tiny DOM builder. Always uses textContent, so record data can never inject markup. */
function h(tag, attrs, ...kids) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === null || v === undefined || v === false) continue;
    if (k === "class") el.className = v;
    else if (k.startsWith("on")) el.addEventListener(k.slice(2), v);
    else el.setAttribute(k, v === true ? "" : v);
  }
  for (const kid of kids.flat()) {
    if (kid === null || kid === undefined || kid === false) continue;
    el.append(kid instanceof Node ? kid : document.createTextNode(String(kid)));
  }
  return el;
}

async function api(path, opts = {}) {
  const init = { method: opts.method || "GET", headers: { "X-CSRF-Token": CSRF }, credentials: "same-origin" };
  if (opts.json !== undefined) { init.headers["Content-Type"] = "application/json"; init.body = JSON.stringify(opts.json); }
  if (opts.form) init.body = opts.form;
  const res = await fetch(path, init);
  let data = null;
  try { data = await res.json(); } catch (_) { /* non-JSON */ }
  if (res.status === 401) { location.href = "/login"; throw new Error("Signed out"); }
  if (!res.ok) {
    const err = new Error((data && data.error) || `Request failed (${res.status})`);
    err.data = data; err.status = res.status;
    throw err;
  }
  return data;
}

function toast(msg, kind) {
  const t = h("div", { class: "toast " + (kind || "") }, msg);
  document.getElementById("toasts").append(t);
  setTimeout(() => t.remove(), kind === "bad" ? 7000 : 4000);
}

const pillStatus = s => h("span", { class: "pill s-" + String(s || "").replace(/ /g, "-") }, s);
const pillRisk = r => h("span", { class: "pill r-" + r }, r + " risk");
function fmtTime(s) {
  if (!s) return "-";
  const d = new Date(String(s).replace(" ", "T"));
  return isNaN(d) ? s : d.toLocaleString([], { day: "2-digit", month: "short", hour: "2-digit", minute: "2-digit" });
}

/* ---------- camera helpers (getUserMedia works on http://127.0.0.1 and http://localhost) ---------- */
async function openCamera(video, deviceId) {
  if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia)
    throw new Error("Camera access needs a modern browser and the address http://127.0.0.1:5050 (not a network address).");
  const v = { width: { ideal: 1280 }, height: { ideal: 720 } };
  if (deviceId) v.deviceId = { exact: deviceId };
  const stream = await navigator.mediaDevices.getUserMedia({ video: v, audio: false });
  video.srcObject = stream;
  await video.play().catch(() => {});
  return stream;
}
function stopStream(s) { if (s) s.getTracks().forEach(t => t.stop()); }
async function fillCameraList(select) {
  const devs = (await navigator.mediaDevices.enumerateDevices()).filter(d => d.kind === "videoinput");
  select.replaceChildren(...devs.map((d, i) => h("option", { value: d.deviceId }, d.label || `Camera ${i + 1}`)));
}
function frameBlob(video, maxW = 960, quality = 0.85) {
  const k = Math.min(1, maxW / video.videoWidth);
  const c = document.createElement("canvas");
  c.width = Math.round(video.videoWidth * k); c.height = Math.round(video.videoHeight * k);
  c.getContext("2d").drawImage(video, 0, 0, c.width, c.height);
  return new Promise(res => c.toBlob(res, "image/jpeg", quality));
}
