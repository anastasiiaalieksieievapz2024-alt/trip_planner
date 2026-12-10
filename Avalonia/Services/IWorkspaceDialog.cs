using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.ViewModels;

namespace TripPlanner.Avalonia.Services;

internal interface IWorkspaceDialog
{
    Task<bool> EditAsync(EditorViewModel editor);
    Task<bool> ConfirmAsync(string title, string message);
    bool CanPreview(string? name);
    Task SaveFileAsync(string name, byte[] contents, CancellationToken cancellationToken);
    Task OpenFileAsync(string name, byte[] contents, CancellationToken cancellationToken);
    Task CopyAsync(string text);
    void ClearPreviews();
}
