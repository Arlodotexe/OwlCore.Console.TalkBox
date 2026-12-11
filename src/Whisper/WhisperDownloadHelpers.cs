using OwlCore.Storage;
using Whisper.net;
using Whisper.net.Ggml;

namespace OwlCore.Console.TalkBox.Whisper;

/// <summary>
/// Helpers for download whisper models to any OwlCore.Storage implementation.
/// </summary>
public static class WhisperDownloadHelpers
{
    /// <summary>
    /// Downloads a specific whisper model to the specified <paramref name="destinationFile"/>.
    /// </summary>
    /// <param name="destinationFile">The destination file to write to.</param>
    /// <param name="modelType">The model type to download.</param>
    /// <param name="quantizationType">The quantization type to download.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the ongoing operation.</param>
    public static async Task DownloadWhisperModelAsync(this IFile destinationFile, GgmlType modelType, QuantizationType quantizationType, CancellationToken cancellationToken)
    {
        var whisperGgmlModelFile = destinationFile;
        using var ggmlModelStream = await whisperGgmlModelFile.OpenWriteAsync(cancellationToken);

        var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(modelType, quantizationType, cancellationToken: cancellationToken);
        await modelStream.CopyToAsync(ggmlModelStream, 81920, cancellationToken);
    }

    /// <summary>
    /// Downloads or opens a whisper model in the provided folder.
    /// </summary>
    /// <param name="folder">The folder to download or open a whisper model.</param>
    /// <param name="modelType">The model type for whisper.</param>
    /// <param name="quantizationType">The quantization type for whisper. <seealso cref="QuantizationType"/>.</param>
    /// <param name="overwrite">Whether to overwrite any existing file with the same name as the requested model type.</param>
    /// <param name="cancellationToken">A token that can be used to cancel the ongoing operation.</param>
    /// <returns>An instance of <see cref="WhisperProcessorBuilder"/> that can be used to configure and build an instance of <see cref="WhisperProcessor"/>.</returns>
    public static async Task<IFile> DownloadOrOpenWhisperModelAsync(this IModifiableFolder folder, GgmlType modelType, QuantizationType quantizationType, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        // Load model
        var whisperGgmlModelFile = await folder.CreateFileAsync($"whisper.{modelType}.{quantizationType}.ggml", overwrite: overwrite, cancellationToken);
        var ggmlModelStream = await whisperGgmlModelFile.OpenReadAsync(cancellationToken);

        // Download if needed
        if (ggmlModelStream.Length == 0)
        {
            await ggmlModelStream.DisposeAsync();
            try
            {
                await whisperGgmlModelFile.DownloadWhisperModelAsync(modelType, quantizationType, cancellationToken);
            }
            catch (Exception ex)
            {
                // Remove the zero-length placeholder this method just created, so the
                // repository never accumulates empty decoy model files that mask future runs.
                try
                {
                    await folder.DeleteAsync(whisperGgmlModelFile, cancellationToken);
                }
                catch (Exception deleteEx)
                {
                    // Cleanup failure must not mask the original download failure.
                    System.Console.Error.WriteLine($"Failed to delete orphaned model placeholder file: {deleteEx.Message}");
                }

                // Surface the models that ARE available locally so an offline machine can
                // pass a matching --modelType/--quantizationType pair instead of failing opaquely.
                var availableModels = new List<string>();
                await foreach (var availableFile in folder.GetFilesAsync(cancellationToken))
                {
                    if (availableFile.Name.EndsWith(".ggml", StringComparison.OrdinalIgnoreCase))
                        availableModels.Add(availableFile.Name);
                }

                var availableModelsText = availableModels.Count > 0
                    ? string.Join(", ", availableModels)
                    : "(none)";
                throw new InvalidOperationException(
                    $"Failed to download whisper model 'whisper.{modelType}.{quantizationType}.ggml': {ex.Message} " +
                    $"Locally available model files in the repository: {availableModelsText}. " +
                    $"Pass matching --modelType/--quantizationType options or place the requested model file in the repository.",
                    ex);
            }
        }

        await ggmlModelStream.DisposeAsync();
        return whisperGgmlModelFile;
    }
}