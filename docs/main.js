/* IP Switcher landing page interactions. Everything works without JS except the reveal entrances. */
(function () {
  "use strict";

  var doc = document.documentElement;
  doc.classList.add("js");

  var reduceMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  /* ---------- Scroll entrances ---------- */
  var revealItems = Array.prototype.slice.call(document.querySelectorAll("[data-reveal]"));

  document.querySelectorAll("[data-stagger]").forEach(function (group) {
    Array.prototype.forEach.call(group.querySelectorAll("[data-reveal]"), function (el, i) {
      if (!el.style.getPropertyValue("--d")) el.style.setProperty("--d", i * 70 + "ms");
    });
  });

  if (reduceMotion || !("IntersectionObserver" in window)) {
    revealItems.forEach(function (el) {
      el.classList.add("is-in");
    });
  } else {
    var io = new IntersectionObserver(
      function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) {
            entry.target.classList.add("is-in");
            io.unobserve(entry.target);
          }
        });
      },
      { threshold: 0.15, rootMargin: "0px 0px -4% 0px" }
    );
    revealItems.forEach(function (el) {
      io.observe(el);
    });
  }

  /* ---------- Feature statements: switches ---------- */
  document.querySelectorAll(".band .switch").forEach(function (sw) {
    sw.addEventListener("click", function () {
      var band = sw.closest(".band");
      var on = band.getAttribute("data-on") !== "true";
      band.setAttribute("data-on", on ? "true" : "false");
      sw.setAttribute("aria-checked", on ? "true" : "false");
    });
  });

  /* ---------- Showcase: live profile switcher ---------- */
  var showcase = document.querySelector(".showcase");
  var demoTitle = document.getElementById("demo-title");
  var demoNote = document.getElementById("demo-note");
  var demoValue = document.getElementById("pp-value");
  var demoItems = Array.prototype.slice.call(document.querySelectorAll(".pp-item"));

  demoItems.forEach(function (btn) {
    btn.addEventListener("click", function () {
      var dhcp = btn.getAttribute("data-mode") === "dhcp";
      demoItems.forEach(function (b) {
        var active = b === btn;
        b.classList.toggle("is-active", active);
        b.setAttribute("aria-pressed", active ? "true" : "false");
      });
      showcase.classList.toggle("mode-dhcp", dhcp);
      demoTitle.textContent = dhcp ? "Automatic mode" : "Static mode";
      demoNote.textContent = btn.getAttribute("data-note");
      demoValue.textContent = btn.getAttribute("data-name");
    });
  });

  /* ---------- How it works: slider through the stages ---------- */
  var range = document.getElementById("stage-range");
  var steps = document.querySelector(".steps");
  var clauses = Array.prototype.slice.call(document.querySelectorAll(".clause"));
  var shots = Array.prototype.slice.call(document.querySelectorAll(".stage-shot"));
  var labels = Array.prototype.slice.call(document.querySelectorAll(".stage-labels li"));
  var stageNames = ["Save a profile", "Pick a network card", "Switch from the tray", "Use DHCP"];

  function setStage(index) {
    var last = stageNames.length - 1;
    var i = Math.max(0, Math.min(last, Number(index) || 0));
    clauses.forEach(function (el, k) {
      el.classList.toggle("is-active", k === i);
    });
    shots.forEach(function (el, k) {
      el.classList.toggle("is-active", k === i);
      el.setAttribute("aria-hidden", k === i ? "false" : "true");
    });
    labels.forEach(function (el, k) {
      el.classList.toggle("is-current", k === i);
    });
    steps.style.setProperty("--p", (i / last).toFixed(4));
    range.setAttribute("aria-valuetext", "Stage " + (i + 1) + " of 4: " + stageNames[i]);
  }

  range.addEventListener("input", function () {
    setStage(range.value);
  });
  setStage(range.value);
})();
