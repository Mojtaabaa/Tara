using System.IO.Compression;
using System.Text;
using QRCoder;

namespace TARA.Persistence.Links;

public sealed record LinkQrRenderResult(byte[] Content, string ContentType, string FileExtension);

/// <summary>
/// Pure-managed QR renderer (custom PNG encoder + SVG writer) with optional PNG logo overlay.
/// SVG logo inputs are rejected; PNG logos are bounded in size and decoded with a strict parser.
/// </summary>
public static class LinkQrImageRenderer
{
    public const int MaxLogoBytes = 256 * 1024;
    public const int MaxLogoDimension = 1024;

    public static LinkQrRenderResult Render(string shortUrl, string format, int size, RgbColor foreground, RgbColor background,
        bool transparent, int quietZoneModules, string errorCorrectionLevel, PngImage? logo, int logoSizePercent)
    {
        var ecc = errorCorrectionLevel.ToUpperInvariant() switch
        {
            "L" => QRCodeGenerator.ECCLevel.L,
            "Q" => QRCodeGenerator.ECCLevel.Q,
            "H" => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.M,
        };

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(shortUrl, ecc, false, false, QRCodeGenerator.EciMode.Default, -1);
        var matrix = TrimQuietZone(data.ModuleMatrix);
        var quiet = Math.Clamp(quietZoneModules, 0, 16);
        var total = matrix.GetLength(0) + quiet * 2;

        if (string.Equals(format, "svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = BuildSvg(matrix, total, quiet, size, foreground, background, transparent, logo, logoSizePercent);
            return new LinkQrRenderResult(Encoding.UTF8.GetBytes(svg), "image/svg+xml", "svg");
        }

        var png = BuildPng(matrix, total, quiet, size, foreground, background, transparent, logo, logoSizePercent);
        return new LinkQrRenderResult(png, "image/png", "png");
    }

    private static bool[,] TrimQuietZone(List<System.Collections.BitArray> current)
    {
        var rows = current.Count;
        var cols = current[0].Length;
        var minR = rows; var maxR = -1; var minC = cols; var maxC = -1;
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < cols; c++)
            {
                if (!current[r][c]) continue;
                if (r < minR) minR = r;
                if (r > maxR) maxR = r;
                if (c < minC) minC = c;
                if (c > maxC) maxC = c;
            }
        }

        if (maxR < minR || maxC < minC)
            return new bool[1, 1];

        var height = maxR - minR + 1;
        var width = maxC - minC + 1;
        var trimmed = new bool[height, width];
        for (var r = 0; r < height; r++)
        for (var c = 0; c < width; c++)
            trimmed[r, c] = current[minR + r][minC + c];
        return trimmed;
    }

    private static string BuildSvg(bool[,] matrix, int total, int quiet, int size, RgbColor fg, RgbColor bg,
        bool transparent, PngImage? logo, int logoSizePercent)
    {
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 {total} {total}\" shape-rendering=\"crispEdges\">");
        if (!transparent)
            sb.Append($"<rect width=\"{total}\" height=\"{total}\" fill=\"{bg.Hex}\"/>");
        sb.Append($"<path fill=\"{fg.Hex}\" d=\"");
        var height = matrix.GetLength(0);
        var width = matrix.GetLength(1);
        for (var y = 0; y < height; y++)
        {
            var x = 0;
            while (x < width)
            {
                if (!matrix[y, x]) { x++; continue; }
                var start = x;
                while (x < width && matrix[y, x]) x++;
                sb.Append($"M{start + quiet} {y + quiet}h{x - start}v1h-{x - start}z");
            }
        }

        sb.Append("\"/>");
        if (logo is not null)
        {
            var logoModules = Math.Max(4, total * Math.Clamp(logoSizePercent, 10, 30) / 100);
            var backdrop = Math.Max(logoModules + 2, 6);
            var x = (total - backdrop) / 2.0;
            var y = (total - backdrop) / 2.0;
            var pad = (backdrop - logoModules) / 2.0;
            var backdropColor = transparent ? "#FFFFFF" : bg.Hex;
            sb.Append($"<rect x=\"{x:0.##}\" y=\"{y:0.##}\" width=\"{backdrop}\" height=\"{backdrop}\" rx=\"1\" fill=\"{backdropColor}\"/>");
            var base64 = Convert.ToBase64String(logo.PngBytes);
            var fit = Fit(logo.Width, logo.Height, logoModules);
            sb.Append($"<image x=\"{x + pad + (logoModules - fit.Width) / 2.0:0.##}\" y=\"{y + pad + (logoModules - fit.Height) / 2.0:0.##}\" width=\"{fit.Width:0.##}\" height=\"{fit.Height:0.##}\" href=\"data:image/png;base64,{base64}\"/>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    private static byte[] BuildPng(bool[,] matrix, int total, int quiet, int size, RgbColor fg, RgbColor bg,
        bool transparent, PngImage? logo, int logoSizePercent)
    {
        var width = Math.Clamp(size, 128, 2048);
        var height = width;
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = bg.R; pixels[i + 1] = bg.G; pixels[i + 2] = bg.B; pixels[i + 3] = transparent ? (byte)0 : (byte)255;
        }

        var modules = matrix.GetLength(0);
        for (var py = 0; py < height; py++)
        {
            var moduleY = py * total / height - quiet;
            if (moduleY < 0 || moduleY >= modules) continue;
            for (var px = 0; px < width; px++)
            {
                var moduleX = px * total / width - quiet;
                if (moduleX < 0 || moduleX >= modules || !matrix[moduleY, moduleX]) continue;
                var idx = (py * width + px) * 4;
                pixels[idx] = fg.R; pixels[idx + 1] = fg.G; pixels[idx + 2] = fg.B; pixels[idx + 3] = 255;
            }
        }

        if (logo is not null)
            OverlayLogo(pixels, width, height, bg, transparent, logo, logoSizePercent);

        return EncodePng(width, height, pixels);
    }

    private static void OverlayLogo(byte[] pixels, int canvasWidth, int canvasHeight, RgbColor bg, bool transparent,
        PngImage logo, int logoSizePercent)
    {
        var codeArea = canvasWidth;
        var logoBox = Math.Max(16, codeArea * Math.Clamp(logoSizePercent, 10, 30) / 100);
        var fit = Fit(logo.Width, logo.Height, logoBox);
        var logoW = Math.Max(1, (int)Math.Round(fit.Width));
        var logoH = Math.Max(1, (int)Math.Round(fit.Height));
        var pad = Math.Max(4, canvasWidth / 128);
        var box = Math.Max(Math.Max(logoW, logoH) + pad * 2, 12);
        var boxX = (canvasWidth - box) / 2;
        var boxY = (canvasHeight - box) / 2;
        var backdrop = transparent ? new RgbColor(255, 255, 255) : bg;

        for (var y = Math.Max(0, boxY); y < Math.Min(canvasHeight, boxY + box); y++)
        for (var x = Math.Max(0, boxX); x < Math.Min(canvasWidth, boxX + box); x++)
            SetPixel(pixels, canvasWidth, x, y, backdrop.R, backdrop.G, backdrop.B, 255);

        var startX = (canvasWidth - logoW) / 2;
        var startY = (canvasHeight - logoH) / 2;
        for (var y = 0; y < logoH; y++)
        {
            var sy = Math.Min(logo.Height - 1, y * logo.Height / logoH);
            for (var x = 0; x < logoW; x++)
            {
                var sx = Math.Min(logo.Width - 1, x * logo.Width / logoW);
                var src = (sy * logo.Width + sx) * 4;
                var alpha = logo.Rgba[src + 3];
                if (alpha == 0) continue;
                BlendPixel(pixels, canvasWidth, startX + x, startY + y,
                    logo.Rgba[src], logo.Rgba[src + 1], logo.Rgba[src + 2], alpha);
            }
        }
    }

    private static (double Width, double Height) Fit(int w, int h, double box)
    {
        if (w <= 0 || h <= 0) return (box, box);
        var scale = Math.Min(box / w, box / h);
        return (w * scale, h * scale);
    }

    private static void SetPixel(byte[] pixels, int width, int x, int y, byte r, byte g, byte b, byte a)
    {
        var idx = (y * width + x) * 4;
        pixels[idx] = r; pixels[idx + 1] = g; pixels[idx + 2] = b; pixels[idx + 3] = a;
    }

    private static void BlendPixel(byte[] pixels, int width, int x, int y, byte r, byte g, byte b, byte a)
    {
        if (x < 0 || y < 0) return;
        var idx = (y * width + x) * 4;
        if (idx < 0 || idx + 3 >= pixels.Length) return;
        var alpha = a / 255.0;
        pixels[idx] = (byte)Math.Round(r * alpha + pixels[idx] * (1 - alpha));
        pixels[idx + 1] = (byte)Math.Round(g * alpha + pixels[idx + 1] * (1 - alpha));
        pixels[idx + 2] = (byte)Math.Round(b * alpha + pixels[idx + 2] * (1 - alpha));
        pixels[idx + 3] = (byte)Math.Min(255, a + (int)Math.Round(pixels[idx + 3] * (1 - alpha)));
    }

    public static byte[] EncodePng(int width, int height, byte[] rgba)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        WriteInt32BigEndian(ihdr, 0, width);
        WriteInt32BigEndian(ihdr, 4, height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA
        ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
        WriteChunk(output, "IHDR", ihdr);

        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                zlib.WriteByte(0); // filter none
                zlib.Write(rgba, y * width * 4, width * 4);
            }
        }

        WriteChunk(output, "IDAT", raw.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var length = new byte[4];
        WriteInt32BigEndian(length, 0, data.Length);
        output.Write(length);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        var crcInput = new byte[typeBytes.Length + data.Length];
        Buffer.BlockCopy(typeBytes, 0, crcInput, 0, typeBytes.Length);
        Buffer.BlockCopy(data, 0, crcInput, typeBytes.Length, data.Length);
        var crc = Crc32(crcInput);
        var crcBytes = new byte[4];
        WriteInt32BigEndian(crcBytes, 0, unchecked((int)crc));
        output.Write(crcBytes);
    }

    private static void WriteInt32BigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }

    public sealed record RgbColor(byte R, byte G, byte B)
    {
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";

        public static bool TryParse(string? value, out RgbColor color)
        {
            color = new RgbColor(0, 0, 0);
            if (string.IsNullOrWhiteSpace(value)) return false;
            var text = value.Trim();
            if (text.Length != 7 || text[0] != '#') return false;
            if (!byte.TryParse(text.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) ||
                !byte.TryParse(text.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) ||
                !byte.TryParse(text.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
                return false;
            color = new RgbColor(r, g, b);
            return true;
        }
    }

    public sealed record PngImage(int Width, int Height, byte[] Rgba, byte[] PngBytes);

    public static bool TryDecodePng(byte[] bytes, out PngImage? image, out string? error)
    {
        image = null;
        error = null;
        if (bytes.Length < 33 || bytes.Length > MaxLogoBytes)
        {
            error = "Logo PNG is missing or exceeds the 256 KB limit.";
            return false;
        }

        byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!bytes.AsSpan(0, 8).SequenceEqual(signature))
        {
            error = "Logo must be a valid PNG image; SVG/other formats are rejected.";
            return false;
        }

        var offset = 8;
        var width = 0; var height = 0; byte bitDepth = 0; byte colorType = 0; byte interlace = 0;
        using var idat = new MemoryStream();
        var sawIhdr = false;
        while (offset + 12 <= bytes.Length)
        {
            var length = (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
            if (length < 0 || offset + 12 + length > bytes.Length)
            {
                error = "Logo PNG chunk length is invalid.";
                return false;
            }

            var type = Encoding.ASCII.GetString(bytes, offset + 4, 4);
            if (type == "IHDR")
            {
                if (length != 13) { error = "Logo PNG IHDR is invalid."; return false; }
                width = (bytes[offset + 8] << 24) | (bytes[offset + 9] << 16) | (bytes[offset + 10] << 8) | bytes[offset + 11];
                height = (bytes[offset + 12] << 24) | (bytes[offset + 13] << 16) | (bytes[offset + 14] << 8) | bytes[offset + 15];
                bitDepth = bytes[offset + 16];
                colorType = bytes[offset + 17];
                interlace = bytes[offset + 20];
                sawIhdr = true;
            }
            else if (type == "IDAT")
            {
                idat.Write(bytes, offset + 8, length);
            }
            else if (type == "IEND")
            {
                break;
            }

            offset += 12 + length;
        }

        if (!sawIhdr || width <= 0 || height <= 0 || width > MaxLogoDimension || height > MaxLogoDimension)
        {
            error = "Logo PNG dimensions are invalid or exceed 1024 pixels.";
            return false;
        }

        if (bitDepth != 8 || colorType is not (2 or 6) || interlace != 0)
        {
            error = "Logo PNG must be 8-bit non-interlaced RGB/RGBA.";
            return false;
        }

        var channels = colorType == 6 ? 4 : 3;
        var stride = width * channels;
        var expected = (stride + 1) * height;
        byte[] raw;
        try
        {
            idat.Position = 0;
            using var z = new ZLibStream(idat, CompressionMode.Decompress, leaveOpen: true);
            using var decompressed = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            var total = 0;
            while ((read = z.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > expected + 1024 * 1024) { error = "Logo PNG decompressed data is too large."; return false; }
                decompressed.Write(buffer, 0, read);
            }

            raw = decompressed.ToArray();
        }
        catch (Exception)
        {
            error = "Logo PNG data could not be decompressed.";
            return false;
        }

        if (raw.Length < expected)
        {
            error = "Logo PNG data is truncated.";
            return false;
        }

        var recon = new byte[stride * height];
        var pos = 0;
        for (var y = 0; y < height; y++)
        {
            var filter = raw[pos++];
            var rowStart = y * stride;
            for (var x = 0; x < stride; x++)
            {
                var value = raw[pos++];
                var left = x >= channels ? recon[rowStart + x - channels] : (byte)0;
                var up = y > 0 ? recon[rowStart - stride + x] : (byte)0;
                var upLeft = y > 0 && x >= channels ? recon[rowStart - stride + x - channels] : (byte)0;
                if (filter > 4)
                {
                    error = "Logo PNG uses an unsupported filter.";
                    return false;
                }

                recon[rowStart + x] = filter switch
                {
                    0 => value,
                    1 => (byte)(value + left),
                    2 => (byte)(value + up),
                    3 => (byte)(value + ((left + up) / 2)),
                    _ => (byte)(value + Paeth(left, up, upLeft)),
                };
            }
        }

        var rgba = new byte[width * height * 4];
        for (var p = 0; p < width * height; p++)
        {
            var src = p * channels;
            var dst = p * 4;
            if (channels == 4)
            {
                rgba[dst] = recon[src]; rgba[dst + 1] = recon[src + 1];
                rgba[dst + 2] = recon[src + 2]; rgba[dst + 3] = recon[src + 3];
            }
            else
            {
                rgba[dst] = recon[src]; rgba[dst + 1] = recon[src + 1];
                rgba[dst + 2] = recon[src + 2]; rgba[dst + 3] = 255;
            }
        }

        image = new PngImage(width, height, rgba, bytes);
        return true;
    }

    private static byte Paeth(byte a, byte b, byte c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        if (pb <= pc) return b;
        return c;
    }

    public static bool TryDecodeLogo(string? base64OrDataUri, out PngImage? image, out string? error)
    {
        image = null;
        error = null;
        if (string.IsNullOrWhiteSpace(base64OrDataUri))
            return true;

        var raw = base64OrDataUri.Trim();
        const string pngPrefix = "data:image/png;base64,";
        if (raw.StartsWith("data:image/svg", StringComparison.OrdinalIgnoreCase))
        {
            error = "SVG logo uploads are rejected for security; upload a PNG logo.";
            return false;
        }
        if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            if (!raw.StartsWith(pngPrefix, StringComparison.OrdinalIgnoreCase))
            {
                error = "Only PNG logo data URIs are supported.";
                return false;
            }
            raw = raw[pngPrefix.Length..];
        }

        if (raw.Length > MaxLogoBytes * 2)
        {
            error = "Logo exceeds the 256 KB limit.";
            return false;
        }

        try
        {
            var bytes = Convert.FromBase64String(raw);
            return TryDecodePng(bytes, out image, out error);
        }
        catch (FormatException)
        {
            error = "Logo is not valid base64.";
            return false;
        }
    }
}
