using System.Text;

namespace TARA.Common.IO;

/// <summary>
/// Crash-safe and concurrent-reader-safe text file read/write helpers for snapshot and LKG files.
/// Writers always stage into a unique temporary file in the destination directory and retry the
/// atomic replace when antivirus/indexers or a reader briefly hold the previous file.
/// </summary>
public static class AtomicFile
{
    public const int DefaultRetries = 12;
    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(50);

    public static async Task WriteAllTextAsync(
        string path,
        string content,
        CancellationToken cancellationToken = default,
        int retries = DefaultRetries)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(
                temp,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16 * 1024,
                options: FileOptions.Asynchronous))
            await using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                await writer.WriteAsync(content.AsMemory(), cancellationToken);
                await writer.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            await MoveWithRetryAsync(temp, path, cancellationToken, retries);
        }
        finally
        {
            try
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
            catch
            {
                // Best-effort cleanup of the staged temp file.
            }
        }
    }

    public static string ReadAllText(string path)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 16 * 1024,
            FileOptions.SequentialScan);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static async Task MoveWithRetryAsync(
        string source,
        string destination,
        CancellationToken cancellationToken,
        int retries)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < retries)
            {
                await Task.Delay(DefaultRetryDelay, cancellationToken);
            }
        }
    }
}
