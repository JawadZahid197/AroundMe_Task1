using Microsoft.AspNetCore.SignalR;

namespace AroundMe.Hubs;

// Server-to-browser notifications only. No client-invokable write methods.
public sealed class PlacesHub : Hub { }
