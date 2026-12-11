// ProofCV UI interactions. Theme and motion are client-side presentation only.
(function () {
  var KEY = "pcv-theme";
  function stored() { try { return localStorage.getItem(KEY); } catch (e) { return null; } }
  function preferred() { return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light"; }

  function apply(theme, animate) {
    var root = document.documentElement;
    if (animate) root.classList.add("pcv-theme-switching");

    root.setAttribute("data-bs-theme", theme);
    if (animate) {
      void root.offsetHeight;
      root.classList.remove("pcv-theme-switching");
    }

    document.querySelectorAll("[data-theme-toggle]").forEach(function (button) {
      var dark = theme === "dark";

      button.setAttribute("aria-pressed", dark ? "true" : "false");
      button.setAttribute(
        "aria-label",
        dark ? "Switch to light theme" : "Switch to dark theme"
      );
      button.setAttribute(
        "title",
        dark ? "Switch to light theme" : "Switch to dark theme"
      );
    });
  }
  apply(stored() || preferred(), false);

  // Follow the operating system while the user has not chosen a theme, and keep other open tabs in sync.
  if (window.matchMedia) {
    var mq = window.matchMedia("(prefers-color-scheme: dark)");
    var onSystem = function () { if (!stored()) apply(preferred(), false); };
    if (mq.addEventListener) mq.addEventListener("change", onSystem); else if (mq.addListener) mq.addListener(onSystem);
  }
  window.addEventListener("storage", function (e) { if (e.key === KEY && (e.newValue === "dark" || e.newValue === "light")) apply(e.newValue, false); });

  document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll("[data-theme-toggle]").forEach(function (button) {
    button.addEventListener("click", function () {
      var next =
        document.documentElement.getAttribute("data-bs-theme") === "dark"
          ? "light"
          : "dark";

      apply(next, true);

      try {
        localStorage.setItem(KEY, next);
      } catch (e) {
        // Storage may be unavailable.
      }
    });
  });
    // Synchronize the accessible toggle state after its markup exists.
    apply(document.documentElement.getAttribute("data-bs-theme") || "light", false);

    // Animate trust-score rings from their initial state without changing their value.
    document.querySelectorAll(".pcv-score-ring[data-score]").forEach(function (el) {
      var score = Number(el.getAttribute("data-score"));
      if (Number.isFinite(score)) requestAnimationFrame(function () { el.style.setProperty("--pcv-score", Math.max(0, Math.min(100, score))); });
    });

    // Small, accessible reveal for long pages. Content remains visible if observers are unavailable.
    if ("IntersectionObserver" in window && !window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      var revealItems = document.querySelectorAll(".pcv-dashboard .card, .pcv-dashboard .list-group-item");
      var observer = new IntersectionObserver(function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) { entry.target.classList.add("pcv-in-view"); observer.unobserve(entry.target); }
        });
      }, { threshold: 0.08 });
      revealItems.forEach(function (item) { item.classList.add("pcv-reveal"); observer.observe(item); });
    }

    // Password visibility toggle.
    document.querySelectorAll("[data-password-toggle]").forEach(function (button) {
      button.addEventListener("click", function () {
        var group = button.closest(".input-group");
        var input = group ? group.querySelector("input") : null;
        if (!input) return;
        var show = input.type === "password";
        input.type = show ? "text" : "password";
        button.setAttribute("aria-pressed", show ? "true" : "false");
        button.setAttribute("aria-label", show ? "Hide password" : "Show password");
        button.setAttribute("title", show ? "Hide password" : "Show password");
        var icon = button.querySelector("i");
        if (icon) {
          icon.classList.toggle("bi-eye", !show);
          icon.classList.toggle("bi-eye-slash", show);
        }
      });
    });

    // Notification bell.
    var bell = document.querySelector("[data-notification-bell]");
    if (!bell) return;
    var list = bell.querySelector("[data-bell-list]"), count = bell.querySelector("[data-bell-count]");
    function render(d) {
      if (!count || !list) return;
      count.textContent = d.unread > 9 ? "9+" : String(d.unread);
      count.classList.toggle("d-none", d.unread === 0);
      list.textContent = "";
      if (!d.items.length) { var empty = document.createElement("div"); empty.className = "list-group-item text-muted small"; empty.textContent = "No notifications yet."; list.appendChild(empty); return; }
      d.items.forEach(function (n) {
        var a = document.createElement(n.linkUrl && n.linkUrl.charAt(0) === "/" ? "a" : "div");
        a.className = "list-group-item" + (n.isRead ? "" : " list-group-item-primary");
        if (a.tagName === "A") a.href = n.linkUrl;
        var title = document.createElement("strong"); title.textContent = n.title;
        var body = document.createElement("div"); body.className = "small"; body.textContent = n.body;
        a.appendChild(title); a.appendChild(body); list.appendChild(a);
      });
    }
    bell.addEventListener("show.bs.dropdown", function () {
      fetch("/notifications/latest", { headers: { "X-Requested-With": "fetch" }, credentials: "same-origin" })
        .then(function (response) { return response.json(); }).then(render).catch(function () { /* preserve existing state */ });
    });
  });
})();
