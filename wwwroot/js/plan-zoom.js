/*
 * Zoom & pan for an <svg> whose user units are plan-image pixels (viewBox 0 0 W H).
 * Mouse wheel zooms at the cursor, drag pans, two-finger pinch zooms on phones/tablets.
 * opts.canPan(evt) decides whether a one-finger / left-button drag should pan (mapper tools need the drag themselves).
 */
(function (root) {
    'use strict';
    root.PlanZoom = function (svg, W, H, opts) {
        opts = opts || {};
        var maxZoom = opts.maxZoom || 16, vb = { x: 0, y: 0, w: W, h: H };
        var pointers = new Map(), pan = null, pinch = null, moved = false;

        function apply() {
            svg.setAttribute('viewBox', vb.x + ' ' + vb.y + ' ' + vb.w + ' ' + vb.h);
            if (opts.onChange) opts.onChange(api.scale());
        }
        function toSvg(clientX, clientY) {
            var pt = svg.createSVGPoint(); pt.x = clientX; pt.y = clientY;
            return pt.matrixTransform(svg.getScreenCTM().inverse());
        }
        function zoomAt(factor, cx, cy) {
            var nw = Math.min(W * 1.5, Math.max(W / maxZoom, vb.w / factor)), nh = nw * H / W;
            vb.x = cx - (cx - vb.x) * (nw / vb.w);
            vb.y = cy - (cy - vb.y) * (nh / vb.h);
            vb.w = nw; vb.h = nh;
            apply();
        }
        function zoomCenter(factor) { zoomAt(factor, vb.x + vb.w / 2, vb.y + vb.h / 2); }

        svg.addEventListener('wheel', function (e) {
            if (opts.ctrlWheel && !e.ctrlKey && !e.metaKey) return;      // let the page scroll
            e.preventDefault();
            var p = toSvg(e.clientX, e.clientY);
            zoomAt(Math.exp(-e.deltaY * (e.deltaMode === 1 ? 0.05 : 0.0015)), p.x, p.y);
        }, { passive: false });

        svg.addEventListener('pointerdown', function (e) {
            pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
            if (pointers.size === 1) moved = false;
            if (pointers.size === 2) {                                   // start pinch
                pan = null;
                var a = Array.from(pointers.values());
                pinch = { dist: Math.hypot(a[0].x - a[1].x, a[0].y - a[1].y), mid: { x: (a[0].x + a[1].x) / 2, y: (a[0].y + a[1].y) / 2 } };
                return;
            }
            if (e.button === 1 || (opts.canPan ? opts.canPan(e) : e.button === 0)) {
                pan = { x: e.clientX, y: e.clientY, vx: vb.x, vy: vb.y, k: svg.getScreenCTM().a, id: e.pointerId, started: false };
                if (e.button === 1) e.preventDefault();
            }
        });
        svg.addEventListener('pointermove', function (e) {
            if (!pointers.has(e.pointerId)) return;
            var prev = pointers.get(e.pointerId);
            pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
            if (pinch && pointers.size === 2) {
                var a = Array.from(pointers.values());
                var dist = Math.hypot(a[0].x - a[1].x, a[0].y - a[1].y), mid = { x: (a[0].x + a[1].x) / 2, y: (a[0].y + a[1].y) / 2 };
                var p = toSvg(mid.x, mid.y);
                if (pinch.dist > 0) zoomAt(dist / pinch.dist, p.x, p.y);
                var k = svg.getScreenCTM().a;
                vb.x -= (mid.x - pinch.mid.x) / k; vb.y -= (mid.y - pinch.mid.y) / k; apply();
                pinch = { dist: dist, mid: mid }; moved = true;
                return;
            }
            if (pan) {
                var dx = e.clientX - pan.x, dy = e.clientY - pan.y;
                if (!pan.started && Math.abs(dx) + Math.abs(dy) <= 4) return;          // a click, not a drag: keep the click on its target
                if (!pan.started) { pan.started = true; moved = true; try { svg.setPointerCapture(pan.id); } catch (err) { } svg.classList.add('panning'); }
                vb.x = pan.vx - dx / pan.k; vb.y = pan.vy - dy / pan.k; apply();
            } else if (prev && Math.abs(e.clientX - prev.x) + Math.abs(e.clientY - prev.y) > 0) { /* tool drag */ }
        });
        function end(e) {
            pointers.delete(e.pointerId);
            if (pointers.size < 2) pinch = null;
            if (pointers.size === 0 && pan) { pan = null; svg.classList.remove('panning'); }
        }
        svg.addEventListener('pointerup', end);
        svg.addEventListener('pointercancel', end);

        var api = {
            toSvg: toSvg,
            scale: function () { var m = svg.getScreenCTM(); return m ? m.a : 1; },   // screen px per plan px
            zoomIn: function () { zoomCenter(1.4); },
            zoomOut: function () { zoomCenter(1 / 1.4); },
            reset: function () { vb = { x: 0, y: 0, w: W, h: H }; apply(); },
            focus: function (box, pad) {                                   // box = {minX,minY,maxX,maxY} in plan px
                pad = pad || 3;
                var w = Math.max((box.maxX - box.minX) * pad, W / maxZoom), h = w * H / W;
                var needH = (box.maxY - box.minY) * pad;
                if (h < needH) { h = needH; w = h * W / H; }
                vb = { x: (box.minX + box.maxX) / 2 - w / 2, y: (box.minY + box.maxY) / 2 - h / 2, w: w, h: h }; apply();
            },
            get moved() { return moved; },
            get pinching() { return !!pinch; }
        };
        apply();
        return api;
    };
})(this);
