window.mspTheme = {
    load: function () {
        var stored = null;
        try {
            stored = localStorage.getItem("theme");
        } catch (err) {
            stored = null;
        }

        var prefersDark = window.matchMedia("(prefers-color-scheme: dark)").matches;
        var dark = stored === "dark" || (stored !== "light" && prefersDark);
        this.apply(dark);
        return dark;
    },
    save: function (dark) {
        try {
            localStorage.setItem("theme", dark ? "dark" : "light");
        } catch (err) {
        }
        this.apply(dark);
    },
    apply: function (dark) {
        document.documentElement.setAttribute("data-theme", dark ? "dark" : "light");
    }
};
