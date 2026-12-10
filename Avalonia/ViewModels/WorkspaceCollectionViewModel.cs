using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.ViewModels;

public sealed record WorkspaceRow(string Key, string Title, string? Details, object Data,
    bool CanEdit = false, bool CanDelete = false, bool HasFile = false, bool CanOpenFile = false);

public partial class WorkspaceCollectionViewModel : ViewModelBase
{
    private Func<Task<IReadOnlyList<WorkspaceRow>>>? _load;
    private Func<WorkspaceRow?, Task<bool>>? _edit;
    private Func<WorkspaceRow, Task>? _delete;
    private Func<WorkspaceRow, Task>? _file;
    private Func<WorkspaceRow, Task>? _open;
    private Func<WorkspaceRow, Task>? _extra;
    private IWorkspaceDialog? _dialog;

    public WorkspaceCollectionViewModel(string title) => Title = title;

    public string Title { get; }
    public ObservableCollection<WorkspaceRow> Rows { get; } = [];
    public string? Description { get; private init; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExtraCommand))]
    public partial WorkspaceRow? SelectedRow { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExtraCommand))]
    public partial bool Busy { get; set; }

    [ObservableProperty]
    public partial string? Message { get; set; }

    [ObservableProperty]
    public partial bool Loaded { get; set; }

    public bool AllowAdd { get; private init; }
    public bool ShowDownload => _file is not null;
    public bool ShowEdit => _edit is not null;
    public bool ShowDelete => _delete is not null;
    public bool ShowOpen => _open is not null;
    public bool ShowExtra => _extra is not null;
    public string? ExtraLabel { get; private init; }

    internal static WorkspaceCollectionViewModel Create(string title, IWorkspaceDialog dialog,
        Func<Task<IReadOnlyList<WorkspaceRow>>> load, bool allowAdd = false,
        Func<WorkspaceRow?, Task<bool>>? edit = null, Func<WorkspaceRow, Task>? delete = null,
        Func<WorkspaceRow, Task>? file = null, string? description = null, Func<WorkspaceRow, Task>? open = null,
        Func<WorkspaceRow, Task>? extra = null, string? extraLabel = null) => new(title)
        {
            _dialog = dialog, _load = load, _edit = edit, _delete = delete, _file = file,
            AllowAdd = allowAdd, Description = description,
            _open = open, _extra = extra, ExtraLabel = extraLabel,
        };

    internal Task EnsureLoadedAsync() => !Loaded && _load is not null && !Busy
        ? RefreshCommand.ExecuteAsync(null) : Task.CompletedTask;

    private bool CanRefresh() => !Busy && _load is not null;
    private bool CanAdd() => CanRefresh() && AllowAdd && ShowEdit;
    private bool CanEdit() => CanRefresh() && SelectedRow is { CanEdit: true } && ShowEdit;
    private bool CanDelete() => CanRefresh() && SelectedRow is { CanDelete: true } && ShowDelete;
    private bool CanDownload() => CanRefresh() && SelectedRow is { HasFile: true } && ShowDownload;
    private bool CanOpenFile() => CanRefresh() && SelectedRow is { CanOpenFile: true } && ShowOpen;
    private bool CanRunExtra() => CanRefresh() && SelectedRow is { CanEdit: true } && ShowExtra;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync() => RunAsync(LoadAsync);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAsync() => EditRowAsync(null);

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task EditAsync() => EditRowAsync(SelectedRow);

    private Task EditRowAsync(WorkspaceRow? row) => RunAsync(async () =>
    {
        if (await _edit!(row))
        {
            await LoadAsync();
        }
    });

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task DeleteAsync() => RunAsync(async () =>
    {
        if (SelectedRow is { } row && await _dialog!.ConfirmAsync("Видалити запис?", row.Title))
        {
            await _delete!(row);
            await LoadAsync();
        }
    });

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private Task DownloadAsync() => RunAsync(() => SelectedRow is { } row ? _file!(row) : Task.CompletedTask);

    [RelayCommand(CanExecute = nameof(CanOpenFile))]
    private Task OpenFileAsync() => RunAsync(() => SelectedRow is { } row ? _open!(row) : Task.CompletedTask);

    [RelayCommand(CanExecute = nameof(CanRunExtra))]
    private Task ExtraAsync() => RunAsync(async () =>
    {
        if (SelectedRow is { } row)
        {
            await _extra!(row);
            await LoadAsync();
        }
    });

    private async Task LoadAsync()
    {
        var rows = await _load!();
        var selected = SelectedRow?.Key;
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }
        SelectedRow = Rows.FirstOrDefault(row => row.Key == selected);
        Message = Rows.Count == 0 ? "Записів поки немає." : null;
        Loaded = true;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (Busy)
        {
            return;
        }
        Busy = true;
        Message = null;
        try
        {
            await action();
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException
            or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            Message = error is HttpRequestException { StatusCode: not null } or InvalidOperationException
                ? error.Message : "Операцію не вдалося завершити. Спробуйте ще раз.";
        }
        finally
        {
            Busy = false;
        }
    }
}
