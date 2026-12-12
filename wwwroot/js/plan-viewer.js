/*
 * Layout plan viewer: draws the uploaded plan with every mapped plot coloured by status,
 * hover popup with plot / customer details, click for a details panel, filter, search,
 * zoom / pan / pinch, PNG download and print.
 */
(function (root) {
    'use strict';
    var NS = 'http://www.w3.org/2000/svg';
    var DEFAULT_GROUPS = {
        'Available': { color: '#16a34a', text: 'Available' },
        'Advance / Booked': { color: '#f59e0b', text: 'Advance / Booked' },
        'In Progress': { color: '#2563eb', text: 'In Progress' },
        'Sold': { color: '#dc2626', text: 'Sold' },
        'On Hold / Cancelled': { color: '#6b7280', text: 'On Hold' }
    };
    var money = new Intl.NumberFormat('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    var num = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 });

    function esc(s) { return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); }
    function rs(v) { return v == null ? '-' : '₹ ' + money.format(v); }
    function el(tag, attrs, parent) { var e = document.createElementNS(NS, tag); for (var k in attrs) e.setAttribute(k, attrs[k]); if (parent) parent.appendChild(e); return e; }
    function fmtDate(d) { if (!d) return '-'; var x = new Date(d); return isNaN(x) ? d : x.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' }); }

    function geometry(pts, W, H) {
        var abs = pts.map(function (p) { return [p[0] * W, p[1] * H]; });
        var box = { minX: Infinity, minY: Infinity, maxX: -Infinity, maxY: -Infinity }, cx = 0, cy = 0, a2 = 0;
        abs.forEach(function (p, i) {
            box.minX = Math.min(box.minX, p[0]); box.maxX = Math.max(box.maxX, p[0]);
            box.minY = Math.min(box.minY, p[1]); box.maxY = Math.max(box.maxY, p[1]);
            var q = abs[(i + 1) % abs.length], c = p[0] * q[1] - q[0] * p[1];
            a2 += c; cx += (p[0] + q[0]) * c; cy += (p[1] + q[1]) * c;
        });
        var centre = Math.abs(a2) > 1e-6 ? [cx / (3 * a2), cy / (3 * a2)] : [(box.minX + box.maxX) / 2, (box.minY + box.maxY) / 2];
        return { abs: abs, box: box, cx: centre[0], cy: centre[1] };
    }

    // Optional in data (used by the public website): groups, tipHtml(plot), detailsHtml(plot), ctrlWheel.
    root.PlanViewer = function (host, data) {
        var GROUPS = data.groups || DEFAULT_GROUPS;
        function groupOf(p) { return GROUPS[p.group] || DEFAULT_GROUPS['On Hold / Cancelled']; }
        var W = data.width, H = data.height, base = data.baseUrl || '/';
        var plots = data.plots.filter(function (p) { return p.shape; });
        plots.forEach(function (p) { try { p.geo = geometry(JSON.parse(p.shape), W, H); } catch (e) { p.geo = null; } });
        plots = plots.filter(function (p) { return p.geo; });
        var zones = (data.zones || []).map(function (z) { return { label: z.label, geo: geometry(z.points, W, H) }; });

        host.classList.add('plan-viewer');
        var stage = document.createElement('div'); stage.className = 'plan-stage'; host.appendChild(stage);
        var svg = el('svg', { 'class': 'plan-svg', viewBox: '0 0 ' + W + ' ' + H, role: 'img', 'aria-label': 'Layout plan' }, stage);
        el('image', { href: data.imageUrl, x: 0, y: 0, width: W, height: H, preserveAspectRatio: 'none' }, svg);
        var gZones = el('g', { 'class': 'plan-zones' }, svg), gPlots = el('g', { 'class': 'plan-plots' }, svg);

        zones.forEach(function (z) {
            el('polygon', { points: z.geo.abs.map(function (p) { return p.join(','); }).join(' '), 'class': 'plan-zone', fill: '#94a3b8', 'fill-opacity': 0.25, stroke: '#64748b', 'stroke-dasharray': '4 3', 'vector-effect': 'non-scaling-stroke' }, gZones);
            if (z.label) {
                var fs = Math.max(8, Math.min(40, Math.min(z.geo.box.maxX - z.geo.box.minX, z.geo.box.maxY - z.geo.box.minY) * 0.18));
                var t = el('text', { x: z.geo.cx, y: z.geo.cy, 'class': 'plan-zone-label', 'font-size': fs, 'text-anchor': 'middle', 'dominant-baseline': 'central', 'font-weight': 700, fill: '#334155', stroke: '#fff', 'stroke-width': fs / 5, 'paint-order': 'stroke' }, gZones); t.textContent = z.label;
            }
        });
        var sizes = plots.map(function (p) { return Math.min(p.geo.box.maxX - p.geo.box.minX, p.geo.box.maxY - p.geo.box.minY); }).sort(function (a, b) { return a - b; });
        var capFs = sizes.length ? sizes[Math.floor(sizes.length / 2)] * 0.42 * 1.6 : 40;
        plots.forEach(function (p) {
            var g = el('g', { 'class': 'plan-plot', 'data-id': p.id, tabindex: 0 }, gPlots);
            var c = groupOf(p).color;
            el('polygon', { points: p.geo.abs.map(function (q) { return q.join(','); }).join(' '), fill: c, stroke: c, 'fill-opacity': 0.5, 'stroke-width': 1.5, 'vector-effect': 'non-scaling-stroke' }, g);
            var size = Math.min(p.geo.box.maxX - p.geo.box.minX, p.geo.box.maxY - p.geo.box.minY);
            var fs = Math.max(5, Math.min(capFs, size * 0.42, (p.geo.box.maxX - p.geo.box.minX) * 1.5 / Math.max(1, String(p.label).length)));
            p.fs = fs;
            var t = el('text', { x: p.geo.cx, y: p.geo.cy, 'font-size': fs, 'text-anchor': 'middle', 'dominant-baseline': 'central', 'font-weight': 700, fill: '#111', stroke: '#fff', 'stroke-width': fs / 5, 'paint-order': 'stroke' }, g); t.textContent = p.label;
            p.node = g;
        });

        // toolbar
        var bar = document.createElement('div'); bar.className = 'plan-toolbar no-print';
        bar.innerHTML = '<button type="button" class="btn btn-light btn-sm" data-act="in" title="Zoom in"><i class="bi bi-zoom-in"></i></button>' +
            '<button type="button" class="btn btn-light btn-sm" data-act="out" title="Zoom out"><i class="bi bi-zoom-out"></i></button>' +
            '<button type="button" class="btn btn-light btn-sm" data-act="reset" title="Fit to screen"><i class="bi bi-arrows-fullscreen"></i></button>';
        stage.appendChild(bar);
        var tip = document.createElement('div'); tip.className = 'plan-tip'; stage.appendChild(tip);   // inside the stage so it also shows in full screen

        var zoom = root.PlanZoom(svg, W, H, { ctrlWheel: data.ctrlWheel });
        bar.addEventListener('click', function (e) {
            var b = e.target.closest('button'); if (!b) return;
            ({ 'in': zoom.zoomIn, out: zoom.zoomOut, reset: zoom.reset })[b.dataset.act]();
        });

        function find(node) { var g = node && node.closest ? node.closest('.plan-plot') : null; if (!g) return null; var id = +g.dataset.id; return plots.find(function (p) { return p.id === id; }); }

        function tipHtml(p) {
            if (data.tipHtml) return data.tipHtml(p);
            var g = groupOf(p), h = '<div class="d-flex justify-content-between gap-3 align-items-center mb-1"><strong class="fs-6">Plot ' + esc(p.label) + '</strong>' +
                '<span class="badge" style="background:' + g.color + '">' + esc(p.status) + '</span></div>' +
                (p.plotName ? '<div class="small">' + esc(p.plotName) + '</div>' : '') +
                '<div class="small text-muted">' + (p.cent ? num.format(p.cent) + ' cent · ' : '') + num.format(p.areaSqFt) + ' sq.ft' + (p.facing ? ' · ' + esc(p.facing) + ' facing' : '') + (p.ratePerCent ? ' · ₹' + money.format(p.ratePerCent) + '/cent' : '') + '</div>';
            if (p.refPrice) h += '<div class="small">Reference price: <strong>' + rs(p.refPrice) + '</strong></div>';
            if (p.customerName) {
                h += '<hr class="my-1"><div><i class="bi bi-person"></i> <strong>' + esc(p.customerName) + '</strong></div>';
                if (p.mobile) h += '<div class="small"><i class="bi bi-telephone"></i> ' + esc(p.mobile) + '</div>';
                h += '<div class="small"><i class="bi bi-person-badge"></i> ' + esc(p.brokerName) + '</div>';
                if (p.salePrice != null) h += '<div class="small mt-1">Sale ' + rs(p.salePrice) + '<br>Collected ' + rs(p.collected) + ' · Balance <strong>' + rs(p.balance) + '</strong></div>';
            } else if (data.isBroker && p.group !== 'Available') {
                h += '<div class="small text-muted mt-1">Booked by another customer</div>';
            }
            return h;
        }
        function placeTip(e) {
            var x = e.clientX + 16, y = e.clientY + 16, r = tip.getBoundingClientRect();
            if (x + r.width > window.innerWidth - 8) x = e.clientX - r.width - 16;
            if (y + r.height > window.innerHeight - 8) y = e.clientY - r.height - 16;
            tip.style.left = Math.max(8, x) + 'px'; tip.style.top = Math.max(8, y) + 'px';
        }
        svg.addEventListener('pointermove', function (e) {
            if (e.pointerType !== 'mouse') return;
            var p = find(e.target);
            if (!p || svg.classList.contains('panning')) { tip.style.display = 'none'; return; }
            if (tip.dataset.id != p.id) { tip.innerHTML = tipHtml(p); tip.dataset.id = p.id; }
            tip.style.display = 'block'; placeTip(e);
        });
        svg.addEventListener('pointerleave', function () { tip.style.display = 'none'; });
        svg.addEventListener('click', function (e) {
            if (zoom.moved) return;                                        // it was a drag / pinch
            var p = find(e.target); if (!p) return;
            tip.style.display = 'none';
            if (data.onSelect) data.onSelect(p, detailsHtml(p));
        });
        svg.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter') return; var p = find(e.target); if (p && data.onSelect) data.onSelect(p, detailsHtml(p));
        });

        function row(k, v) { return '<tr><th class="text-muted fw-normal">' + k + '</th><td>' + v + '</td></tr>'; }
        function detailsHtml(p) {
            if (data.detailsHtml) return data.detailsHtml(p);
            var g = groupOf(p), h = '<div class="d-flex align-items-center gap-2 mb-3"><span class="plan-swatch" style="background:' + g.color + '"></span>' +
                '<h5 class="mb-0">Plot ' + esc(p.label) + '</h5><span class="badge ms-auto" style="background:' + g.color + '">' + esc(p.status) + '</span></div>' +
                '<table class="table table-sm mb-3"><tbody>' +
                row('Plot ID', esc(p.plotCode)) + (p.plotName ? row('Plot name', esc(p.plotName)) : '') + (p.block ? row('Block', esc(p.block)) : '') + (p.plotType ? row('Type', esc(p.plotType)) : '') +
                row('Cent', p.cent ? num.format(p.cent) : '-') + row('Area', num.format(p.areaSqFt) + ' sq.ft') + row('Facing', esc(p.facing || '-')) +
                (p.ratePerCent ? row('Guide rate / cent', rs(p.ratePerCent)) + row('Reference price', rs(p.refPrice)) : '') + '</tbody></table>';
            if (p.customerName) {
                var pct = p.salePrice ? Math.min(100, Math.round(p.collected * 100 / p.salePrice)) : 0;
                h += '<h6 class="text-uppercase small text-muted">Customer</h6><table class="table table-sm mb-2"><tbody>' +
                    row('Name', '<strong>' + esc(p.customerName) + '</strong>') +
                    row('Mobile', p.mobile ? '<a href="tel:' + esc(p.mobile) + '">' + esc(p.mobile) + '</a>' : '-') +
                    row('Agent', esc(p.brokerName)) + row('Sale date', fmtDate(p.saleDate)) + row('Sale price', rs(p.salePrice)) +
                    row('Collected', rs(p.collected)) + row('Balance', '<strong>' + rs(p.balance) + '</strong>') + '</tbody></table>';
                if (p.salePrice) h += '<div class="progress mb-3" style="height:8px" title="' + pct + '% collected"><div class="progress-bar bg-success" style="width:' + pct + '%"></div></div>';
            } else if (data.isBroker && p.group !== 'Available') {
                h += '<div class="alert alert-secondary py-2 small">This plot is booked by another customer.</div>';
            }
            if (data.canManage) {
                var a = function (href, icon, text, cls) { return '<a class="btn btn-sm ' + (cls || 'btn-outline-primary') + '" href="' + base + href + '"><i class="bi bi-' + icon + '"></i> ' + text + '</a>'; };
                h += '<div class="d-grid gap-2">';
                if (!p.customerId && (p.group === 'Available' || p.group === 'Advance / Booked')) {
                    h += a('CustomerPlotMappings/Create?plotId=' + p.id, 'house-check', 'Allot this plot to a customer', 'btn-success');
                    h += a('Customers/Create', 'person-plus', 'Add a new customer');
                }
                if (p.customerId) {
                    h += a('CustomerTransactions/Create?customerId=' + p.customerId + '&plotId=' + p.id, 'cash-coin', 'Record receipt', 'btn-success');
                    if (p.mappingId) h += a('CustomerPlotMappings/Edit/' + p.mappingId, 'house-check', 'Open plot mapping');
                    h += a('Customers/Details/' + p.customerId, 'person', 'Open customer');
                }
                h += a('Plots/Edit/' + p.id, 'pencil', 'Edit plot details', 'btn-outline-secondary') + '</div>';
            }
            return h;
        }

        // filter / search
        var state = { group: 'all', q: '' };
        function refresh() {
            var q = state.q.trim().toLowerCase(), hits = [];
            plots.forEach(function (p) {
                var okGroup = state.group === 'all' || p.group === state.group;
                var hay = (p.label + ' ' + p.plotCode + ' ' + (p.customerName || '') + ' ' + (p.mobile || '') + ' ' + (p.brokerName || '')).toLowerCase();
                var okQ = !q || hay.indexOf(q) >= 0;
                p.node.classList.toggle('dim', !(okGroup && okQ));
                p.node.classList.toggle('hit', !!q && okGroup && okQ);
                if (q && okGroup && okQ) hits.push(p);
            });
            return hits;
        }

        var api = {
            setFilter: function (g) { state.group = g || 'all'; refresh(); },
            setSearch: function (q, focus) {
                state.q = q || ''; var hits = refresh();
                if (focus && hits.length) {
                    var b = { minX: Infinity, minY: Infinity, maxX: -Infinity, maxY: -Infinity };
                    hits.forEach(function (p) { b.minX = Math.min(b.minX, p.geo.box.minX); b.minY = Math.min(b.minY, p.geo.box.minY); b.maxX = Math.max(b.maxX, p.geo.box.maxX); b.maxY = Math.max(b.maxY, p.geo.box.maxY); });
                    zoom.focus(b, hits.length === 1 ? 6 : 1.4);
                }
                return hits.length;
            },
            reset: zoom.reset,
            counts: function () { var c = {}; data.plots.forEach(function (p) { c[p.group] = (c[p.group] || 0) + 1; }); return c; },

            /** Availability chart as PNG: plan + coloured plots + title + legend with counts. */
            download: function (fileName) {
                var img = new Image();
                img.onload = function () {
                    var k = Math.min(1, 4000 / Math.max(W, H)), cw = Math.round(W * k), ch = Math.round(H * k);
                    var head = Math.round(Math.max(70, cw * 0.06)), foot = Math.round(Math.max(60, cw * 0.05));
                    var cv = document.createElement('canvas'); cv.width = cw; cv.height = ch + head + foot;
                    var x = cv.getContext('2d');
                    x.fillStyle = '#fff'; x.fillRect(0, 0, cv.width, cv.height);
                    x.fillStyle = '#0f4c81'; x.fillRect(0, 0, cw, head);
                    x.fillStyle = '#fff'; x.font = 'bold ' + Math.round(head * 0.38) + 'px Segoe UI, Arial'; x.textBaseline = 'middle';
                    x.fillText((data.companyName ? data.companyName + ' – ' : '') + data.layoutName, head * 0.3, head * 0.42);
                    x.font = Math.round(head * 0.22) + 'px Segoe UI, Arial';
                    x.fillText('Plot availability as on ' + new Date().toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' }), head * 0.3, head * 0.8);
                    x.drawImage(img, 0, head, cw, ch);
                    plots.forEach(function (p) {
                        var c = groupOf(p).color;
                        x.beginPath(); p.geo.abs.forEach(function (q, i) { var px = q[0] * k, py = q[1] * k + head; i ? x.lineTo(px, py) : x.moveTo(px, py); }); x.closePath();
                        x.globalAlpha = 0.55; x.fillStyle = c; x.fill(); x.globalAlpha = 1; x.lineWidth = Math.max(1, 1.5 * k); x.strokeStyle = c; x.stroke();
                        var size = Math.min(p.geo.box.maxX - p.geo.box.minX, p.geo.box.maxY - p.geo.box.minY) * k;
                        var fs = Math.max(6, p.fs * k);
                        x.font = 'bold ' + fs + 'px Segoe UI, Arial'; x.textAlign = 'center'; x.lineWidth = Math.max(2, fs / 5); x.strokeStyle = '#fff';
                        x.strokeText(p.label, p.geo.cx * k, p.geo.cy * k + head); x.fillStyle = '#111'; x.fillText(p.label, p.geo.cx * k, p.geo.cy * k + head);
                    });
                    x.textAlign = 'left';
                    var counts = api.counts(), lx = head * 0.3, ly = head + ch + foot / 2, fs2 = Math.round(foot * 0.32);
                    x.font = fs2 + 'px Segoe UI, Arial';
                    Object.keys(GROUPS).forEach(function (gk) {
                        var label = GROUPS[gk].text + ': ' + (counts[gk] || 0);
                        x.fillStyle = GROUPS[gk].color; x.fillRect(lx, ly - fs2 * 0.5, fs2, fs2);
                        x.fillStyle = '#222'; x.fillText(label, lx + fs2 * 1.4, ly); lx += fs2 * 2.2 + x.measureText(label).width + fs2;
                    });
                    cv.toBlob(function (blob) {
                        var a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = fileName || 'layout-plan.png';
                        document.body.appendChild(a); a.click(); setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 1000);
                    }, 'image/png');
                };
                img.onerror = function () { alert('Could not load the plan image.'); };
                img.src = data.imageUrl;
            },
            /** Opens a clean print page (logo, title, coloured plan, legend) – use the browser's "Save as PDF" to share it. */
            print: function () {
                var w = window.open('', '_blank');
                if (!w) { alert('Please allow pop-ups for this site to print the plan.'); return; }
                var clone = svg.cloneNode(true);
                clone.setAttribute('viewBox', '0 0 ' + W + ' ' + H);
                clone.removeAttribute('class');
                clone.querySelectorAll('.dim,.hit').forEach(function (n) { n.classList.remove('dim', 'hit'); });
                var img = clone.querySelector('image'); img.setAttribute('href', new URL(data.imageUrl, location.href).href);
                var counts = api.counts(), legend = Object.keys(GROUPS).map(function (gk) {
                    return '<span><i style="background:' + GROUPS[gk].color + '"></i>' + esc(GROUPS[gk].text) + ': <b>' + (counts[gk] || 0) + '</b></span>';
                }).join('');
                var today = new Date().toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
                var logo = data.logoUrl ? '<img src="' + esc(new URL(data.logoUrl, location.href).href) + '" alt="">' : '';
                w.document.open();
                w.document.write('<!DOCTYPE html><html><head><meta charset="utf-8"><title>' + esc(data.layoutName) + ' – Plot availability</title><style>' +
                    '@page{size:A4 portrait;margin:10mm}body{font-family:Segoe UI,Arial,sans-serif;margin:0;color:#222}' +
                    'header{display:flex;align-items:center;gap:12px;border-bottom:3px solid #0f4c81;padding-bottom:8px;margin-bottom:8px}header img{height:54px}' +
                    'h1{font-size:20px;margin:0;color:#0a3559}h2{font-size:14px;margin:2px 0 0;font-weight:normal;color:#555}' +
                    'svg{width:100%;height:auto;max-height:235mm;display:block}' +
                    '.legend{display:flex;flex-wrap:wrap;gap:16px;margin-top:8px;font-size:13px}.legend i{display:inline-block;width:12px;height:12px;border-radius:3px;margin-right:5px;vertical-align:-1px}' +
                    '@media print{-webkit-print-color-adjust:exact;print-color-adjust:exact}*{-webkit-print-color-adjust:exact;print-color-adjust:exact}</style></head><body>' +
                    '<header>' + logo + '<div><h1>' + esc(data.companyName || '') + '</h1><h2>' + esc(data.layoutName) + ' – Plot availability as on ' + today + '</h2></div></header>' +
                    clone.outerHTML + '<div class="legend">' + legend + '</div></body></html>');
                w.document.close();
                var imgs = Array.from(w.document.images).concat(Array.from(w.document.querySelectorAll('svg image')));
                var pending = 0, fire = function () { if (--pending <= 0) setTimeout(function () { w.focus(); w.print(); }, 200); };
                imgs.forEach(function (i) {
                    if (i.tagName.toLowerCase() === 'img' && i.complete) return;
                    pending++; i.addEventListener('load', fire); i.addEventListener('error', fire);
                });
                if (pending === 0) { pending = 1; fire(); }
                setTimeout(function () { if (pending > 0) { pending = 0; w.focus(); w.print(); } }, 4000);
            }
        };
        return api;
    };
    root.PlanViewer.groups = DEFAULT_GROUPS;
})(this);
