const quoteRows = document.querySelector("#quote-blinds");
const quoteForm = $("#quote-form");
const addBlind = document.querySelector("#add-quote-blind");
const removeBlind = document.querySelector("#remove-quote-blind");
const maxBlinds = Number(quoteRows.dataset.maxBlinds);

// Hide the previous estimate when the form no longer describes that PDF.
quoteForm.on("input change", () => document.querySelector("#preview-result")?.remove());
function refreshQuoteForm() {
    const minutes = document.querySelector("#installation-minutes");
    if (minutes)
        minutes.value = quoteRows.children.length * Number(minutes.dataset.minutesPerBlind);
    addBlind.disabled = quoteRows.children.length >= maxBlinds;
    removeBlind.disabled = quoteRows.children.length <= 1;

    quoteForm.data("validator")?.destroy();
    quoteForm.removeData("unobtrusiveValidation");
    $.validator.unobtrusive.parse(quoteForm);
}

addBlind.addEventListener("click", () => {
    const index = quoteRows.children.length;
    const row = quoteRows.firstElementChild.cloneNode(true);
    row.querySelector("legend").textContent = `${quoteRows.dataset.blindLabel} ${index + 1}`;

    for (const input of row.querySelectorAll("input, select")) {
        input.name = input.name.replace("Blinds[0]", `Blinds[${index}]`);
        input.id = input.id.replace("Blinds_0__", `Blinds_${index}__`);
        if (input.type === "checkbox") input.checked = false;
        else input.value = "";
        input.classList.remove("input-validation-error");
        input.removeAttribute("aria-describedby");
        input.removeAttribute("aria-invalid");
    }

    for (const label of row.querySelectorAll("label")) {
        label.htmlFor = label.htmlFor.replace("Blinds_0__", `Blinds_${index}__`);
    }

    for (const error of row.querySelectorAll("[data-valmsg-for]")) {
        error.dataset.valmsgFor = error.dataset.valmsgFor.replace("Blinds[0]", `Blinds[${index}]`);
        error.textContent = "";
        error.classList.replace("field-validation-error", "field-validation-valid");
    }

    document.querySelector("#preview-result")?.remove();
    quoteRows.append(row);
    refreshQuoteForm();
    row.querySelector("input").focus();
});

removeBlind.addEventListener("click", () => {
    document.querySelector("#preview-result")?.remove();
    quoteRows.lastElementChild.remove();
    refreshQuoteForm();
    addBlind.focus();
});

refreshQuoteForm();

const includeInstallation = document.querySelector("#IncludeInstallation");
const installationFields = document.querySelector("#installation-fields");

if (includeInstallation && installationFields) {
    const updateInstallationFields = () => {
        installationFields.hidden = !includeInstallation.checked;
        installationFields.disabled = !includeInstallation.checked;
    };
    includeInstallation.addEventListener("change", updateInstallationFields);
    updateInstallationFields();
}