using SkiaSharp;

namespace PijacaUDzepu.API.Helpers;

public static class ImageResizer
{
    public const string ContentType = "image/jpeg";
    public const long MaxPixels = 30_000_000;

    // Smanjuje sliku da stane u maxWidth x maxHeight (čuva odnos stranica) i vraća JPEG
    public static async Task<byte[]> ToJpeg(IFormFile file, int maxWidth = 800, int maxHeight = 600, int quality = 80)
    {
        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        memoryStream.Position = 0;

        // Dimenzije se čitaju iz zaglavlja PRE dekodiranja: mali fajl sa ogromnim dimenzijama (npr. PNG 20000×20000)
        // bi se dekodirao u više GB memorije i oborio server (agenti SW3). Telefon ionako šalje sliku do 1600 px.
        using var codec = SKCodec.Create(memoryStream)
            ?? throw new InvalidOperationException(L.T("Neispravan format slike."));
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
            throw new InvalidOperationException(L.T("Slika je prevelika. Najviše 30 megapiksela."));

        // JPEG se dekodira odmah umanjen (1/2, 1/4, 1/8), pa i velika fotografija troši malo memorije
        var scale = Math.Min(1f, Math.Min((float)maxWidth / codec.Info.Width, (float)maxHeight / codec.Info.Height));
        var size = codec.GetScaledDimensions(scale);
        var decodeInfo = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var original = new SKBitmap(decodeInfo);
        var result = codec.GetPixels(decodeInfo, original.GetPixels());
        if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
            throw new InvalidOperationException(L.T("Neispravan format slike."));

        var bitmap = original;
        if (original.Width > maxWidth || original.Height > maxHeight)
        {
            var ratio = Math.Min((float)maxWidth / original.Width, (float)maxHeight / original.Height);
            var newWidth = (int)(original.Width * ratio);
            var newHeight = (int)(original.Height * ratio);
            bitmap = original.Resize(new SKImageInfo(newWidth, newHeight), SKSamplingOptions.Default);
        }

        try
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
            return data.ToArray();
        }
        finally
        {
            if (bitmap != original) bitmap.Dispose();
        }
    }
}
