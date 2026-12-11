// Countdown for the Codeforces challenge window, and print button. No inline scripts (CSP).
(function () {
    document.querySelectorAll('[data-countdown-end]').forEach(function (el) {
        var end = Date.parse(el.getAttribute('data-countdown-end'));
        if (isNaN(end)) return;
        function tick() {
            var left = Math.floor((end - Date.now()) / 1000);
            if (left <= 0) { el.textContent = 'time window ended'; clearInterval(timer); return; }
            el.textContent = Math.floor(left / 60) + ':' + String(left % 60).padStart(2, '0');
        }
        var timer = setInterval(tick, 1000); tick();
    });
    document.querySelectorAll('[data-print]').forEach(function (b) { b.addEventListener('click', function () { window.print(); }); });
})();
