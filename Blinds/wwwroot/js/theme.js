const preferredTheme = "blinds-theme";
const colorPreference = window.matchMedia("(prefers-color-scheme: dark)");

function applyBlindsTheme() {
    const theme = localStorage.getItem(preferredTheme) || (colorPreference.matches ? "dark" : "light");
    document.documentElement.dataset.bsTheme = theme;
    document.querySelector("#theme-toggle")?.setAttribute("aria-pressed", String(theme === "dark"));
}

applyBlindsTheme();
colorPreference.addEventListener("change", applyBlindsTheme);
document.addEventListener("DOMContentLoaded", () => {
    applyBlindsTheme();
    document.querySelector("#theme-toggle")?.addEventListener("click", () => {
        localStorage.setItem(preferredTheme, document.documentElement.dataset.bsTheme === "dark" ? "light" : "dark");
        applyBlindsTheme();
    });
});
