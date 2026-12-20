using SkiaSharp;

namespace AroundMe.Services;

public sealed class PhotoStore(IConfiguration config, IWebHostEnvironment env, ILogger<PhotoStore> logger)
{
    private readonly string root = Path.GetFullPath(config["UploadRoot"] ?? "App_Data/Uploads");
    private static readonly SemaphoreSlim Decoders = new(2);

    public void Initialize()
    {
        var relative = Path.GetRelativePath(env.WebRootPath, root);
        if (relative == "." || (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar)))
            throw new InvalidOperationException("Keep UploadRoot outside wwwroot.");
        Directory.CreateDirectory(root);
    }

    public static async Task<byte[]?> NormalizeAsync(IFormFile file)
    {
        if (file.Length is < 12 or > 5242880) return null;
        await Decoders.WaitAsync();
        try
        {
            using var input = file.OpenReadStream();
            using var codec = SKCodec.Create(input);
            if (codec == null || (long)codec.Info.Width * codec.Info.Height > 16000000 ||
                codec.Info.Width > 8192 || codec.Info.Height > 8192) return null;
            var valid = Path.GetExtension(file.FileName).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => codec.EncodedFormat == SKEncodedImageFormat.Jpeg,
                ".png" => codec.EncodedFormat == SKEncodedImageFormat.Png,
                ".webp" => codec.EncodedFormat == SKEncodedImageFormat.Webp,
                _ => false
            };
            if (!valid) return null;
            using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;
            // Apply phone orientation before discarding EXIF metadata.
            var origin = codec.EncodedOrigin;
            var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            using var corrected = origin == SKEncodedOrigin.TopLeft ? null :
                new SKBitmap(swap ? bitmap.Height : bitmap.Width, swap ? bitmap.Width : bitmap.Height);
            if (corrected != null)
            {
                using var canvas = new SKCanvas(corrected);
                canvas.Clear(SKColors.Transparent);
                canvas.Translate(corrected.Width / 2f, corrected.Height / 2f);
                if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft
                    or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom) canvas.Scale(-1, 1);
                canvas.RotateDegrees(origin switch
                {
                    SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft => 180,
                    SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftTop => 90,
                    SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom => -90,
                    _ => 0
                });
                canvas.DrawBitmap(bitmap, -bitmap.Width / 2f, -bitmap.Height / 2f, SKSamplingOptions.Default, null);
            }
            using var image = SKImage.FromBitmap(corrected ?? bitmap);
            using var encoded = image.Encode(SKEncodedImageFormat.Webp, 86);
            return encoded?.ToArray();
        }
        finally { Decoders.Release(); }
    }

    public async Task<string> SaveAsync(byte[] bytes)
    {
        var name = Guid.NewGuid().ToString("N") + ".webp";
        var path = "Uploads/" + name;
        try { await File.WriteAllBytesAsync(Path.Combine(root, name), bytes); }
        catch { Remove(path); throw; }
        return path;
    }

    public string? Locate(string name)
    {
        if (name != Path.GetFileName(name) || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _)
            || Path.GetExtension(name) is not (".webp" or ".png" or ".jpeg" or ".jpg")) return null;
        var current = Path.Combine(root, name);
        if (File.Exists(current)) return current;
        var legacy = Path.Combine(env.WebRootPath, "Uploads", name);
        return File.Exists(legacy) ? legacy : null;
    }

    public void Remove(string? path)
    {
        if (path == null || path != "Uploads/" + Path.GetFileName(path)) return;
        if (Locate(Path.GetFileName(path)) is not string file) return;
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove old place photo {Photo}", path);
        }
    }
}
