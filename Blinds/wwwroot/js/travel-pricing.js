// Illustrative only. The scheduler calculates the actual charge from route meters.
(() => {
    const panel = document.querySelector("#travel-pricing");
    const output = document.querySelector("#travel-example");
    const example = document.querySelector("#example-miles");
    const fields = panel.form.elements;
    const number = field => field.value.trim() ? Number(field.value.replace(",", ".")) : NaN;
    const money = (amount, digits = 2) => amount.toLocaleString("en-US", {
        style: "currency", currency: "USD", maximumFractionDigits: digits
    });
    const table = output.querySelector("table");
    const error = output.querySelector("#travel-error");
    const status = output.querySelector("#travel-status");
    const show = (name, value) => output.querySelector(`[data-value="${name}"]`).textContent = value;
    function refresh() {
        const enabled = fields.TravelEnabled.checked;
        const message = enabled
            ? "Travel billing enabled. The example includes fuel and both markups."
            : "Travel billing disabled. Customers won’t be charged for travel.";
        status.textContent = message + " Save settings above to apply changes.";
        const price = number(fields.FuelPriceUsd);
        const efficiency = number(fields.FuelEfficiency);
        const flat = number(fields.TravelFlatUsd);
        const percent = number(fields.TravelMarkupPercent);
        const miles = number(example);
        if (![price, efficiency, flat, percent, miles].every(x => Number.isFinite(x) && x >= 0) ||
            !price || !efficiency) {
            table.hidden = true;
            error.hidden = false;
            error.textContent = "Enter a positive fuel price and efficiency. Markups and example miles must be zero or greater.";
            return;
        }
        const perLiter = fields.FuelPerLiter.value === "true" ? price : price / 3.785411784;
        const cost = perLiter * (fields.LitersPer100Km.value === "true"
            ? efficiency * 1.609344 / 100 : 3.785411784 / efficiency);
        // Round the final charge once. Assign any fractional-cent difference to the
        // percentage line so the displayed breakdown adds up to the quoted total.
        const fuel = cost * miles;
        const cents = amount => Math.round((amount + Number.EPSILON * amount) * 100);
        const total = cents(flat + fuel * (1 + percent / 100));
        const markup = total - cents(fuel);
        show("distance", miles.toLocaleString("en-US") + (miles === 1 ? " mile" : " miles"));
        show("perMile", "(" + money(cost, 4) + "/mile)");
        show("fuel", money(cents(fuel) / 100));
        show("flat", money(flat));
        show("percent", "(" + percent + "%)");
        show("extra", money((markup - cents(flat)) / 100));
        show("markup", money(markup / 100));
        show("example", money(total / 100));
        show("customer", money(enabled ? total / 100 : 0));
        output.querySelector("#travel-if-enabled").hidden = enabled;
        error.hidden = true;
        table.hidden = false;
    }
    example.addEventListener("input", refresh);
    panel.addEventListener("input", refresh);
    refresh();
})();
