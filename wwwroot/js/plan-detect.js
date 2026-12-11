/*
 * Plot box detection for layout plan images.
 * A plot on a layout drawing is a closed white area surrounded by dark lines, so:
 *   1. mark dark pixels (lines, text, the red boundary) and thicken them slightly to close small gaps,
 *   2. label every connected light area (scanline flood fill),
 *   3. keep the areas whose size looks like a plot, and turn each into a simplified outline polygon.
 * Works on raw RGBA pixels, so it runs in the browser (canvas) and in Node (tests).
 */
(function (root) {
    'use strict';

    // RGBA -> Uint8Array mask: 1 = line / ink, 0 = paper.
    function darkMask(rgba, w, h, threshold, dilate) {
        var n = w * h, mask = new Uint8Array(n), i, p;
        for (i = 0, p = 0; i < n; i++, p += 4) {
            var a = rgba[p + 3];
            if (a < 40) continue;                                   // transparent = paper
            var lum = 0.299 * rgba[p] + 0.587 * rgba[p + 1] + 0.114 * rgba[p + 2];
            var sat = Math.max(rgba[p], rgba[p + 1], rgba[p + 2]) - Math.min(rgba[p], rgba[p + 1], rgba[p + 2]);
            if (lum < threshold || sat > 110) mask[i] = 1;          // dark ink, or strongly coloured ink (red boundary)
        }
        for (var d = 0; d < (dilate || 0); d++) mask = grow(mask, w, h);
        return mask;
    }

    function grow(m, w, h) {
        var out = new Uint8Array(m.length);
        for (var y = 0; y < h; y++) {
            var row = y * w;
            for (var x = 0; x < w; x++) {
                var i = row + x;
                if (m[i] || (x > 0 && m[i - 1]) || (x < w - 1 && m[i + 1]) || (y > 0 && m[i - w]) || (y < h - 1 && m[i + w])) out[i] = 1;
            }
        }
        return out;
    }

    // Label 4-connected paper regions. Returns { labels: Int32Array, regions: [{id, area, minX, minY, maxX, maxY, rows:{y:[minX,maxX]}}] }
    function labelRegions(mask, w, h) {
        var labels = new Int32Array(w * h), regions = [null], stack = [], next = 1;
        for (var start = 0; start < labels.length; start++) {
            if (mask[start] || labels[start]) continue;
            var id = next++, r = { id: id, area: 0, minX: w, minY: h, maxX: 0, maxY: 0, rowMin: {}, rowMax: {}, touchesEdge: false };
            stack.push(start);
            labels[start] = id;
            while (stack.length) {
                var idx = stack.pop(), y = (idx / w) | 0, x = idx - y * w;
                // scan left and right along this row
                var lx = x, rx = x;
                while (lx > 0 && !mask[y * w + lx - 1] && !labels[y * w + lx - 1]) { lx--; labels[y * w + lx] = id; }
                while (rx < w - 1 && !mask[y * w + rx + 1] && !labels[y * w + rx + 1]) { rx++; labels[y * w + rx] = id; }
                r.area += rx - lx + 1;
                if (lx < r.minX) r.minX = lx; if (rx > r.maxX) r.maxX = rx;
                if (y < r.minY) r.minY = y; if (y > r.maxY) r.maxY = y;
                if (r.rowMin[y] === undefined || lx < r.rowMin[y]) r.rowMin[y] = lx;
                if (r.rowMax[y] === undefined || rx > r.rowMax[y]) r.rowMax[y] = rx;
                if (lx === 0 || rx === w - 1 || y === 0 || y === h - 1) r.touchesEdge = true;
                for (var dy = -1; dy <= 1; dy += 2) {
                    var ny = y + dy;
                    if (ny < 0 || ny >= h) continue;
                    var base = ny * w;
                    for (var sx = lx; sx <= rx; sx++) {
                        var j = base + sx;
                        if (!mask[j] && !labels[j]) { labels[j] = id; stack.push(j); }
                    }
                }
            }
            regions.push(r);
        }
        return { labels: labels, regions: regions };
    }

    // Convex hull (monotone chain) of the region's row extents, simplified.
    function regionPolygon(r, grow) {
        var pts = [];
        for (var key in r.rowMin) {
            var y = +key;
            pts.push([r.rowMin[key] - grow, y - grow], [r.rowMax[key] + 1 + grow, y - grow], [r.rowMin[key] - grow, y + 1 + grow], [r.rowMax[key] + 1 + grow, y + 1 + grow]);
        }
        return simplify(hull(pts), 1.5);
    }

    function hull(points) {
        points.sort(function (a, b) { return a[0] - b[0] || a[1] - b[1]; });
        function cross(o, a, b) { return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]); }
        var lower = [], upper = [], i;
        for (i = 0; i < points.length; i++) {
            while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], points[i]) <= 0) lower.pop();
            lower.push(points[i]);
        }
        for (i = points.length - 1; i >= 0; i--) {
            while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], points[i]) <= 0) upper.pop();
            upper.push(points[i]);
        }
        upper.pop(); lower.pop();
        return lower.concat(upper);
    }

    // Drop hull points that lie (almost) on the line between their neighbours.
    function simplify(poly, tol) {
        if (poly.length <= 4) return poly;
        var changed = true;
        while (changed && poly.length > 3) {
            changed = false;
            for (var i = 0; i < poly.length; i++) {
                var a = poly[(i - 1 + poly.length) % poly.length], b = poly[i], c = poly[(i + 1) % poly.length];
                var len = Math.hypot(c[0] - a[0], c[1] - a[1]) || 1;
                var dist = Math.abs((c[0] - a[0]) * (a[1] - b[1]) - (a[0] - b[0]) * (c[1] - a[1])) / len;
                if (dist < tol) { poly.splice(i, 1); changed = true; break; }
            }
        }
        return poly;
    }

    function isPlotLike(r, w, h, opt) {
        var total = w * h, bw = r.maxX - r.minX + 1, bh = r.maxY - r.minY + 1;
        if (r.touchesEdge) return false;
        if (r.area < total * opt.minAreaPct / 100 || r.area > total * opt.maxAreaPct / 100) return false;
        if (bw < 6 || bh < 6) return false;
        var aspect = Math.max(bw / bh, bh / bw);
        if (aspect > opt.maxAspect) return false;                    // long thin strips are roads
        if (r.area / (bw * bh) < opt.minFill) return false;          // ragged areas (text gaps, hatching)
        return true;
    }

    // Sort shapes top-to-bottom in rows, left-to-right inside a row.
    function orderShapes(shapes) {
        if (!shapes.length) return shapes;
        // A shape joins a row when its vertical extent overlaps the row's band by at least half of the smaller height.
        var sorted = shapes.slice().sort(function (a, b) { return a.cy - b.cy; }), rows = [];
        sorted.forEach(function (s) {
            var top = s.box.minY, bottom = s.box.maxY, best = null;
            rows.forEach(function (row) {
                var overlap = Math.min(bottom, row.bottom) - Math.max(top, row.top);
                if (overlap >= 0.5 * Math.min(bottom - top, row.bottom - row.top) && (!best || row.top > best.top)) best = row;
            });
            if (best) best.items.push(s);
            else rows.push({ top: top, bottom: bottom, items: [s] });
        });
        rows.sort(function (a, b) { return a.top - b.top; });
        var out = [];
        rows.forEach(function (row) { row.items.sort(function (a, b) { return a.cx - b.cx; }); out.push.apply(out, row.items); });
        return out;
    }

    function toShape(r, growPx) {
        return { points: regionPolygon(r, growPx), cx: (r.minX + r.maxX) / 2, cy: (r.minY + r.maxY) / 2, area: r.area,
                 box: { minX: r.minX, minY: r.minY, maxX: r.maxX, maxY: r.maxY } };
    }

    var defaults = { threshold: 170, dilate: 1, minAreaPct: 0.03, maxAreaPct: 1.5, maxAspect: 6, minFill: 0.55 };

    /** Analyse once; then detectAll() / regionAt() reuse the labelling. */
    function analyse(rgba, w, h, options) {
        var opt = {}, k;
        for (k in defaults) opt[k] = defaults[k];
        for (k in (options || {})) opt[k] = options[k];
        var mask = darkMask(rgba, w, h, opt.threshold, opt.dilate);
        var res = labelRegions(mask, w, h);
        return {
            width: w, height: h, options: opt,
            detectAll: function () {
                var shapes = [];
                for (var i = 1; i < res.regions.length; i++)
                    if (isPlotLike(res.regions[i], w, h, opt)) shapes.push(toShape(res.regions[i], opt.dilate));
                return orderShapes(shapes);
            },
            regionAt: function (x, y) {
                x = Math.round(x); y = Math.round(y);
                if (x < 0 || y < 0 || x >= w || y >= h) return null;
                var id = res.labels[y * w + x];
                if (!id) return null;
                var r = res.regions[id];
                if (r.touchesEdge || r.area > w * h * 0.25) return null;   // outside the drawing / a road network
                return toShape(r, opt.dilate);
            }
        };
    }

    var api = { analyse: analyse, orderShapes: orderShapes, defaults: defaults };
    if (typeof module !== 'undefined' && module.exports) module.exports = api; else root.PlanDetect = api;
})(this);
