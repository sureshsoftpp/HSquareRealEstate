/*
 * Plan Mapper (Admin): mark where each plot is on the uploaded layout plan.
 *  - Detect all boxes automatically (numbered 1,2,3… row by row, left to right)
 *  - Click a box to add it, draw a rectangle, or click the corners of a slanted plot (polygon)
 *  - Mark non-plot areas (Park, roads) as labelled zones
 *  - Select to renumber, move (drag / arrow keys), reshape (drag corner handles) or delete; Ctrl+Z undo
 * Shapes are kept in plan-image pixels and saved as fractions (0–1) of the image size.
 */
(function (root) {
    'use strict';
    var NS = 'http://www.w3.org/2000/svg';
    var COLORS = { 'Available': '#16a34a', 'Advance / Booked': '#f59e0b', 'In Progress': '#2563eb', 'Sold': '#dc2626', 'On Hold / Cancelled': '#6b7280', 'new': '#7c3aed' };

    function el(tag, attrs, parent) { var e = document.createElementNS(NS, tag); for (var k in attrs) e.setAttribute(k, attrs[k]); if (parent) parent.appendChild(e); return e; }
    function bbox(pts) { var b = { minX: Infinity, minY: Infinity, maxX: -Infinity, maxY: -Infinity }; pts.forEach(function (p) { b.minX = Math.min(b.minX, p[0]); b.minY = Math.min(b.minY, p[1]); b.maxX = Math.max(b.maxX, p[0]); b.maxY = Math.max(b.maxY, p[1]); }); return b; }
    function centroid(pts) { var a2 = 0, cx = 0, cy = 0; pts.forEach(function (p, i) { var q = pts[(i + 1) % pts.length], c = p[0] * q[1] - q[0] * p[1]; a2 += c; cx += (p[0] + q[0]) * c; cy += (p[1] + q[1]) * c; }); if (Math.abs(a2) < 1e-6) { var b = bbox(pts); return [(b.minX + b.maxX) / 2, (b.minY + b.maxY) / 2]; } return [cx / (3 * a2), cy / (3 * a2)]; }
    function inside(pt, pts) { var c = false; for (var i = 0, j = pts.length - 1; i < pts.length; j = i++) { if (((pts[i][1] > pt[1]) !== (pts[j][1] > pt[1])) && (pt[0] < (pts[j][0] - pts[i][0]) * (pt[1] - pts[i][1]) / (pts[j][1] - pts[i][1]) + pts[i][0])) c = !c; } return c; }
    function norm(l) { return String(l == null ? '' : l).trim().toLowerCase(); }

    root.PlanMapper = function (cfg) {
        var W = cfg.width, H = cfg.height, ui = cfg.ui, uid = 1;
        var plotsByLabel = {};
        cfg.plots.forEach(function (p) { plotsByLabel[norm(p.label)] = p; });

        // ---------- state
        var shapes = [];       // { id, kind: 'plot'|'zone', label, pts: [[x,y],…] }
        cfg.plots.forEach(function (p) { if (p.shape) try { shapes.push({ id: uid++, kind: 'plot', label: p.label, pts: JSON.parse(p.shape).map(function (q) { return [q[0] * W, q[1] * H]; }) }); } catch (e) { } });
        (cfg.zones || []).forEach(function (z) { shapes.push({ id: uid++, kind: 'zone', label: z.label || '', pts: z.points.map(function (q) { return [q[0] * W, q[1] * H]; }) }); });
        var tool = 'select', selected = null, dirty = false, undo = [], draft = null, drag = null, analysis = null, analysisKey = null;

        // ---------- svg
        var svg = el('svg', { 'class': 'plan-svg', viewBox: '0 0 ' + W + ' ' + H }, ui.stage);
        el('image', { href: cfg.imageUrl, x: 0, y: 0, width: W, height: H, preserveAspectRatio: 'none', 'class': 'map-bg' }, svg);
        var gZones = el('g', {}, svg), gPlots = el('g', {}, svg), gDraft = el('g', {}, svg), gHandles = el('g', {}, svg);
        var space = false;
        var zoom = root.PlanZoom(svg, W, H, {
            maxZoom: 30,
            canPan: function (e) { return tool === 'pan' || space || (tool === 'select' && e.button === 0 && !e.target.closest('.map-shape,.map-zone,.map-handle')); },
            onChange: function () { drawHandles(); }
        });

        // ---------- helpers
        function snapshot() { undo.push(JSON.stringify(shapes)); if (undo.length > 100) undo.shift(); }
        function changed() { dirty = true; render(); }
        function byId(id) { return shapes.find(function (s) { return s.id === id; }); }
        function plotShapes() { return shapes.filter(function (s) { return s.kind === 'plot'; }); }
        function labelUsed(l, exceptId) { var n = norm(l); return plotShapes().some(function (s) { return s.id !== exceptId && norm(s.label) === n; }); }
        function nextFree(from) {
            var n = parseInt(from, 10); if (isNaN(n)) n = 1;
            while (labelUsed(String(n))) n++;
            return n;
        }
        function takeNumber() {
            var v = ui.next.value.trim(), label;
            if (/^\d+$/.test(v)) { var n = nextFree(v); label = String(n); ui.next.value = nextFree(n + 1); }
            else { label = v || String(nextFree(1)); if (labelUsed(label)) label = String(nextFree(1)); ui.next.value = nextFree(1); }
            return label;
        }
        function svgPt(e) { var p = zoom.toSvg(e.clientX, e.clientY); return [p.x, p.y]; }
        function pxTol() { return 1 / (zoom.scale() || 1); }   // one screen pixel in plan pixels

        // ---------- render
        function render() {
            gZones.innerHTML = ''; gPlots.innerHTML = '';
            var counts = {};
            var sizes = plotShapes().map(function (s) { var b = bbox(s.pts); return Math.min(b.maxX - b.minX, b.maxY - b.minY); }).sort(function (a, b) { return a - b; });
            var capFs = sizes.length ? sizes[Math.floor(sizes.length / 2)] * 0.42 * 1.6 : 40;
            plotShapes().forEach(function (s) { var n = norm(s.label); counts[n] = (counts[n] || 0) + 1; });
            shapes.forEach(function (s) {
                var g = el('g', { 'class': (s.kind === 'zone' ? 'map-zone' : 'map-shape') + (selected === s.id ? ' selected' : '') + (s.kind === 'plot' && counts[norm(s.label)] > 1 ? ' dup' : ''), 'data-id': s.id }, s.kind === 'zone' ? gZones : gPlots);
                var rec = plotsByLabel[norm(s.label)], color = s.kind === 'plot' ? COLORS[rec ? rec.group : 'new'] : null;
                var poly = el('polygon', { points: s.pts.map(function (p) { return p.join(','); }).join(' ') }, g);
                if (color) { poly.setAttribute('fill', color); poly.setAttribute('stroke', color); }
                var b = bbox(s.pts), c = centroid(s.pts), size = Math.min(b.maxX - b.minX, b.maxY - b.minY);
                var fs = s.kind === 'zone' ? Math.max(8, Math.min(40, size * 0.18)) : Math.max(5, Math.min(capFs, size * 0.42, (b.maxX - b.minX) * 1.5 / Math.max(1, String(s.label).length)));
                var t = el('text', { x: c[0], y: c[1], 'font-size': fs, 'stroke-width': fs / 5 }, g); t.textContent = s.label;
            });
            drawHandles(); updatePanel(); updateStats();
        }
        function drawHandles() {
            gHandles.innerHTML = '';
            var s = selected && byId(selected); if (!s) return;
            var r = 5 * pxTol();
            s.pts.forEach(function (p, i) { el('circle', { cx: p[0], cy: p[1], r: r, 'class': 'map-handle', 'data-vertex': i }, gHandles); });
        }
        function drawDraft() {
            gDraft.innerHTML = '';
            if (!draft) return;
            if (draft.type === 'rect' && draft.b) {
                var b = draft.b; el('rect', { x: Math.min(b[0], b[2]), y: Math.min(b[1], b[3]), width: Math.abs(b[2] - b[0]), height: Math.abs(b[3] - b[1]), 'class': 'map-draft' }, gDraft);
            } else if (draft.type === 'poly' && draft.pts.length) {
                var pts = draft.pts.concat(draft.hover ? [draft.hover] : []);
                el('polyline', { points: pts.map(function (p) { return p.join(','); }).join(' '), 'class': 'map-draft', fill: 'none' }, gDraft);
                draft.pts.forEach(function (p) { el('circle', { cx: p[0], cy: p[1], r: 4 * pxTol(), 'class': 'map-handle' }, gDraft); });
            }
        }
        function updateStats() {
            var ps = plotShapes(), marked = {};
            ps.forEach(function (s) { marked[norm(s.label)] = true; });
            var created = ps.filter(function (s) { return !plotsByLabel[norm(s.label)]; }).length;
            var unmarked = cfg.plots.filter(function (p) { return !marked[norm(p.label)]; });
            var dups = ps.length - Object.keys(marked).length;
            ui.stats.innerHTML = '<strong>' + ps.length + '</strong> plots marked · ' + (shapes.length - ps.length) + ' areas' +
                (created ? '<br><span class="text-primary">' + created + ' new plot record(s) will be created on save</span>' : '') +
                (dups ? '<br><span class="text-danger">' + dups + ' duplicate number(s) – shown with a red dashed border</span>' : '');
            ui.unmarked.innerHTML = unmarked.length ? '<div class="small text-muted mb-1">Plot records not on the plan (' + unmarked.length + '):</div>' +
                unmarked.slice(0, 300).map(function (p) { return '<span class="chip" data-label="' + String(p.label).replace(/"/g, '&quot;') + '">' + String(p.label).replace(/</g, '&lt;') + '</span>'; }).join('') : '';
            ui.save.classList.toggle('btn-warning', dirty); ui.save.classList.toggle('btn-success', !dirty);
            ui.save.innerHTML = dirty ? '<i class="bi bi-save"></i> Save changes' : '<i class="bi bi-check2"></i> Saved';
        }
        function updatePanel() {
            var s = selected && byId(selected);
            ui.selBox.classList.toggle('d-none', !s);
            if (!s) return;
            ui.selKind.textContent = s.kind === 'zone' ? 'Area (not for sale)' : 'Plot';
            ui.selLabelText.textContent = s.kind === 'zone' ? 'Area name' : 'Plot number';
            if (document.activeElement !== ui.selLabel) ui.selLabel.value = s.label;
            var rec = s.kind === 'plot' ? plotsByLabel[norm(s.label)] : null;
            ui.selInfo.innerHTML = s.kind === 'zone' ? 'Shown as a grey labelled area. Not clickable on the dashboard.' :
                rec ? 'Linked to plot record <strong>' + String(rec.label).replace(/</g, '&lt;') + '</strong> – ' + rec.status : '<span class="text-primary">New plot record will be created on save.</span>';
            ui.toggleKind.textContent = s.kind === 'zone' ? 'Make it a plot' : 'Make it an area (Park / road)';
        }

        // ---------- tools
        function setTool(t) {
            tool = t; draft = null; drawDraft();
            ui.root.dataset.tool = t;
            ui.tools.forEach(function (b) { b.classList.toggle('active', b.dataset.tool === t); });
            ui.hint.innerHTML = {
                select: 'Click a mark to select it. Drag to move it, drag its white corner dots to reshape. Drag the empty plan to move around.',
                pan: 'Drag to move around the plan. Scroll to zoom.',
                wand: 'Click inside a plot box: its outline is found automatically and numbered with the next number.',
                rect: 'Drag a rectangle over a plot.',
                poly: 'Click each corner of the plot, then double-click (or press Enter) to finish. Esc cancels, Backspace removes the last corner.',
                zone: 'Click inside an area (e.g. the park) or drag a rectangle, then type its name. Areas are shown in grey and are not for sale.'
            }[t];
        }

        function ensureAnalysis(cb) {
            var key = ui.sens.value;
            if (analysis && analysisKey === key) return cb(analysis);
            busy('Reading the plan…');
            var img = new Image();
            img.onload = function () {
                setTimeout(function () {
                    try {
                        var k = Math.min(1, 3200 / Math.max(W, H)), cw = Math.round(W * k), ch = Math.round(H * k);
                        var cv = document.createElement('canvas'); cv.width = cw; cv.height = ch;
                        var ctx = cv.getContext('2d', { willReadFrequently: true }); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, cw, ch); ctx.drawImage(img, 0, 0, cw, ch);
                        var a = root.PlanDetect.analyse(ctx.getImageData(0, 0, cw, ch).data, cw, ch, { threshold: +key });
                        analysis = { k: k, a: a }; analysisKey = key;
                        busy(null); cb(analysis);
                    } catch (e) { busy(null); alert('Could not analyse the plan: ' + e.message); }
                }, 30);
            };
            img.onerror = function () { busy(null); alert('Could not load the plan image.'); };
            img.src = cfg.imageUrl;
        }
        function scaled(shape, k) { return shape.points.map(function (p) { return [p[0] / k, p[1] / k]; }); }
        function busy(msg) { ui.busy.style.display = msg ? 'flex' : 'none'; ui.busy.textContent = msg || ''; }

        function addShape(kind, pts, label) {
            snapshot();
            var s = { id: uid++, kind: kind, label: label, pts: pts };
            shapes.push(s); selected = s.id; changed();
            return s;
        }
        function shapeAt(pt) {
            for (var i = shapes.length - 1; i >= 0; i--) if (shapes[i].kind === 'plot' && inside(pt, shapes[i].pts)) return shapes[i];
            for (i = shapes.length - 1; i >= 0; i--) if (inside(pt, shapes[i].pts)) return shapes[i];
            return null;
        }
        function wandAt(pt, kind) {
            var hit = shapeAt(pt);
            if (hit) { selected = hit.id; render(); return; }
            ensureAnalysis(function (an) {
                var r = an.a.regionAt(pt[0] * an.k, pt[1] * an.k);
                if (!r) { flash('No closed box found here. Draw it with the Rectangle or Polygon tool.'); return; }
                if (kind === 'zone') { var name = prompt('Name of this area (e.g. PARK, 12.0M ROAD):', 'PARK'); if (name === null) return; addShape('zone', scaled(r, an.k), name.trim()); }
                else addShape('plot', scaled(r, an.k), takeNumber());
            });
        }
        function flash(msg) { ui.toast.textContent = msg; ui.toast.classList.remove('d-none'); clearTimeout(flash.t); flash.t = setTimeout(function () { ui.toast.classList.add('d-none'); }, 4000); }

        // ---------- pointer handling
        svg.addEventListener('pointerdown', function (e) {
            if (e.button !== 0 || space || tool === 'pan' || zoom.pinching) return;
            var pt = svgPt(e), target = e.target;
            if (tool === 'select') {
                var h = target.closest('.map-handle');
                if (h && h.dataset.vertex != null) { snapshot(); drag = { type: 'vertex', id: selected, i: +h.dataset.vertex, moved: false }; svg.setPointerCapture(e.pointerId); return; }
                var g = target.closest('.map-shape,.map-zone');
                if (g) { selected = +g.dataset.id; snapshot(); drag = { type: 'move', id: selected, last: pt, moved: false }; svg.setPointerCapture(e.pointerId); render(); return; }
                if (selected) { selected = null; render(); }
                return;
            }
            if (tool === 'rect' || tool === 'zone') { draft = { type: 'rect', b: [pt[0], pt[1], pt[0], pt[1]], start: [e.clientX, e.clientY] }; svg.setPointerCapture(e.pointerId); drawDraft(); return; }
        });
        svg.addEventListener('pointermove', function (e) {
            var pt = svgPt(e);
            if (drag) {
                var s = byId(drag.id); if (!s) return;
                if (drag.type === 'vertex') { s.pts[drag.i] = pt; }
                else { var dx = pt[0] - drag.last[0], dy = pt[1] - drag.last[1]; s.pts = s.pts.map(function (p) { return [p[0] + dx, p[1] + dy]; }); drag.last = pt; }
                drag.moved = true; render(); return;
            }
            if (draft && draft.type === 'rect' && draft.start) { draft.b[2] = pt[0]; draft.b[3] = pt[1]; drawDraft(); }
            if (draft && draft.type === 'poly') { draft.hover = pt; drawDraft(); }
        });
        svg.addEventListener('pointerup', function (e) {
            if (drag) { if (drag.moved) { dirty = true; render(); } else undo.pop(); drag = null; return; }
            if (draft && draft.type === 'rect' && draft.start) {
                var b = draft.b, movedPx = Math.abs(e.clientX - draft.start[0]) + Math.abs(e.clientY - draft.start[1]);
                draft = null; drawDraft();
                if (movedPx < 5) { if (tool === 'zone') wandAt(svgPt(e), 'zone'); return; }
                var x1 = Math.min(b[0], b[2]), x2 = Math.max(b[0], b[2]), y1 = Math.min(b[1], b[3]), y2 = Math.max(b[1], b[3]);
                if (x2 - x1 < 3 || y2 - y1 < 3) return;
                var pts = [[x1, y1], [x2, y1], [x2, y2], [x1, y2]];
                if (tool === 'zone') { var name = prompt('Name of this area (e.g. PARK, 12.0M ROAD):', ''); if (name === null) return; addShape('zone', pts, name.trim()); }
                else addShape('plot', pts, takeNumber());
            }
        });
        svg.addEventListener('click', function (e) {
            if (zoom.moved || space) return;
            var pt = svgPt(e);
            if (tool === 'wand') wandAt(pt, 'plot');
            else if (tool === 'poly') {
                if (!draft) draft = { type: 'poly', pts: [] };
                draft.pts.push(pt); drawDraft();
            }
        });
        svg.addEventListener('dblclick', function (e) { if (tool === 'poly') { e.preventDefault(); finishPoly(); } });
        function finishPoly() {
            if (!draft || draft.type !== 'poly') return;
            var pts = draft.pts.filter(function (p, i, a) { return i === 0 || Math.hypot(p[0] - a[i - 1][0], p[1] - a[i - 1][1]) > 2 * pxTol(); });
            draft = null; drawDraft();
            if (pts.length < 3) { flash('A plot needs at least 3 corners.'); return; }
            addShape('plot', pts, takeNumber());
        }

        // ---------- keyboard
        document.addEventListener('keydown', function (e) {
            var typing = /INPUT|TEXTAREA|SELECT/.test(document.activeElement.tagName);
            if (e.key === ' ' && !typing) { space = true; e.preventDefault(); return; }
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z' && !typing) { e.preventDefault(); doUndo(); return; }
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); save(); return; }
            if (typing) return;
            if (e.key === 'Escape') { if (draft) { draft = null; drawDraft(); } else if (selected) { selected = null; render(); } return; }
            if (e.key === 'Enter' && tool === 'poly') { finishPoly(); return; }
            if (e.key === 'Backspace' && draft && draft.type === 'poly') { e.preventDefault(); draft.pts.pop(); drawDraft(); return; }
            if ((e.key === 'Delete' || e.key === 'Backspace') && selected) { e.preventDefault(); removeSelected(); return; }
            var arrows = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
            if (arrows[e.key] && selected) {
                e.preventDefault(); snapshot();
                var d = arrows[e.key], step = (e.shiftKey ? 10 : 1) * pxTol(), s = byId(selected);
                s.pts = s.pts.map(function (p) { return [p[0] + d[0] * step, p[1] + d[1] * step]; }); changed(); return;
            }
            var keys = { v: 'select', h: 'pan', w: 'wand', r: 'rect', p: 'poly', z: 'zone' };
            if (keys[e.key.toLowerCase()] && !e.ctrlKey && !e.metaKey && !e.altKey) setTool(keys[e.key.toLowerCase()]);
        });
        document.addEventListener('keyup', function (e) { if (e.key === ' ') space = false; });

        function doUndo() { if (!undo.length) return; shapes = JSON.parse(undo.pop()); if (selected && !byId(selected)) selected = null; changed(); }
        function removeSelected() { if (!selected) return; snapshot(); shapes = shapes.filter(function (s) { return s.id !== selected; }); selected = null; changed(); }

        // ---------- panel actions
        ui.tools.forEach(function (b) { b.addEventListener('click', function () { setTool(b.dataset.tool); }); });
        ui.selLabel.addEventListener('change', function () {
            var s = selected && byId(selected); if (!s) return;
            var v = ui.selLabel.value.trim();
            if (s.kind === 'plot' && !v) { ui.selLabel.value = s.label; return; }
            if (s.kind === 'plot' && labelUsed(v, s.id) && !confirm('Plot ' + v + ' is already marked elsewhere. Use the number anyway? (You will need to fix the other one before saving.)')) { ui.selLabel.value = s.label; return; }
            snapshot(); s.label = v; changed();
        });
        ui.selLabel.addEventListener('keydown', function (e) { if (e.key === 'Enter') { e.preventDefault(); ui.selLabel.blur(); } });
        ui.del.addEventListener('click', removeSelected);
        ui.toggleKind.addEventListener('click', function () {
            var s = selected && byId(selected); if (!s) return; snapshot();
            if (s.kind === 'plot') { s.kind = 'zone'; s.label = prompt('Area name:', 'PARK') || ''; } else { s.kind = 'plot'; s.label = takeNumber(); }
            changed();
        });
        ui.undo.addEventListener('click', doUndo);
        ui.unmarked.addEventListener('click', function (e) { var c = e.target.closest('.chip'); if (!c) return; ui.next.value = c.dataset.label; setTool('wand'); flash('Next mark will be plot ' + c.dataset.label + '. Click its box on the plan.'); });
        ui.zoomBtns.forEach(function (b) { b.addEventListener('click', function () { ({ 'in': zoom.zoomIn, out: zoom.zoomOut, reset: zoom.reset })[b.dataset.zoom](); }); });
        ui.sens.addEventListener('input', function () { ui.sensVal.textContent = ui.sens.value; });

        ui.detect.addEventListener('click', function () {
            var replace = ui.detectReplace.checked, startNo = parseInt(ui.detectStart.value, 10) || 1;
            if (replace && plotShapes().length && !confirm('Replace all ' + plotShapes().length + ' plot marks with the detected boxes? (Areas such as the park are kept.)')) return;
            ensureAnalysis(function (an) {
                var found = an.a.detectAll().map(function (r) { return scaled(r, an.k); });
                snapshot();
                if (replace) shapes = shapes.filter(function (s) { return s.kind !== 'plot'; });
                // skip boxes that are already marked (centre inside an existing mark)
                var existing = shapes.slice();
                var fresh = found.filter(function (pts) { var c = centroid(pts); return !existing.some(function (s) { return inside(c, s.pts); }); });
                var n = startNo;
                fresh.forEach(function (pts) { while (labelUsed(String(n))) n++; shapes.push({ id: uid++, kind: 'plot', label: String(n), pts: pts }); n++; });
                ui.next.value = nextFree(n);
                selected = null; changed();
                flash(fresh.length ? 'Detected ' + fresh.length + ' plot boxes, numbered ' + startNo + '–' + (n - 1) + ' (rows top to bottom, left to right). Check them, delete anything that is not a plot (e.g. the area table), then Save.' : 'No new boxes found. Try a different sensitivity, or mark plots by clicking them.');
            });
        });
        ui.renumber.addEventListener('click', function () {
            var ps = plotShapes(); if (!ps.length) return;
            var start = prompt('Renumber all ' + ps.length + ' plots row by row (top to bottom, left to right), starting from:', '1');
            if (start === null) return; var n = parseInt(start, 10); if (isNaN(n)) return;
            snapshot();
            var items = ps.map(function (s) { var b = bbox(s.pts), c = centroid(s.pts); return { s: s, cx: c[0], cy: c[1], box: b }; });
            root.PlanDetect.orderShapes(items).forEach(function (it) { it.s.label = String(n++); });
            ui.next.value = n; changed();
            flash('Plots renumbered ' + start + '–' + (n - 1) + '. Numbers link to plot records when you save.');
        });

        function save() {
            var ps = plotShapes(), seen = {}, dup = null;
            ps.forEach(function (s) { var n = norm(s.label); if (seen[n]) dup = s.label; seen[n] = true; });
            if (dup) { flash('Plot number ' + dup + ' is marked more than once. Fix the red dashed marks before saving.'); return; }
            if (ps.some(function (s) { return !String(s.label).trim(); })) { flash('Every plot mark needs a number.'); return; }
            var payload = {
                shapes: ps.map(function (s) { return { label: String(s.label).trim(), points: s.pts.map(function (p) { return [p[0] / W, p[1] / H]; }) }; }),
                zones: shapes.filter(function (s) { return s.kind === 'zone'; }).map(function (s) { return { label: s.label, points: s.pts.map(function (p) { return [p[0] / W, p[1] / H]; }) }; })
            };
            ui.save.disabled = true; ui.save.innerHTML = 'Saving…';
            fetch(cfg.saveUrl, { method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': cfg.token }, body: JSON.stringify(payload) })
                .then(function (r) { return r.json().catch(function () { return {}; }).then(function (b) { if (!r.ok || !b.ok) throw new Error(b.error || ('Save failed (' + r.status + ')')); return b; }); })
                .then(function (b) {
                    ps.forEach(function (s) { if (!plotsByLabel[norm(s.label)]) { var rec = { label: s.label, status: 'Available', group: 'Available' }; plotsByLabel[norm(s.label)] = rec; cfg.plots.push(rec); } });
                    dirty = false; render();
                    flash('Saved: ' + b.mapped + ' plots marked' + (b.created ? ', ' + b.created + ' new plot records created (Plot Master – fill in area, facing and rate)' : '') + ', ' + b.zones + ' areas.');
                })
                .catch(function (err) { flash(err.message); })
                .then(function () { ui.save.disabled = false; updateStats(); });
        }
        ui.save.addEventListener('click', save);
        window.addEventListener('beforeunload', function (e) { if (dirty) { e.preventDefault(); e.returnValue = ''; } });

        setTool(shapes.length ? 'select' : 'wand');
        ui.next.value = nextFree(1);
        render();
    };
})(this);
