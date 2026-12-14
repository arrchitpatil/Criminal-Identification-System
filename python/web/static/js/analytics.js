"use strict";
(() => {
  const $ = id => document.getElementById(id);
  let items = [], current = 0;

  function show(i) {
    current = i;
    document.querySelectorAll("#list button").forEach((b, n) => b.classList.toggle("on", n === i));
    const it = items[i];
    $("view").replaceChildren(h("img", { src: it.url, alt: it.title }));
    $("download").href = it.url; $("download").download = it.key + ".png";
  }
  function render() {
    if (!items.length) { $("list").replaceChildren(); $("view").replaceChildren(h("div", { class: "empty" }, "No charts yet - press Regenerate")); return; }
    $("list").replaceChildren(...items.map((it, i) => h("button", { onclick: () => show(i) }, it.title)));
    show(Math.min(current, items.length - 1));
  }
  async function regenerate() {
    $("regen").disabled = true; $("state").textContent = "Generating charts with Matplotlib...";
    try { items = await api("/api/charts/generate", { method: "POST", json: { theme: $("theme").value } }); $("state").textContent = "Done"; render(); }
    catch (e) { $("state").textContent = "Failed"; toast(e.message, "bad"); }
    $("regen").disabled = false;
  }
  $("regen").addEventListener("click", regenerate);
  (async () => {
    try { items = await api("/api/charts"); } catch (e) { toast(e.message, "bad"); }
    items.length ? render() : regenerate();
  })();
})();
