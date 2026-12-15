document.querySelector("#delete-booking").addEventListener("show.bs.modal", event => {
    const { url, summary, status } = event.relatedTarget.dataset;
    const form = event.currentTarget.querySelector("form");
    form.action = url;
    form.elements.expectedStatus.value = status;
    form.querySelector("#delete-summary").textContent = status + " · " + summary;
    form.querySelector("button[type=submit]").disabled = !url;
});
