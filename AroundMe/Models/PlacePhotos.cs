namespace AroundMe.Models;

public static class PlacePhotos
{
    public static string Category(string? category)
    {
        var value = (category ?? "").ToLowerInvariant();
        if (value.Contains("study") || value.Contains("library") || value.Contains("work")) return "study";
        if (value.Contains("restaurant") || value.Contains("food")) return "restaurant";
        if (value.Contains("park") || value.Contains("outdoor")) return "park";
        if (value.Contains("shop") || value.Contains("mall")) return "shopping";
        if (value.Contains("cafe") || value.Contains("coffee") || value.Contains("café")) return "cafe";
        return "hero";
    }
}
