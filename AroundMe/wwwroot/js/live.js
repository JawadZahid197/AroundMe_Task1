$(function () {
    const detail = $("#detail");
    const state = $(".live-state");
    const feedback = $("#feedback");
    let writing = false, reload, timer;

    function refresh() {
        if (!detail.length) {
            $(document).trigger("discovery:refresh");
            return;
        }
        if (writing) return;
        if (reload) reload.abort();
        reload = $.get(location.href).done(html => {
            const draft = $("#body").val();
            const focused = document.activeElement?.id === "body";
            const cursor = $("#body")[0]?.selectionStart;
            detail.html(html);
            if (draft) $("#body").val(draft);
            if (focused && $("#body").length) {
                $("#body")[0].focus({ preventScroll: true });
                $("#body")[0].setSelectionRange(cursor, cursor);
            }
        }).fail((xhr, reason) => {
            if (reason === "abort") return;
            if (xhr.status === 404) detail.text("This place has been removed.");
            else feedback.text("Could not refresh. Please reload.");
        });
    }

    detail.on("submit", ".quick-action", function (event) {
        event.preventDefault();
        if (writing) return;
        writing = true;
        if (reload) reload.abort();
        const data = new FormData(this);
        const button = event.originalEvent.submitter || this.querySelector("button");
        if (button.name) data.append(button.name, button.value);
        detail.find("button").prop("disabled", true);
        feedback.text("Saving…");
        $.ajax({ url: this.action, type: "POST", data, contentType: false, processData: false })
            .done((_, __, xhr) => {
                if (xhr.status !== 204) {
                    feedback.text("Session expired. Reload and log in again.");
                    return;
                }
                if (data.has("body")) $("#body").val("");
                feedback.text("");
            })
            .fail(() => feedback.text("Could not save. Check your login and try again."))
            .always(() => {
                writing = false;
                detail.find("button").prop("disabled", false);
                refresh();
            });
    });

    function label(text) { state.text(text).toggleClass("online", text === "Live"); }
    if (!window.signalR) { label("Offline"); return; }
    const hub = new signalR.HubConnectionBuilder()
        .withUrl(document.body.dataset.hub)
        .withAutomaticReconnect().build();
    hub.on("PlaceChanged", (id, kind) => {
        if (detail.length ? Number(detail.data("id")) !== id : kind === "comment") return;
        clearTimeout(timer);
        timer = setTimeout(refresh, 120);
    });
    hub.onreconnecting(() => label("Reconnecting"));
    hub.onreconnected(() => { label("Live"); refresh(); });
    hub.onclose(retry);
    function retry() { label("Offline"); setTimeout(connect, 5000); }
    function connect() {
        hub.start().then(() => { label("Live"); refresh(); }).catch(retry);
    }
    connect();
});
