// Phones and tablets: a list that is wider than the screen is shown as cards, one card per row, with the column name
// before each value (CSS: .table-cards in theme.css). Lists that fit stay tables; on a computer (1200px and wider) all stay tables.
// A table with data-cards="off" is never changed. Rows that page scripts add later get their labels too.
(function () {
    var WIDE = 1200, tables = [].slice.call(document.querySelectorAll('.app-main table.table')).filter(function (t) {
        return t.dataset.cards !== 'off' && !t.closest('.print-doc') && t.tHead;
    });
    if (!tables.length) return;

    // The column names, by column number (colspan counted), from the last header row.
    function names(t) {
        var row = t.tHead.rows[t.tHead.rows.length - 1], out = [];
        [].forEach.call(row.cells, function (c) { var s = c.textContent.replace(/\s+/g, ' ').trim(); for (var i = 0; i < (c.colSpan || 1); i++) out.push(s); });
        return out;
    }
    function label(t) {
        var cols = names(t), rows = t.querySelectorAll(':scope > tbody > tr, :scope > tfoot > tr');
        [].forEach.call(rows, function (r) {
            var i = 0, last = r.cells[r.cells.length - 1];
            // A total line with one value ("Pending after this entry | 0.00"): the words become the value's label.
            var filled = [].filter.call(r.cells, function (c) { return c.textContent.trim() || c.querySelector('input, select, .badge'); });
            var title = r.parentElement.tagName === 'TFOOT' && filled.length === 2 && filled[0] === r.cells[0] && (r.cells[0].colSpan || 1) > 1 ? r.cells[0] : null;
            [].forEach.call(r.cells, function (c) {
                var span = c.colSpan || 1, name = span > 1 ? '' : cols[i] || '';   // a cell over several columns ("Total", a note) is its own label
                if (title && c === filled[1]) name = title.textContent.replace(/\s+/g, ' ').trim();
                if (c.classList.contains('cell-title') !== (c === title)) c.classList.toggle('cell-title', c === title);
                if (c.dataset.label !== name) c.dataset.label = name;
                var act = !name && c === last && !!c.querySelector('.btn, button');   // Edit, Delete, Remove …: the card's bottom line
                if (c.classList.contains('cell-actions') !== act) c.classList.toggle('cell-actions', act);
                var empty = !c.textContent.trim() && !c.querySelector('input, select, textarea, button, a, img, .badge, .bi');
                if (c.classList.contains('cell-empty') !== empty) c.classList.toggle('cell-empty', empty);
                i += span;
            });
        });
        return rows.length;
    }
    function decide(t) {
        if (window.innerWidth >= WIDE) { t.classList.remove('table-cards'); return; }
        if (!t.offsetParent) { if (!t.classList.contains('table-cards') && names(t).length >= 5) t.classList.add('table-cards'); return; }   // in a hidden tab: a guess, decided again when shown
        var y = window.scrollY;
        t.classList.remove('table-cards');
        t.classList.toggle('table-cards', t.scrollWidth > t.parentElement.clientWidth + 2);
        if (window.scrollY !== y) window.scrollTo(0, y);
    }
    function all() { tables.forEach(decide); }

    tables.forEach(function (t) {
        var count = label(t);
        new MutationObserver(function () {   // rows added, removed or refilled by the page
            var now = label(t);
            if (now !== count) { count = now; decide(t); }
        }).observe(t, { childList: true, subtree: true });
    });
    all();
    var timer, w = window.innerWidth;
    window.addEventListener('resize', function () { if (window.innerWidth === w) return; w = window.innerWidth; clearTimeout(timer); timer = setTimeout(all, 150); });   // not for the phone's address bar
    document.addEventListener('shown.bs.tab', all);
    document.addEventListener('toggle', all, true);   // <details> opened
})();
