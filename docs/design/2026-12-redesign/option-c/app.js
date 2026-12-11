/* Option C prototype behaviour: theme, activity panel, command palette, tabs, segmented panes, dialogs,
   drawers, menus, toasts, field help, state switches and design notes. Plain JS, works from file://. */
(function () {
  var root = document.documentElement;
  var saved = null;
  try { saved = localStorage.getItem("mirbad-c-theme"); } catch (e) { }
  var theme = saved || (matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light");
  root.setAttribute("data-bs-theme", theme);
  try { if (localStorage.getItem("mirbad-c-notes") === "1") root.classList.add("show-notes"); } catch (e) { }

  function $(s, el) { return (el || document).querySelector(s); }
  function $$(s, el) { return Array.prototype.slice.call((el || document).querySelectorAll(s)); }

  document.addEventListener("DOMContentLoaded", function () {
    // Theme toggle
    $$("[data-theme-toggle]").forEach(function (b) {
      b.addEventListener("click", function () {
        theme = root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";
        root.setAttribute("data-bs-theme", theme);
        try { localStorage.setItem("mirbad-c-theme", theme); } catch (e) { }
      });
    });
    // Design notes toggle (review aid, not product UI)
    $$("[data-notes-toggle]").forEach(function (b) {
      b.addEventListener("click", function () {
        var on = root.classList.toggle("show-notes");
        try { localStorage.setItem("mirbad-c-notes", on ? "1" : "0"); } catch (e) { }
      });
    });

    // Drawers: [data-drawer=id] opens <aside class=drawer id=id>
    var scrim = $(".scrim");
    var lastOpener = null;
    function closeDrawers() {
      $$(".drawer.open").forEach(function (d) { d.classList.remove("open"); d.setAttribute("aria-hidden", "true"); });
      if (scrim) scrim.classList.remove("open");
      if (lastOpener) { lastOpener.focus(); lastOpener = null; }
    }
    function openDrawer(id, opener) {
      var d = document.getElementById(id);
      if (!d) return;
      closeDrawers();
      lastOpener = opener || null;
      d.classList.add("open");
      d.setAttribute("aria-hidden", "false");
      if (scrim) scrim.classList.add("open");
      var f = d.querySelector("button, a, input, select, textarea");
      if (f) f.focus();
    }
    $$("[data-drawer]").forEach(function (b) {
      b.addEventListener("click", function (e) { e.preventDefault(); openDrawer(b.getAttribute("data-drawer"), b); });
    });
    $$("[data-close-drawer]").forEach(function (b) { b.addEventListener("click", closeDrawers); });
    if (scrim) scrim.addEventListener("click", closeDrawers);
    if (location.hash === "#activity") openDrawer("activity");
    $$("[data-open-on-load]").forEach(function (d) { openDrawer(d.id); });

    // Dialogs: [data-dialog=id] opens <dialog id=id>
    $$("[data-dialog]").forEach(function (b) {
      b.addEventListener("click", function (e) {
        e.preventDefault();
        var d = document.getElementById(b.getAttribute("data-dialog"));
        if (d && d.showModal) d.showModal();
      });
    });
    $$("dialog [data-close]").forEach(function (b) {
      b.addEventListener("click", function () { b.closest("dialog").close(); });
    });
    $$("dialog.dlg").forEach(function (d) {
      d.addEventListener("click", function (e) { if (e.target === d) d.close(); });
    });
    var auto = $("dialog[data-show-on-load]");
    if (auto && auto.showModal) auto.showModal();

    // Tabs: <div class=tabs data-tabs> with buttons aria-controls=paneId
    $$("[data-tabs]").forEach(function (bar) {
      var btns = $$("[role=tab]", bar);
      btns.forEach(function (b) {
        b.addEventListener("click", function () {
          btns.forEach(function (o) {
            var sel = o === b;
            o.setAttribute("aria-selected", sel ? "true" : "false");
            var p = document.getElementById(o.getAttribute("aria-controls"));
            if (p) p.hidden = !sel;
          });
          if (bar.hasAttribute("data-hash")) history.replaceState(null, "", "#" + b.getAttribute("aria-controls"));
        });
      });
      // a link to #paneId opens that tab, on load and from inside the page ("Go to field", "see Services")
      function openHash() {
        var t = btns.filter(function (b) { return "#" + b.getAttribute("aria-controls") === location.hash; })[0];
        if (t && t.getAttribute("aria-selected") !== "true") t.click();
      }
      if (bar.hasAttribute("data-hash")) { if (location.hash) openHash(); window.addEventListener("hashchange", openHash); }
    });

    // Segmented panes: <div class=seg data-seg=group> buttons data-pane=value; [data-pane-of=group][data-value]
    $$("[data-seg]").forEach(function (seg) {
      var group = seg.getAttribute("data-seg");
      var btns = $$("button", seg);
      btns.forEach(function (b) {
        b.addEventListener("click", function () {
          btns.forEach(function (o) { o.setAttribute("aria-pressed", o === b ? "true" : "false"); });
          var v = b.getAttribute("data-pane");
          $$("[data-pane-of='" + group + "']").forEach(function (p) {
            var vals = (p.getAttribute("data-value") || "").split(" ");
            p.hidden = vals.indexOf(v) < 0;
          });
        });
      });
    });

    // Option cards act as radio groups: <div data-radio> with .ocard children
    $$("[data-radio]").forEach(function (g) {
      $$(".ocard", g).forEach(function (c) {
        c.addEventListener("click", function () {
          if (c.getAttribute("aria-disabled") === "true") return;
          $$(".ocard", g).forEach(function (o) { o.setAttribute("aria-pressed", o === c ? "true" : "false"); });
        });
      });
    });
    $$(".switch").forEach(function (s) {
      s.addEventListener("click", function () { s.setAttribute("aria-checked", s.getAttribute("aria-checked") === "true" ? "false" : "true"); });
    });

    // Row menus
    $$(".menu > .btn, .menu > .swbtn").forEach(function (b) {
      b.addEventListener("click", function (e) {
        e.stopPropagation();
        var m = b.parentElement, was = m.classList.contains("open");
        $$(".menu.open").forEach(function (o) { o.classList.remove("open"); });
        if (!was) m.classList.add("open");
        b.setAttribute("aria-expanded", was ? "false" : "true");
      });
    });
    document.addEventListener("click", function () { $$(".menu.open").forEach(function (o) { o.classList.remove("open"); }); });

    // Copy buttons: visible feedback, also when the browser refuses
    $$("[data-copy]").forEach(function (b) {
      b.addEventListener("click", function () {
        var label = b.getAttribute("data-label") || b.textContent;
        b.setAttribute("data-label", label);
        b.textContent = "Copied";
        setTimeout(function () { b.textContent = label; }, 1600);
      });
    });


    // Outcome messages: [data-toast="text"] reports the result of an action next to the page edge.
    // data-toast-kind = ok (default) | bad | warn. In the product the message also lands beside the control.
    var toasts = $(".toasts");
    function toast(text, kind) {
      if (!toasts) return;
      var t = document.createElement("div");
      t.className = "toast " + (kind || "ok");
      t.setAttribute("role", kind === "bad" ? "alert" : "status");
      t.textContent = text;
      toasts.appendChild(t);
      setTimeout(function () { t.remove(); }, 4200);
    }
    $$("[data-toast]").forEach(function (b) {
      b.addEventListener("click", function (e) {
        if (b.tagName === "A" && b.getAttribute("href") === "#") e.preventDefault();
        toast(b.getAttribute("data-toast"), b.getAttribute("data-toast-kind"));
        var dlg = b.closest("dialog"); if (dlg) dlg.close();
      });
    });

    // Field help: the (i) button opens the text and it stays until closed.
    $$(".help > button").forEach(function (b) {
      b.setAttribute("aria-expanded", "false");
      b.addEventListener("click", function (e) {
        e.stopPropagation();
        var h = b.parentElement, was = h.classList.contains("open");
        $$(".help.open").forEach(function (o) { o.classList.remove("open"); $("button", o).setAttribute("aria-expanded", "false"); });
        if (!was) { h.classList.add("open"); b.setAttribute("aria-expanded", "true"); }
      });
    });
    document.addEventListener("click", function (e) {
      if (!e.target.closest || !e.target.closest(".help")) $$(".help.open").forEach(function (o) { o.classList.remove("open"); });
    });

    // Toggle buttons that only flip their own pressed state (filters, tags): [data-toggle]
    $$("[data-toggle]").forEach(function (b) {
      b.addEventListener("click", function () { b.setAttribute("aria-pressed", b.getAttribute("aria-pressed") === "true" ? "false" : "true"); });
    });
    // Row selection inside one table or list: [data-select] children get aria-selected / .sel, and an optional
    // data-show="id" pane ([data-detail]) is shown while its [data-detail] siblings hide.
    $$("[data-select]").forEach(function (g) {
      var rows = $$("[data-row]", g);
      rows.forEach(function (r) {
        r.addEventListener("click", function () {
          rows.forEach(function (o) { o.classList.toggle("sel", o === r); o.setAttribute("aria-pressed", o === r ? "true" : "false"); });
          var id = r.getAttribute("data-show"), pane = id && document.getElementById(id);
          if (pane) $$(":scope > *", pane.parentElement).forEach(function (x) { if (x.hasAttribute("data-detail")) x.hidden = x !== pane; });
        });
      });
    });

    // Command palette
    var pal = $(".palette");
    var input = pal && $("input", pal);
    function items() { return $$("li a", pal); }
    function filter() {
      var q = input.value.trim().toLowerCase();
      var first = null;
      $$("li", pal).forEach(function (li) {
        if (li.classList.contains("h")) return;
        var hit = !q || li.textContent.toLowerCase().indexOf(q) >= 0;
        li.hidden = !hit;
        var a = $("a", li);
        if (a) a.classList.remove("on");
        if (hit && !first) first = a;
      });
      $$("li.h", pal).forEach(function (h) {
        var n = h.nextElementSibling, any = false;
        while (n && !n.classList.contains("h")) { if (!n.hidden) any = true; n = n.nextElementSibling; }
        h.hidden = !any;
      });
      if (first) first.classList.add("on");
    }
    function openPalette() { if (!pal) return; pal.classList.add("open"); input.value = ""; filter(); input.focus(); }
    function closePalette() { if (pal) pal.classList.remove("open"); }
    $$("[data-palette]").forEach(function (b) { b.addEventListener("click", openPalette); });
    if (pal) {
      pal.addEventListener("click", function (e) { if (e.target === pal) closePalette(); });
      input.addEventListener("input", filter);
      input.addEventListener("keydown", function (e) {
        var vis = items().filter(function (a) { return !a.parentElement.hidden; });
        var i = vis.indexOf($("a.on", pal));
        if (e.key === "ArrowDown" || e.key === "ArrowUp") {
          e.preventDefault();
          if (i >= 0) vis[i].classList.remove("on");
          i = e.key === "ArrowDown" ? Math.min(vis.length - 1, i + 1) : Math.max(0, i - 1);
          if (vis[i]) { vis[i].classList.add("on"); vis[i].scrollIntoView({ block: "nearest" }); }
        } else if (e.key === "Enter" && vis[i]) { location.href = vis[i].getAttribute("href"); }
      });
    }

    document.addEventListener("keydown", function (e) {
      var typing = /INPUT|TEXTAREA|SELECT/.test((e.target.tagName || "")) || e.target.isContentEditable;
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") { e.preventDefault(); openPalette(); return; }
      if (e.key === "Escape") { closePalette(); closeDrawers(); $$(".menu.open, .help.open").forEach(function (o) { o.classList.remove("open"); }); return; }
      if (typing) return;
      if (e.key === "/") { e.preventDefault(); openPalette(); }
      if (e.key === ".") { openDrawer("activity"); }
    });
  });
})();
