$(function () {
    const form = document.getElementById("search-form");
    const results = $("#place-results");
    const status = $("#search-status");
    const search = form.elements.Search;
    const category = form.elements.CategoryId;
    let pending, timer;
    let applied = { search: search.value, categoryId: category.value };

    function update(query, historyMode) {
        if (pending) pending.abort();
        status.text("Loading places…");
        results.attr("aria-busy", "true");
        pending = $.ajax({
            url: form.dataset.results,
            type: "GET",
            data: query,
            success(html) {
                applied = query;
                results.html(html);
                const counts = results.find("[data-places]")[0].dataset;
                $("#place-total").text(counts.places + (counts.places === "1" ? " place" : " places"));
                $("#member-total").text(counts.members + (counts.members === "1" ? " member" : " members"));
                status.text("");
                $(".ajax-category").each(function () {
                    const selected = this.dataset.category === query.categoryId;
                    $(this).toggleClass("active", selected).attr("aria-current", selected ? "true" : "false");
                    this.href = address(query.search, this.dataset.category);
                });
                if (historyMode) history[historyMode](null, "", address(query.search, query.categoryId));
            },
            error(_, state) {
                if (state !== "abort") {
                    category.value = applied.categoryId;
                    status.text("Could not refresh. Try Search again.");
                }
            },
            complete() { results.removeAttr("aria-busy"); pending = null; }
        });
    }

    function address(text, id) {
        const url = new URL(form.action);
        if (text) url.searchParams.set("search", text);
        if (id !== "0") url.searchParams.set("categoryId", id);
        return url.href;
    }

    function submit(mode) {
        clearTimeout(timer);
        update({ search: search.value.trim(), categoryId: category.value }, mode);
    }

    $(form).on("submit", e => { e.preventDefault(); submit("pushState"); });
    $(search).on("input", () => {
        clearTimeout(timer);
        timer = setTimeout(() => submit("replaceState"), 350);
    });
    $(".ajax-category").on("click", function (e) {
        if (e.ctrlKey || e.metaKey || e.shiftKey) return;
        e.preventDefault();
        category.value = this.dataset.category;
        submit("pushState");
    });
    $(window).on("popstate", () => {
        const params = new URLSearchParams(location.search);
        search.value = params.get("search") || params.get("Search") || "";
        category.value = params.get("categoryId") || params.get("CategoryId") || "0";
        submit(null);
    });
    $(document).on("discovery:refresh", () => {
        if (pending) pending.always(() => setTimeout(() => $(document).trigger("discovery:refresh"), 0));
        else update(applied, null);
    });
});
