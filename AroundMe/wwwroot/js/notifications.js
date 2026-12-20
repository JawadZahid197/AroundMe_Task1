if (window.signalR) {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/notifications")
        .withAutomaticReconnect()
        .build();

    const refreshDirectory = () => document.dispatchEvent(new Event('places-changed'));
    connection.onreconnected(refreshDirectory);
    let hide;
    for (const [event, label] of Object.entries({PlaceAdded:"New place", PlaceUpdated:"Place updated", PlaceDeleted:"Place removed"})) connection.on(event, function (name) {
        refreshDirectory();
        const notification = document.getElementById("place-notification");
        notification.textContent = label + ": " + name;
        notification.classList.remove("d-none");
        clearTimeout(hide);
        hide = setTimeout(() => notification.classList.add("d-none"), 6500);
    });

    async function connect() {
        try {
            await connection.start();
            refreshDirectory();
        } catch (error) {
            console.error(error);
            setTimeout(connect, 5000);
        }
    }
    connection.onclose(connect);
    connect();
}
