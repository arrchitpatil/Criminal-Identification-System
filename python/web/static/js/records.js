"use strict";
(() => {
  const $ = id => document.getElementById(id);
  const rowsEl = $("rows"), detail = $("detail"), q = $("q"), statusFilter = $("statusFilter");
  const recDlg = $("recDlg"), recForm = $("recForm"), crimeDlg = $("crimeDlg"), crimeForm = $("crimeForm"), camDlg = $("camDlg");
  let selectedId = null, editingId = null, timer = null, stream = null, captured = 0;

  /* ---------------- list ---------------- */
  async function load(selectId) {
    try {
      const rows = await api(`/api/criminals?q=${encodeURIComponent(q.value)}&status=${encodeURIComponent(statusFilter.value)}`);
      rowsEl.replaceChildren(...(rows.length ? rows.map(c => {
        const tr = h("tr", { class: "click" + (c.id === (selectId ?? selectedId) ? " sel" : ""), onclick: () => select(c.id) },
          h("td", {}, c.case_no), h("td", {}, c.full_name), h("td", {}, c.city || "-"),
          h("td", {}, pillStatus(c.status)), h("td", {}, h("span", { class: "pill r-" + c.risk_level }, c.risk_level)), h("td", {}, c.enc_count));
        tr.dataset.id = c.id;
        return tr;
      }) : [h("tr", {}, h("td", { colspan: 6, class: "empty" }, "No records match"))]));
      const want = selectId ?? selectedId;
      if (rows.length) await select(rows.some(r => r.id === want) ? want : rows[0].id);
      else { selectedId = null; detail.replaceChildren(h("div", { class: "empty" }, "No records")); }
    } catch (e) { toast(e.message, "bad"); }
  }

  async function select(id) {
    selectedId = id;
    rowsEl.querySelectorAll("tr").forEach(tr => tr.classList.toggle("sel", tr.dataset.id === String(id)));
    try { renderDetail(await api(`/api/criminals/${id}`)); } catch (e) { toast(e.message, "bad"); }
  }

  /* ---------------- detail ---------------- */
  function renderDetail(c) {
    const loc = [c.city, c.state].filter(Boolean).join(", ") || "-";
    const info = [`Gender: ${c.gender}  ·  Born: ${c.dob || "-"}  ·  Height: ${c.height_cm ? c.height_cm + " cm" : "-"}`, `Location: ${loc}`];
    if (c.address) info.push("Address: " + c.address);
    if (c.notes) info.push("Notes: " + c.notes);
    const photo = h("img", { class: "photo", alt: "", src: c.photo_url || "/assets/branding/avatar_placeholder.png" });
    const crimes = c.crimes.length ? h("table", {}, h("thead", {}, h("tr", {}, h("th", {}, "DATE"), h("th", {}, "OFFENCE"), h("th", {}, "CITY"), h("th", {}, "FIR"), CAN_EDIT ? h("th", {}) : null)),
      h("tbody", {}, c.crimes.map(x => h("tr", {}, h("td", {}, x.occurred_on || "-"), h("td", {}, x.crime_type), h("td", {}, x.city || "-"), h("td", {}, x.fir_no || "-"),
        CAN_EDIT ? h("td", {}, h("button", { class: "btn ghost", title: "Remove", onclick: () => removeCrime(x.id) }, "✕")) : null))))
      : h("div", { class: "empty" }, "No offences recorded");
    detail.replaceChildren(
      h("div", { class: "detail-head" }, photo, h("div", {},
        h("h2", {}, c.full_name), h("div", { class: "t-muted" }, c.case_no + (c.alias ? "   a.k.a. " + c.alias : "")),
        h("div", { class: "row", style: "margin-top:10px" }, pillStatus(c.status), pillRisk(c.risk_level),
          h("span", { class: "pill" }, c.enc_count ? `${c.enc_count} face photo(s)` : "no face data")))),
      h("div", { class: "info" }, info.join("\n")),
      h("div", { class: "scroll", style: "max-height:220px" }, crimes),
      CAN_EDIT ? h("div", { class: "row", style: "margin-top:16px" },
        h("button", { class: "btn primary", onclick: () => $("photoInput").click() }, "Enroll photos"),
        h("button", { class: "btn", onclick: openCam }, "Enroll by camera"),
        h("button", { class: "btn", onclick: openCrime }, "+ Offence"),
        h("span", { class: "spacer" }),
        h("button", { class: "btn", onclick: () => openRecord(c) }, "Edit"),
        h("button", { class: "btn danger", onclick: () => del(c) }, "Delete")) : null);
  }

  /* ---------------- create / edit ---------------- */
  function clearErrors(form) { form.querySelectorAll("[data-err]").forEach(e => e.textContent = ""); }
  function showErrors(form, fields) { for (const [k, v] of Object.entries(fields || {})) { const el = form.querySelector(`[data-err="${k}"]`); if (el) el.textContent = v; } }

  function openRecord(c) {
    editingId = c ? c.id : null;
    $("recTitle").textContent = c ? "Edit record" : "New criminal record";
    recForm.reset(); clearErrors(recForm);
    if (c) for (const el of recForm.elements) if (el.name && c[el.name] !== null && c[el.name] !== undefined) el.value = c[el.name];
    recDlg.showModal();
  }
  recForm.addEventListener("submit", async e => {
    e.preventDefault(); clearErrors(recForm);
    const body = Object.fromEntries(new FormData(recForm).entries());
    try {
      const saved = await api(editingId ? `/api/criminals/${editingId}` : "/api/criminals", { method: editingId ? "PUT" : "POST", json: body });
      recDlg.close(); toast("Record saved", "good"); await load(saved.id);
    } catch (err) { showErrors(recForm, err.data && err.data.fields); toast(err.message, "bad"); }
  });
  async function del(c) {
    if (!confirm(`Delete ${c.full_name} (${c.case_no}) together with all offences and face data?\nThis cannot be undone.`)) return;
    try { await api(`/api/criminals/${c.id}`, { method: "DELETE" }); selectedId = null; toast("Record deleted", "good"); await load(); }
    catch (e) { toast(e.message, "bad"); }
  }

  /* ---------------- offences ---------------- */
  async function openCrime() {
    crimeForm.reset(); clearErrors(crimeForm);
    try { $("typeList").replaceChildren(...(await api("/api/crime-types")).map(t => h("option", { value: t }))); } catch (_) {}
    crimeDlg.showModal();
  }
  crimeForm.addEventListener("submit", async e => {
    e.preventDefault(); clearErrors(crimeForm);
    try {
      await api(`/api/criminals/${selectedId}/crimes`, { method: "POST", json: Object.fromEntries(new FormData(crimeForm).entries()) });
      crimeDlg.close(); toast("Offence added", "good"); await select(selectedId);
    } catch (err) { showErrors(crimeForm, err.data && err.data.fields); toast(err.message, "bad"); }
  });
  async function removeCrime(id) {
    if (!confirm("Remove this offence?")) return;
    try { await api(`/api/crimes/${id}`, { method: "DELETE" }); await select(selectedId); } catch (e) { toast(e.message, "bad"); }
  }

  /* ---------------- enroll: files ---------------- */
  async function enroll(files) {
    const fd = new FormData();
    for (const f of files) fd.append("images", f, f.name || "capture.jpg");
    try {
      const r = await api(`/api/criminals/${selectedId}/enroll`, { method: "POST", form: fd });
      reportEnroll(r); await load(selectedId); return r;
    } catch (err) {
      const r = err.data;
      if (r && r.results) reportEnroll(r); else toast(err.message, "bad");
      return null;
    }
  }
  function reportEnroll(r) {
    const bad = (r.results || []).filter(x => !x.ok).map(x => `${x.image}: ${x.error}`);
    toast(`${r.enrolled} face photo(s) enrolled` + (bad.length ? `. Skipped: ${bad.slice(0, 4).join("; ")}` : ""), r.enrolled ? "good" : "bad");
  }
  $("photoInput").addEventListener("change", async e => { if (e.target.files.length) await enroll([...e.target.files]); e.target.value = ""; });

  /* ---------------- enroll: camera ---------------- */
  async function openCam() {
    captured = 0; $("camCount").textContent = "0 captured";
    camDlg.showModal();
    try { stream = await openCamera($("camVideo")); await fillCameraList($("camSelect")); }
    catch (e) { toast(e.message, "bad"); camDlg.close(); }
  }
  $("camSelect").addEventListener("change", async e => { stopStream(stream); try { stream = await openCamera($("camVideo"), e.target.value); } catch (x) { toast(x.message, "bad"); } });
  $("camShot").addEventListener("click", async () => {
    const v = $("camVideo"); if (!v.videoWidth) return;
    $("camShot").disabled = true;
    const r = await enroll([new File([await frameBlob(v, 1280, 0.92)], "capture.jpg", { type: "image/jpeg" })]);
    if (r && r.enrolled) { captured += r.enrolled; $("camCount").textContent = `${captured} captured`; }
    $("camShot").disabled = false;
  });
  camDlg.addEventListener("close", () => { stopStream(stream); stream = null; });
  $("camClose").addEventListener("click", () => camDlg.close());

  /* ---------------- wiring ---------------- */
  document.querySelectorAll("[data-close]").forEach(b => b.addEventListener("click", () => b.closest("dialog").close()));
  if ($("newBtn")) $("newBtn").addEventListener("click", () => openRecord(null));
  q.addEventListener("input", () => { clearTimeout(timer); timer = setTimeout(() => load(), 300); });
  statusFilter.addEventListener("change", () => load());
  load();
})();
