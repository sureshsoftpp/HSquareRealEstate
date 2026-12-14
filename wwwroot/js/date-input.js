// Every date box shows dd-MMM-yyyy (14-Dec-2026), also when it is empty. Without this the browser uses the date format of the computer.
// The box is still the browser's own: value, limits, calendar and what is sent to the server (yyyy-MM-dd) do not change. Look: .date-box in site.css.
(function () {
    if (CSS.supports('-moz-appearance', 'none')) return;      // Firefox cannot show text in a date box; it keeps its own format
    var months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    var native = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value'), mouse = matchMedia('(pointer: fine)').matches;

    function show(box) {
        var d = native.get.call(box).split('-');
        box.dataset.date = d.length === 3 ? d[2] + '-' + months[d[1] - 1] + '-' + d[0] : 'dd-MMM-yyyy';
        box.classList.toggle('date-empty', d.length !== 3);
    }
    function start(box) {
        if (box.classList.contains('date-box')) return;
        box.classList.add('date-box');
        // Scripts on the pages set the value too, and that gives no event.
        Object.defineProperty(box, 'value', { configurable: true, get: function () { return native.get.call(box); }, set: function (v) { native.set.call(box, v); show(box); } });
        box.addEventListener('input', function () { show(box); });
        box.addEventListener('change', function () { show(box); });
        // While a date is typed the browser's own text is shown, because it marks the part that is being typed.
        box.addEventListener('keydown', function (e) { if (!box.readOnly && !e.ctrlKey && !e.altKey && /^([0-9a-z]|Arrow.*|Backspace|Delete)$/i.test(e.key)) box.classList.add('date-typing'); });
        box.addEventListener('blur', function () { box.classList.remove('date-typing'); show(box); });
        // A click anywhere in the box opens the calendar, not only a click on its icon.
        box.addEventListener('click', function (e) {
            if (!mouse || box.readOnly || box.disabled || !box.showPicker || box.classList.contains('date-typing') || e.offsetX > box.clientWidth - 40) return;
            try { box.showPicker(); } catch (x) { }
        });
        show(box);
    }
    function find(root) { root.querySelectorAll('input[type=date]').forEach(start); }

    find(document);
    // Rows that are added later (payment plan).
    new MutationObserver(function (list) {
        list.forEach(function (m) { m.addedNodes.forEach(function (n) { if (n.nodeType === 1) { if (n.matches('input[type=date]')) start(n); find(n); } }); });
    }).observe(document.body, { childList: true, subtree: true });
    function all() { document.querySelectorAll('.date-box').forEach(show); }
    window.addEventListener('pageshow', all);                                  // the browser's Back button fills the boxes again
    document.addEventListener('reset', function () { setTimeout(all); });
})();
