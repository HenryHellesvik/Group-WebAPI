// Lys/mørk modus for Bruktbørsen (Bootstrap 5.3 color modes).
// Lastes i <head>, så temaet er satt før siden tegnes.
(function () {
    const key = 'bb-theme';
    const systemDark = window.matchMedia('(prefers-color-scheme: dark)');

    // Brukerens valg, ellers innstillingen i operativsystemet
    function current() {
        try {
            const saved = localStorage.getItem(key);
            if (saved === 'light' || saved === 'dark') return saved;
        } catch { /* localStorage kan være blokkert */ }
        return systemDark.matches ? 'dark' : 'light';
    }

    function apply() {
        const theme = current();
        document.documentElement.setAttribute('data-bs-theme', theme);

        document.querySelectorAll('[data-theme-toggle]').forEach(button => {
            const dark = theme === 'dark';
            button.setAttribute('aria-pressed', dark ? 'true' : 'false');
            button.setAttribute('title', dark ? 'Bytt til lys modus' : 'Bytt til mørk modus');
        });
    }

    window.bbTheme = {
        toggle() {
            const next = current() === 'dark' ? 'light' : 'dark';
            try { localStorage.setItem(key, next); } catch { }
            apply();
        }
    };

    apply();
    systemDark.addEventListener('change', apply);

    document.addEventListener('DOMContentLoaded', () => {
        apply();
        // Blazor bytter ut deler av siden ved navigering: sett temaet på nytt etterpå
        if (window.Blazor) Blazor.addEventListener('enhancedload', apply);
    });
})();