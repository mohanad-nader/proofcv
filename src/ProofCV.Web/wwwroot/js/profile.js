// ======[ profile.js: publish dialog, slug check, CV builder ]=========
(function () {
  'use strict';

  // Confirmation dialog for publishing
  document.querySelectorAll('[data-open-dialog]').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var d = document.querySelector(btn.getAttribute('data-open-dialog'));
      if (d && d.showModal) d.showModal();
    });
  });
  document.querySelectorAll('[data-close-dialog]').forEach(function (btn) {
    btn.addEventListener('click', function () { var d = btn.closest('dialog'); if (d) d.close(); });
  });

  // Live slug availability
  var slugForm = document.querySelector('[data-slug-check]');
  if (slugForm) {
    var input = slugForm.querySelector('#Slug'), status = document.getElementById('slugStatus'), timer = null;
    input.addEventListener('input', function () {
      clearTimeout(timer);
      timer = setTimeout(function () {
        var url = slugForm.getAttribute('data-slug-check') + '?slug=' + encodeURIComponent(input.value);
        fetch(url, { headers: { 'X-Requested-With': 'fetch' }, credentials: 'same-origin' })
          .then(function (r) { return r.json(); })
          .then(function (j) { status.textContent = j.reason || ''; status.className = 'small ' + (j.valid && j.available ? 'text-success' : 'text-danger'); })
          .catch(function () { status.textContent = ''; });
      }, 300);
    });
  }

  // CV builder: drag to reorder sections, refresh preview and download link
  var form = document.getElementById('cvForm');
  if (form) {
    var list = document.getElementById('sectionList'), dragging = null;
    var frame = document.getElementById('cvPreview'), link = document.getElementById('cvDownload');

    function query() {
      var p = new URLSearchParams();
      var tpl = form.querySelector('input[name="TemplateKey"]:checked');
      if (tpl) p.set('templateKey', tpl.value);
      form.querySelectorAll('input[name="claimIds"]:checked').forEach(function (c) { p.append('claimIds', c.value); });
      if (form.querySelector('#includeScore').checked) p.set('includeScore', 'true');
      if (form.querySelector('#includeEmail').checked) p.set('includeEmail', 'true');
      var keys = Array.prototype.map.call(list.querySelectorAll('li'), function (li) { return li.getAttribute('data-key'); });
      p.set('sectionOrder', keys.join(','));
      return p.toString();
    }
    function refresh() {
      var q = query();
      if (frame) frame.src = form.getAttribute('data-preview') + '?' + q;
      if (link) link.href = form.getAttribute('data-download') + '?' + q;
    }
    form.addEventListener('change', refresh);

    list.addEventListener('dragstart', function (e) { dragging = e.target.closest('li'); if (dragging) dragging.classList.add('dragging'); });
    list.addEventListener('dragend', function () { if (dragging) dragging.classList.remove('dragging'); dragging = null; refresh(); });
    list.addEventListener('dragover', function (e) {
      e.preventDefault();
      var over = e.target.closest('li');
      if (!dragging || !over || over === dragging) return;
      var after = e.clientY > over.getBoundingClientRect().top + over.offsetHeight / 2;
      list.insertBefore(dragging, after ? over.nextSibling : over);
    });
  }
})();
