/* Overview review mockups: the few behaviours the kit's app.js does not have. Plain JS, works from file://. */
document.addEventListener("DOMContentLoaded", function () {
  function all(s, el) { return Array.prototype.slice.call((el || document).querySelectorAll(s)); }

  // Closed, counted sections: [data-more=id] shows and hides every [data-more-of=id].
  all("[data-more]").forEach(function (b) {
    b.addEventListener("click", function () {
      var open = b.getAttribute("aria-expanded") !== "true";
      b.setAttribute("aria-expanded", open ? "true" : "false");
      all('[data-more-of="' + b.getAttribute("data-more") + '"]').forEach(function (el) { el.hidden = !open; });
      var w = b.querySelector("[data-word]");
      if (w) w.textContent = open ? "Hide" : "Show";
    });
  });

  // The calm pages' tip goes away with Got it.
  all("[data-gotit]").forEach(function (b) {
    b.addEventListener("click", function () { b.closest(".callout").remove(); });
  });

  // Start: the fit check opens for the row that was pressed.
  all("[data-start]").forEach(function (b) {
    b.addEventListener("click", function () {
      var t = document.getElementById("ov-start-t"), w = document.getElementById("ov-start-w");
      if (t) t.textContent = "Start " + b.getAttribute("data-start") + " on " + b.getAttribute("data-node");
      if (w) w.textContent = b.getAttribute("data-node");
    });
  });

  // V3: "more" shows only under a cause that is longer than its two lines.
  function clamp() {
    all(".ov-clamp").forEach(function (c) {
      var m = c.parentElement.querySelector(".ov-more");
      if (m) m.hidden = c.scrollHeight <= c.clientHeight + 1;
    });
  }
  clamp();
  window.addEventListener("resize", clamp);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(clamp);

  // Scope (busy V2 only; elsewhere the node choices are disabled): the strip names the node, Needs you counts
  // what is on it, everything that stays fleet-wide is tagged, and the node's history opens under the cards.
  var scope = document.getElementById("ov-scope"), reset = document.getElementById("ov-reset");
  function setScope(v) {
    if (scope) scope.value = v;
    if (reset) reset.hidden = v === "all";
    all("[data-when-scoped]").forEach(function (el) { el.hidden = v === "all"; });
    all("[data-scope-name]").forEach(function (el) { el.textContent = v; });
    all("main [data-on]").forEach(function (li) { li.querySelector(".ov-here").hidden = li.getAttribute("data-on") !== v; });
    all("[data-scope-count]").forEach(function (el) { el.textContent = all('main [data-on="' + v + '"]').length; });
    var panes = all("[data-node-history]");
    panes.forEach(function (p) { p.hidden = p.getAttribute("data-node-history") !== v; });
    all("[data-machine]").forEach(function (c) { c.classList.toggle("card--sel", c.getAttribute("data-machine") === v); });
    var shown = panes.filter(function (p) { return !p.hidden; })[0];
    if (shown) shown.scrollIntoView({ block: "nearest", behavior: "smooth" });
  }
  if (scope) scope.addEventListener("change", function () { setScope(scope.value); });
  if (reset) reset.addEventListener("click", function () { setScope("all"); });
  all("[data-scope]").forEach(function (a) {
    a.addEventListener("click", function (e) { e.preventDefault(); setScope(a.getAttribute("data-scope")); });
  });
});
