namespace RavKavKiosk;

internal static class NedarimSearchPolicy
{
    public const string StartUrl = "https://www.matara.pro/nedarimplus/";

    private static bool IsMataraHost(Uri uri) =>
        uri.IdnHost.TrimEnd('.').Equals("matara.pro", StringComparison.OrdinalIgnoreCase) ||
        uri.IdnHost.TrimEnd('.').Equals("www.matara.pro", StringComparison.OrdinalIgnoreCase);

    private static bool IsPublicHttps(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo);

    public static bool IsDirectoryUri(Uri uri) =>
        IsPublicHttps(uri) && IsMataraHost(uri) &&
        uri.AbsolutePath.TrimEnd('/').Equals("/nedarimplus", StringComparison.OrdinalIgnoreCase);

    public static bool IsInstitutionUri(Uri uri)
    {
        if (!IsPublicHttps(uri) || !IsMataraHost(uri) ||
            !uri.AbsolutePath.TrimEnd('/').Equals("/nedarimplus/online", StringComparison.OrdinalIgnoreCase))
            return false;
        const string key = "?mosad=";
        if (!uri.Query.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return false;
        var number = uri.Query[key.Length..];
        return number.Length is >= 1 and <= 12 && number.All(c => c >= '0' && c <= '9');
    }

    public static bool IsPersonalUri(Uri uri)
    {
        if (!uri.IsAbsoluteUri) return false;
        var host = uri.IdnHost.TrimEnd('.');
        return new[] { "donors.matara.pro", "reports.matara.pro" }.Any(root =>
            host.Equals(root, StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith("." + root, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsPersonalUri(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && IsPersonalUri(uri);

    public static readonly string[] PersonalFilters =
    [
        "https://donors.matara.pro/*", "https://*.donors.matara.pro/*",
        "https://reports.matara.pro/*", "https://*.reports.matara.pro/*"
    ];

    // Injected only on the public directory: payment and other Matara pages are untouched.
    public const string DirectoryScript = """
    (() => {
        "use strict";
        if (window.top !== window ||
            !["www.matara.pro", "matara.pro"].includes(location.hostname.toLowerCase().replace(/\.$/, "")) ||
            location.protocol !== "https:" ||
            location.pathname.toLowerCase().replace(/\/+$/, "") !== "/nedarimplus") return;
        if (window.__nedarimKioskSearch) return;
        window.__nedarimKioskSearch = true;
    
        const css = [
            "#HomeView, #AboutUs, .page-top, a.mokirim, #MokirimDiv, #GoBack { display: none !important; }",
            "html:not([data-kiosk-nedarim-results]) #SearchMosad #SearchResult,",
            "html:not([data-kiosk-nedarim-results]) #SearchMosad #LocationBoxes,",
            "html:not([data-kiosk-nedarim-results]) #SearchMosad .place-header { display: none !important; }"
        ].join("\n");
        const byId = id => document.getElementById(id);
        const normalize = value => String(value ?? "").trim().replace(/\s+/g, " ");
        let submitted = "";
        let confirmed = false;
        let lastOpen = 0;
        let scheduled = false;
        function installStyle() {
            if (!document.documentElement || byId("kiosk-nedarim-search-style")) return;
            const style = document.createElement("style");
            style.id = "kiosk-nedarim-search-style";
            style.textContent = css;
            (document.head || document.documentElement).appendChild(style);
        }
        function showResults(show) {
            const root = document.documentElement;
            if (root && root.hasAttribute("data-kiosk-nedarim-results") !== show)
                root.toggleAttribute("data-kiosk-nedarim-results", show);
        }
        function update() {
            installStyle();
            if (document.readyState === "loading") return;
            const view = byId("SearchMosad");
            const input = byId("SearchByNameTxt");
            const entry = document.querySelector('#HomeView button[onclick="openSearch()"]');
            if (view && input && entry && getComputedStyle(view).display === "none" &&
                Date.now() - lastOpen > 500) {
                // Click the site's actual search entry, not a guessed URL or backend API.
                lastOpen = Date.now();
                submitted = "";
                confirmed = false;
                showResults(false);
                entry.click();
            }
            const value = normalize(input?.value);
            if (!submitted || value !== submitted) {
                showResults(false);
                return;
            }
            // The public website uses the same list for its featured institutions and
            // for actual results. Only expose it after a matching explicit query.
            const crumb = normalize(byId("crumbText")?.textContent);
            const prefix = "תוצאות חיפוש עבור:";
            if (crumb.startsWith(prefix) && normalize(crumb.slice(prefix.length)) === submitted)
                confirmed = true;
            showResults(confirmed);
        }
        function schedule() {
            if (scheduled) return;
            scheduled = true;
            requestAnimationFrame(() => { scheduled = false; update(); });
        }
        function prepareSearch(event) {
            const value = normalize(byId("SearchByNameTxt")?.value);
            if (!value) {
                submitted = "";
                confirmed = false;
                showResults(false);
                event.preventDefault();
                event.stopImmediatePropagation();
                return;
            }
            submitted = value;
            confirmed = false;
            showResults(false);
            schedule();
        }
        document.addEventListener("input", event => {
            if (event.target?.id !== "SearchByNameTxt") return;
            submitted = "";
            confirmed = false;
            showResults(false);
        }, true);
        document.addEventListener("click", event => {
            if (event.target instanceof Element && event.target.closest("#SearchBtn"))
                prepareSearch(event);
        }, true);
        document.addEventListener("keydown", event => {
            if (event.key === "Enter" && event.target?.id === "SearchByNameTxt")
                prepareSearch(event);
        }, true);
        installStyle();
        const observer = new MutationObserver(schedule);
        observer.observe(document, { childList: true, subtree: true, characterData: true,
            attributes: true, attributeFilter: ["class", "style"] });
        document.addEventListener("DOMContentLoaded", update, { once: true });
        window.addEventListener("load", update, { once: true });
        update();
    })();
    """;
}
