// Claims pages (Agent B). External file only: the CSP blocks inline scripts.
(function () {
  document.addEventListener("DOMContentLoaded", function () {
    // ======[ Tab from the URL hash (#verification, #evidence) ]=========
    if (location.hash && window.bootstrap) {
      var trigger = document.querySelector('[data-bs-toggle="tab"][href="' + location.hash + '"]');
      if (trigger) window.bootstrap.Tab.getOrCreateInstance(trigger).show();
    }

    // ======[ Drag to reorder ]=========
    var list = document.querySelector('[data-reorder-list="on"]');
    if (list) {
      var dragged = null;
      list.querySelectorAll("li[data-id]").forEach(function (li) {
        li.addEventListener("dragstart", function (e) { dragged = li; li.classList.add("dragging"); e.dataTransfer.effectAllowed = "move"; e.dataTransfer.setData("text/plain", li.dataset.id); });
        li.addEventListener("dragend", function () { li.classList.remove("dragging"); list.querySelectorAll(".drop-target").forEach(function (x) { x.classList.remove("drop-target"); }); save(); });
        li.addEventListener("dragover", function (e) {
          e.preventDefault(); if (!dragged || dragged === li) return;
          var after = e.clientY > li.getBoundingClientRect().top + li.offsetHeight / 2;
          list.insertBefore(dragged, after ? li.nextSibling : li);
        });
      });
      var tokenInput = document.querySelector('[data-reorder-form] input[name="__RequestVerificationToken"]');
      var save = function () {
        if (!tokenInput) return;
        var ids = Array.prototype.map.call(list.querySelectorAll("li[data-id]"), function (li) { return li.dataset.id; });
        fetch("/candidate/claims/reorder", { method: "POST", credentials: "same-origin",
          headers: { "Content-Type": "application/json", "RequestVerificationToken": tokenInput.value }, body: JSON.stringify(ids) })
          .catch(function () { /* order is re-read from the server on the next load */ });
      };
    }

    // ======[ Admin score weights: live max preview ]=========
    var max = document.querySelector("[data-weight-max]");
    if (max) {
      var pts = document.querySelectorAll("[data-weight-points]"), caps = document.querySelectorAll("[data-weight-cap]");
      var update = function () { var s = 0; for (var i = 0; i < pts.length; i++) s += (parseInt(pts[i].value, 10) || 0) * (parseInt(caps[i].value, 10) || 0); max.textContent = String(s); };
      document.querySelectorAll("[data-weight-points],[data-weight-cap]").forEach(function (el) { el.addEventListener("input", update); });
    }
  });
})();
