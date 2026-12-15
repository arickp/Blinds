(() => {
    const wait = document.querySelector("#quote-wait");
    const retry = document.querySelector("#quote-retry");
    // The link remains available if JavaScript is disabled or the script fails to load.
    retry.hidden = true;
    const deadline = Date.now() + 120000;
    let failures = 0;

    async function check() {
        const controller = new AbortController();
        const timeout = setTimeout(() => controller.abort(), 8000);
        try {
            const response = await fetch(wait.dataset.readyUrl, {
                cache: "no-store", signal: controller.signal
            });
            if (!response.ok) throw new Error("Status unavailable");
            const ready = await response.json();
            if (ready === true) {
                window.location.replace(retry.href);
                return;
            }
            failures = 0;
        } catch {
            failures++;
        } finally {
            clearTimeout(timeout);
        }

        if (Date.now() >= deadline || failures >= 3) {
            document.querySelector("#quote-working").hidden = true;
            document.querySelector("#quote-delayed").hidden = false;
            retry.hidden = false;
            return;
        }
        // Schedule after completion so slow responses never overlap.
        setTimeout(check, 2000);
    }
    setTimeout(check, 2000);
})();
