"use strict";
(() => {
  const $ = id => document.getElementById(id);
  const banner = $("banner"), details = $("details");
  let file = null, stream = null, running = false;
  const BAN = { red: "banner b-red", green: "banner b-green", amber: "banner b-amber", blue: "banner b-blue", mute: "banner b-mute" };
  const say = (text, kind) => { banner.className = BAN[kind]; banner.textContent = text; };

  /* tabs */
  document.querySelectorAll(".tab").forEach(t => t.addEventListener("click", () => {
    document.querySelectorAll(".tab").forEach(x => x.classList.toggle("on", x === t));
    $("pane-photo").hidden = t.dataset.tab !== "photo"; $("pane-live").hidden = t.dataset.tab !== "live";
    if (t.dataset.tab !== "live") stopLive();
  }));

  /* ---------------- photo ---------------- */
  function setFile(f) {
    if (!f || !f.type.startsWith("image/")) { toast("Please choose an image file", "bad"); return; }
    file = f;
    $("preview").src = URL.createObjectURL(f); $("photoStage").style.display = "flex";
    $("run").disabled = false; say("Ready - press Identify", "blue"); details.textContent = f.name;
  }
  $("pick").addEventListener("click", e => { e.preventDefault(); $("file").click(); });
  $("file").addEventListener("change", e => setFile(e.target.files[0]));
  const drop = $("drop");
  ["dragenter", "dragover"].forEach(n => drop.addEventListener(n, e => { e.preventDefault(); drop.classList.add("over"); }));
  ["dragleave", "drop"].forEach(n => drop.addEventListener(n, e => { e.preventDefault(); drop.classList.remove("over"); }));
  drop.addEventListener("drop", e => setFile(e.dataTransfer.files[0]));

  function describe(faces) {
    return faces.map((f, i) => f.match
      ? `Face ${i + 1}:  ${f.match.name}   (${Math.round(f.similarity)}% similarity)\n          Case ${f.match.case_no}  |  ${f.match.status}  |  ${f.match.risk} risk  |  ${f.match.city || "-"}`
      : `Face ${i + 1}:  no match in database   (closest ${Math.round(f.similarity)}%)`).join("\n\n");
  }

  $("run").addEventListener("click", async () => {
    if (!file) return;
    $("run").disabled = true; say("Analysing...", "mute");
    const fd = new FormData(); fd.append("image", file); fd.append("log", $("log").checked ? "1" : "0");
    try {
      const r = await api("/api/identify", { method: "POST", form: fd });
      $("preview").src = r.annotated;
      if (!r.faces_found) { say("No face detected", "amber"); details.textContent = "Try a sharper, front-facing photo."; }
      else {
        const n = r.faces.filter(f => f.match).length;
        details.textContent = describe(r.faces);
        n ? say(n === 1 ? "MATCH FOUND" : `${n} MATCHES FOUND`, "red") : say("No match in database", "green");
      }
    } catch (e) { say("Could not analyse image", "red"); details.textContent = e.message; }
    $("run").disabled = false;
  });

  /* ---------------- live ---------------- */
  const video = $("video"), canvas = $("overlay");
  function addEvent(f) {
    $("noEvents").style.display = "none";
    const m = f.match, ev = $("events");
    ev.prepend(h("tr", {}, h("td", {}, new Date().toLocaleTimeString()), h("td", {}, m.name), h("td", {}, m.case_no), h("td", {}, pillStatus(m.status)), h("td", {}, Math.round(f.similarity) + "%")));
    while (ev.rows.length > 30) ev.deleteRow(-1);
  }
  function draw(res) {
    const w = video.clientWidth, hgt = video.clientHeight;
    canvas.width = w; canvas.height = hgt;
    const ctx = canvas.getContext("2d"), k = w / res.width;
    ctx.clearRect(0, 0, w, hgt); ctx.lineWidth = 3; ctx.font = "600 15px system-ui,sans-serif";
    for (const f of res.faces) {
      const [l, t, r, b] = f.box.map(v => v * k), col = f.match ? "#ff6b81" : "#9aa7bd";
      ctx.strokeStyle = col; ctx.strokeRect(l, t, r - l, b - t);
      const label = f.match ? `${f.match.name}  ${Math.round(f.similarity)}%` : "Unknown", tw = ctx.measureText(label).width + 14;
      ctx.fillStyle = col; ctx.fillRect(l, Math.max(t - 26, 0), tw, 26);
      ctx.fillStyle = "#fff"; ctx.fillText(label, l + 7, Math.max(t - 8, 18));
    }
  }
  async function tick() {
    if (!running) return;
    if (video.readyState >= 2 && video.videoWidth) {
      try {
        const fd = new FormData(); fd.append("frame", await frameBlob(video, 640, 0.8), "frame.jpg");
        const res = await api("/api/identify-frame", { method: "POST", form: fd });
        if (!running) return;
        draw(res);
        $("liveState").textContent = res.enrolled ? `Live - ${res.enrolled} enrolled face(s)` : "Live - no enrolled faces yet (everyone shows as Unknown)";
        const hits = res.faces.filter(f => f.match);
        if (hits.length) {
          say("LIVE MATCH: " + hits.map(f => f.match.name).join(", "), "red");
          details.textContent = describe(hits);
          hits.filter(f => f.logged).forEach(addEvent);
        } else {
          say(res.faces.length ? "Face seen - no match" : "Watching...", res.faces.length ? "green" : "mute");
          details.textContent = res.faces.length ? "No enrolled face matches the current frame." : "No face in view.";
        }
      } catch (e) {
        if (e.data && e.data.code === "engine_unavailable") { toast(e.message, "bad"); details.textContent = e.message; say("Recognition engine not installed", "red"); stopLive(); return; }
        $("liveState").textContent = e.message;
      }
    }
    setTimeout(tick, 150);
  }
  async function startLive() {
    try {
      stream = await openCamera(video, $("cams").value || undefined);
      await fillCameraList($("cams"));
      running = true; $("start").disabled = true; $("stop").disabled = false; $("liveState").textContent = "Starting...";
      tick();
    } catch (e) { toast(e.message, "bad"); }
  }
  function stopLive() {
    running = false; stopStream(stream); stream = null; video.srcObject = null;
    canvas.getContext("2d").clearRect(0, 0, canvas.width, canvas.height);
    $("start").disabled = false; $("stop").disabled = true; $("liveState").textContent = "";
  }
  $("start").addEventListener("click", startLive);
  $("stop").addEventListener("click", () => { stopLive(); say("Camera stopped", "mute"); });
  window.addEventListener("beforeunload", stopLive);
})();
