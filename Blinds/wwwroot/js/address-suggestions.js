(() => {
    "use strict";
    const { browserKey, fallback, counter, token: csrf } = document.currentScript.dataset;
    if (!browserKey) return;

    // A single lazy load per page. Neither existing saved values nor empty fields trigger a request.
    let library;
    function places() {
        if (window.google?.maps?.importLibrary) return window.google.maps.importLibrary("places");
        return library ??= new Promise((resolve, reject) => {
            const script = document.createElement("script");
            const params = new URLSearchParams({
                key: browserKey, loading: "async", libraries: "places", v: "weekly",
                callback: "blindsPlacesReady", language: document.documentElement.lang || "en"
            });
            script.src = "https://maps.googleapis.com/maps/api/js?" + params;
            script.async = true;
            const timeout = setTimeout(reject, 12000);
            window.blindsPlacesReady = () => {
                clearTimeout(timeout);
                resolve(window.google.maps.importLibrary("places"));
            };
            script.onerror = () => { clearTimeout(timeout); reject(); };
            document.head.append(script);
        });
    }

    for (const field of document.querySelectorAll("[data-address-suggestions]")) {
        const wrapper = document.createElement("div");
        wrapper.className = "position-relative";
        field.before(wrapper);
        wrapper.append(field);
        const panel = document.createElement("div");
        panel.className = "address-popover bg-body border rounded shadow";
        panel.hidden = true;
        const list = document.createElement("div");
        list.id = field.id + "-suggestions";
        list.setAttribute("role", "listbox");
        list.setAttribute("aria-labelledby", field.id + "-label");
        const label = field.labels?.[0];
        if (label) label.id = field.id + "-label";
        const credit = document.createElement("div");
        credit.className = "address-credit";
        credit.textContent = "Google Maps";
        credit.translate = false;
        panel.append(list, credit);
        const status = document.createElement("small");
        status.className = "text-body-secondary";
        status.setAttribute("role", "status");
        wrapper.append(panel, status);
        field.autocomplete = "off";
        field.setAttribute("role", "combobox");
        field.setAttribute("aria-autocomplete", "list");
        field.setAttribute("aria-controls", list.id);
        field.setAttribute("aria-expanded", "false");

        let timer, version = 0, active = -1, failed = false;
        function close() {
            ++version;
            clearTimeout(timer);
            panel.hidden = true;
            field.setAttribute("aria-expanded", "false");
            field.removeAttribute("aria-activedescendant");
            active = -1;
            list.replaceChildren();
        }
        function select(text) {
            close();
            field.value = text;
            field.focus();
            field.dispatchEvent(new Event("change", { bubbles: true }));
        }
        function show(texts) {
            for (const text of texts) {
                const option = document.createElement("div");
                option.id = list.id + "-" + list.children.length;
                option.setAttribute("role", "option");
                option.setAttribute("aria-selected", "false");
                option.textContent = text;
                option.addEventListener("mousedown", e => e.preventDefault());
                option.addEventListener("click", () => select(text));
                list.append(option);
            }
            panel.hidden = false;
            field.setAttribute("aria-expanded", "true");
        }

        field.addEventListener("input", event => {
            close();
            const input = field.value.trim();
            if (failed || input.length < 4 || event.isComposing) return;
            const token = version;
            timer = setTimeout(async () => {
                try {
                    const { AutocompleteSuggestion } = await places();
                    if (token !== version) return;
                    // Request address predictions only. No map, geocoding or Place Details calls.
                    // Best effort only. Never send typed text, credentials or results to the counter.
                    if (counter && csrf) {
                        fetch(counter, { method: "POST", mode: "same-origin", keepalive: true,
                            headers: { RequestVerificationToken: csrf } }).catch(() => {});
                    }
                    const { suggestions } = await AutocompleteSuggestion.fetchAutocompleteSuggestions({
                        input, includedPrimaryTypes: ["street_address", "premise", "subpremise", "route"]
                    });
                    if (token !== version || field.matches(":disabled")) return;
                    const texts = suggestions.map(s => s.placePrediction?.text?.toString())
                        .filter(t => t && (field.maxLength < 0 || t.length <= field.maxLength));
                    if (texts.length) show(texts);
                } catch {
                    if (token !== version) return;
                    close();
                    failed = true;
                    field.autocomplete = "street-address";
                    status.textContent = fallback;
                }
            }, 350);
        });
        field.addEventListener("blur", close);
        field.addEventListener("keydown", event => {
            if (event.isComposing) return;
            if (event.key === "Escape") { close(); return; }
            if (panel.hidden) return;
            const items = list.children;
            if (event.key === "Enter" && active >= 0) {
                event.preventDefault();
                select(items[active].textContent);
            } else if (event.key === "ArrowDown" || event.key === "ArrowUp") {
                event.preventDefault();
                if (active >= 0) items[active].setAttribute("aria-selected", "false");
                active = event.key === "ArrowDown" ? (active + 1) % items.length :
                    (active <= 0 ? items.length - 1 : active - 1);
                items[active].setAttribute("aria-selected", "true");
                field.setAttribute("aria-activedescendant", items[active].id);
                items[active].scrollIntoView({ block: "nearest" });
            }
        });
    }
})();
