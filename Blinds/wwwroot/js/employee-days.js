// Keep each employee's selection independent. Only individual days are submitted.
for (const group of document.querySelectorAll("[data-weekdays]")) {
    const all = group.querySelector("[data-all]");
    const days = [...group.querySelectorAll('input[name="days"]')];
    all.parentElement.hidden = false;

    function sync() {
        const count = days.filter(day => day.checked).length;
        all.checked = count === days.length;
        all.indeterminate = count > 0 && !all.checked;
        days[0].setCustomValidity(count ? "" : "Select at least one day.");
    }

    group.addEventListener("change", event => {
        if (event.target === all) {
            for (const day of days) day.checked = all.checked;
        }
        sync();
    });
    window.addEventListener("pageshow", sync);
    sync();
}
