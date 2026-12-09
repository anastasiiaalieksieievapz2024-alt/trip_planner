using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using TripPlanner.Avalonia.ViewModels;
using TripPlanner.Avalonia.Views;

namespace TripPlanner.Avalonia.Services;

internal sealed class WorkspaceDialog
{
    private static readonly HashSet<string> Previewable = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".txt" };

    private readonly Window owner;
    private readonly List<string> _previews = [];

    public WorkspaceDialog(Window owner)
    {
        this.owner = owner;
        owner.Closed += (_, _) => ClearPreviews();
    }

    public static bool CanPreview(string? name) => name is not null && Previewable.Contains(Path.GetExtension(name));

    public Task<bool> EditAsync(EditorViewModel editor)
    {
        var window = new EditorWindow { DataContext = editor };
        return window.ShowDialog<bool>(owner);
    }

    public Task<bool> ConfirmAsync(string title, string message) => EditAsync(new(title, [], message: message));

    public async Task SaveFileAsync(string name, byte[] contents, CancellationToken cancellationToken)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Зберегти вкладення",
            SuggestedFileName = Path.GetFileName(name),
        });
        if (file is null)
        {
            return;
        }
        await using var stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
        {
            stream.SetLength(0);
        }
        await stream.WriteAsync(contents, cancellationToken);
    }

    public async Task CopyAsync(string text)
    {
        if (owner.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public async Task OpenFileAsync(string name, byte[] contents, CancellationToken cancellationToken)
    {
        if (!CanPreview(name))
        {
            throw new InvalidOperationException("Для цього типу файлу скористайтеся завантаженням.");
        }
        var directory = Directory.CreateTempSubdirectory("TripPlanner-");
        var file = Path.Combine(directory.FullName, "attachment" + Path.GetExtension(name));
        _previews.Add(file);
        await File.WriteAllBytesAsync(file, contents, cancellationToken);
        if (!await owner.Launcher.LaunchFileInfoAsync(new FileInfo(file)))
        {
            throw new InvalidOperationException("На комп’ютері немає програми для відкриття вкладення.");
        }
    }

    internal void ClearPreviews()
    {
        for (var index = _previews.Count - 1; index >= 0; index--)
        {
            var file = _previews[index];
            try
            {
                File.Delete(file);
                Directory.Delete(Path.GetDirectoryName(file)!);
                _previews.RemoveAt(index);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The system viewer may still have the file open.
            }
        }
    }
}
