// PDF of the .print-doc on the page: download, or share (phone / Windows share menu). Used by the receipt and the customer statement.
// The PDF is a picture of the page, so names in Tamil and the rupee sign always print correctly.
(function () {
    var WIDTH = 760, MM = 190, PAGE_MM = 277, PAGE = WIDTH * PAGE_MM / MM;      // A4 with a 10 mm margin; PAGE = page height in css pixels
    var actions = document.getElementById('printActions'), name = actions.dataset.file, title = actions.dataset.title;
    var error = document.getElementById('pdfError'), share = document.getElementById('pdfShare'), doc = document.querySelector('.print-doc');

    // Where each page ends: never through a table row or a kept block, and never right below a heading.
    function pageEnds(total, blocks) {
        var ends = [], start = 0;
        while (total - start > PAGE + 1) {
            var end = start + PAGE, moved = true;
            while (moved) {
                moved = false;
                blocks.forEach(function (b) { if (b.top < end - 0.5 && b.bottom > end + 0.5 && b.top > start + 1 && b.bottom - b.top < PAGE) { end = b.top; moved = true; } });
            }
            ends.push(end); start = end;
        }
        ends.push(total);
        return ends;
    }

    async function make() {
        if (!window.html2canvas || !window.jspdf) throw new Error('library');
        var blocks = [], total = 0;
        // A phone cannot make a picture of more than about 16 million pixels, so a long document gets a smaller scale.
        var scale = Math.max(1, Math.min(2.5, Math.sqrt(16e6 / (WIDTH * Math.max(doc.scrollHeight, 1)))));
        var canvas = await html2canvas(doc, {
            scale: scale, backgroundColor: '#ffffff', useCORS: true, windowWidth: 1200,      // the same page from a phone
            onclone: function (d, r) {
                r.style.width = WIDTH + 'px'; r.style.maxWidth = 'none'; r.style.border = '0';
                var top = r.getBoundingClientRect().top; total = r.getBoundingClientRect().height;
                r.querySelectorAll('tr, [data-keep], h2').forEach(function (e) {
                    var b = e.getBoundingClientRect();
                    blocks.push({ top: b.top - top, bottom: b.bottom - top + (e.tagName === 'H2' ? 90 : 0) });
                });
            }
        });
        var ratio = canvas.height / total, ends = pageEnds(total, blocks), start = 0;
        var pdf = new jspdf.jsPDF({ unit: 'mm', format: 'a4', compress: true });
        ends.forEach(function (end, i) {
            var part = document.createElement('canvas'), y = Math.round(start * ratio);
            part.width = canvas.width; part.height = Math.max(1, Math.round(end * ratio) - y);
            var g = part.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, part.width, part.height); g.drawImage(canvas, 0, -y);
            if (i) pdf.addPage();
            pdf.addImage(part.toDataURL('image/jpeg', 0.92), 'JPEG', 10, 10, MM, part.height * MM / part.width);
            if (ends.length > 1) { pdf.setFontSize(8); pdf.setTextColor(90); pdf.text('Page ' + (i + 1) + ' of ' + ends.length, 200, 292, { align: 'right' }); }
            start = end;
        });
        pdf.setProperties({ title: title });
        return new File([pdf.output('blob')], name, { type: 'application/pdf' });
    }

    // Made once, right away: a phone allows sharing only immediately after the tap.
    var ready = null;
    function file() { if (!ready) { ready = make(); ready.catch(function () { ready = null; }); } return ready; }
    function failed() { error.textContent = 'Could not make the PDF. Check the internet connection and reload, or use Print and choose "Save as PDF".'; }

    document.getElementById('pdfSave').addEventListener('click', async function () {
        error.textContent = '';
        try {
            var f = await file(), a = document.createElement('a'), url = URL.createObjectURL(f);
            a.href = url; a.download = name; document.body.appendChild(a); a.click(); a.remove();
            setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
        } catch (e) { failed(); }
    });
    share.addEventListener('click', async function () {
        error.textContent = '';
        try { var f = await file(); } catch (e) { return failed(); }
        try { await navigator.share({ files: [f], title: title }); }
        catch (e) { if (e.name !== 'AbortError') error.textContent = 'Sharing did not open. Use Download PDF and attach the file in WhatsApp.'; }
    });
    window.addEventListener('load', function () {
        file().then(function (f) { if (navigator.canShare && navigator.canShare({ files: [f] })) share.hidden = false; }).catch(function () { });
    });
})();
