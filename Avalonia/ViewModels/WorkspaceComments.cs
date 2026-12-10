using System.Linq;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using static TripPlanner.Avalonia.ViewModels.EditorViewModel;

namespace TripPlanner.Avalonia.ViewModels;

internal static class WorkspaceComments
{
    internal static WorkspaceCollectionViewModel Create(TravelApi api, IWorkspaceDialog dialog,
        string path, bool mayModerate)
    {
        var canAdd = api.Allows("create:comments") && api.AccountId is not null;
        var canEdit = api.Allows("update:comments");
        var canDelete = api.Allows("delete:comments");

        return WorkspaceCollectionViewModel.Create("Коментарі", dialog, async () =>
                (await api.CommentsAsync(path)).Select(comment => new WorkspaceRow(comment.CommentId,
                    $"{comment.Author} · {comment.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}", comment.Content, comment,
                    canEdit && (comment.UserId == api.AccountId || mayModerate),
                    canDelete && (comment.UserId == api.AccountId || mayModerate))).ToArray(),
            canAdd, canAdd || canEdit ? async row =>
            {
                var existing = row?.Data as ApiComment;
                var editor = new EditorViewModel(existing is null ? "Новий коментар" : "Редагувати коментар",
                    [Input("content", "Коментар", existing?.Content, true, 2000)]);
                if (!await dialog.EditAsync(editor))
                {
                    return false;
                }
                if (existing is null)
                {
                    await api.AddCommentAsync(path, editor.Text("content"));
                }
                else
                {
                    await api.EditCommentAsync(existing.CommentId, editor.Text("content"));
                }
                return true;
            } : null,
            canDelete ? row => api.DeleteCommentAsync(row.Key) : null);
    }
}
