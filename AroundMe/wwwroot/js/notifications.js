if (window.signalR) {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/notifications")
        .withAutomaticReconnect()
        .build();

    let hide;
    for (const [event, label] of Object.entries({PlaceAdded:"New place", PlaceUpdated:"Place updated", PlaceDeleted:"Place removed"})) connection.on(event, function (name) {
        const notification = document.getElementById("place-notification");
        notification.textContent = label + ": " + name;
        notification.classList.remove("d-none");
        clearTimeout(hide);
        hide = setTimeout(() => notification.classList.add("d-none"), 6500);
    });

    async function connect() {
        try {
            await connection.start();
        } catch (error) {
            console.error(error);
            setTimeout(connect, 5000);
        }
    }
    connection.onclose(connect);
    connect();
}
