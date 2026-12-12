/* Public layout page: status filter for the map and the plot list, and the details panel of a plot. */
(function (root) {
    'use strict';
    var GROUPS = {
        'Available': { color: '#16a34a', text: 'Available' },
        'Booked': { color: '#d97706', text: 'Booked' },
        'Sold': { color: '#dc2626', text: 'Sold' },
        'Not available': { color: '#6b7280', text: 'Not available' }
    };
    var num = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 3 });
    function esc(s) { return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) { return '&#' + c.charCodeAt(0) + ';'; }); }
    function price(p) { return p.price ? '₹ ' + num.format(p.price) : 'Price on request'; }
    function badge(p) { return '<span class="badge" style="background:' + GROUPS[p.group].color + '">' + esc(p.group) + '</span>'; }

    root.PublicPlan = function (data) {
        var viewer = null, panel = null;

        function rows(p) {
            var r = [];
            if (p.name) r.push(['Plot name', p.name]);
            if (p.block) r.push(['Block', p.block]);
            if (p.type) r.push(['Type', p.type]);
            if (p.dimensions) r.push(['Dimensions', p.dimensions]);
            if (p.areaSqFt) r.push(['Area', num.format(p.areaSqFt) + ' sq.ft']);
            if (p.cent) r.push(['Cent', num.format(p.cent)]);
            if (p.facing) r.push(['Facing', p.facing]);
            if (p.roadWidthFt) r.push(['Road width', num.format(p.roadWidthFt) + ' ft']);
            if (p.group === 'Available') r.push(['Price', price(p)]);
            return r;
        }
        data.groups = GROUPS;
        data.ctrlWheel = true;       // the page itself keeps scrolling over the map
        data.tipHtml = function (p) {
            return '<div class="d-flex justify-content-between gap-3"><strong>Plot ' + esc(p.label) + '</strong>' + badge(p) + '</div>' +
                rows(p).map(function (r) { return '<div class="small">' + esc(r[0]) + ': <strong>' + esc(r[1]) + '</strong></div>'; }).join('');
        };
        data.detailsHtml = function (p) {
            var h = '<div class="d-flex align-items-center justify-content-between mb-3"><span class="fs-4 fw-bold">Plot ' + esc(p.label) + '</span>' + badge(p) + '</div><div class="text-muted mb-2">' + esc(data.layoutName) + '</div>' +
                '<table class="table"><tbody>' + rows(p).map(function (r) { return '<tr><th class="fw-normal text-muted">' + esc(r[0]) + '</th><td>' + esc(r[1]) + '</td></tr>'; }).join('') + '</tbody></table>';
            if (p.group !== 'Available') return h + '<p>This plot is ' + (p.group === 'Not available' ? 'not available' : 'already ' + esc(p.group.toLowerCase())) + '. Please choose a green plot on the map.</p>';
            h += '<div class="d-grid gap-2"><a class="btn btn-brand" href="' + esc(data.enquiryUrl) + '?plot=' + p.id + '">Enquire about this plot</a>';
            if (data.whatsApp) h += '<a class="btn btn-wa" target="_blank" rel="noopener" href="' + esc(data.whatsApp) + '?text=' + encodeURIComponent('Hello ' + data.companyName + ', I am interested in plot ' + p.label + ' in ' + data.layoutName + '.') + '"><i class="bi bi-whatsapp"></i> Ask on WhatsApp</a>';
            return h + '</div>';
        };
        data.onSelect = function (p, html) {
            document.getElementById('plotPanelBody').innerHTML = html;
            panel = panel || new bootstrap.Offcanvas(document.getElementById('plotPanel'));
            panel.show();
        };

        var host = document.getElementById('planHost');
        if (host) viewer = root.PlanViewer(host, data);
        var tabs = document.querySelectorAll('.status-tabs button'), list = document.querySelectorAll('#plotList tbody tr');
        tabs.forEach(function (b) {
            b.addEventListener('click', function () {
                var g = b.dataset.group;
                tabs.forEach(function (x) { x.classList.toggle('active', x === b); x.setAttribute('aria-pressed', x === b); });
                list.forEach(function (tr) { tr.hidden = g !== 'all' && tr.dataset.group !== g; });
                if (viewer) viewer.setFilter(g);
            });
        });
    };
})(this);
