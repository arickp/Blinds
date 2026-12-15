(() => {
    const decimal = new Intl.NumberFormat(document.documentElement.lang)
        .formatToParts(1.1).find(part => part.type === "decimal").value;
    const escape = value => value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
    const pattern = new RegExp("^-?\\d+(?:" + escape(decimal) + "\\d+)?$");
    const normalize = value => value.replace(decimal, ".");
    const range = $.validator.methods.range;

    $.validator.methods.number = function (value, element) {
        return this.optional(element) || pattern.test(value);
    };

    $.validator.methods.range = function (value, element, limits) {
        return range.call(this, normalize(value), element, limits);
    };
})();
