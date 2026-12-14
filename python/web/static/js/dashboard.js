"use strict";
(async () => {
  try {
    const d = await api("/api/dashboard");
    document.getElementById("k-total").textContent = d.total;
    document.getElementById("k-wanted").textContent = d.wanted;
    document.getElementById("k-custody").textContent = d.custody;
    document.getElementById("k-faces").textContent = d.faces;
    document.getElementById("k-sight").textContent = d.sightings7;
    const recent = document.getElementById("recent");
    recent.replaceChildren(...(d.recent.length ? d.recent.map(s => h("tr", {},
      h("td", {}, fmtTime(s.seen_at)), h("td", {}, s.full_name || "(deleted)"), h("td", {}, s.case_no || "-"),
      h("td", {}, Math.round(s.similarity) + "%"))) : [h("tr", {}, h("td", { colspan: 4, class: "empty" }, "No sightings yet"))]));
    document.getElementById("latest").replaceChildren(...d.latest.map(c => h("tr", {},
      h("td", {}, c.case_no), h("td", {}, c.full_name), h("td", {}, c.city || "-"), h("td", {}, pillStatus(c.status)))));
  } catch (e) { toast(e.message, "bad"); }
})();
