using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Mapping;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using TripPlanner.Avalonia.ViewModels;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class RouteWorkflowTests
{
    [Fact]
    public async Task EditingRouteUsesTheMappedDetailsAndLeavesThePointsOutOfTheRequest()
    {
        using var http = new HttpClient();
        var service = new RouteService();
        var viewModel = new RoutesViewModel([], new PointDialog(), service, new RouteMapper());
        viewModel.SetRoutes([new TravelRoute("Старі дані", "", []) { Id = 7, CanEditDetails = true }], SessionApi(http));
        int? reloaded = null;
        viewModel.ConnectWorkspace(new WorkspaceDialogStub(editor =>
        {
            Assert.Equal("Назва з API", editor.Text("name"));
            Assert.Equal("Опис з API", editor.Text("description"));
            editor.Field("name").Value = "Нова назва";
            editor.Field("description").Value = "";
            return editor.Validate();
        }), (id, _) =>
        {
            reloaded = id;
            return Task.CompletedTask;
        }, _ => { });

        await viewModel.EditRouteCommand.ExecuteAsync(null);

        Assert.Equal(7, service.SavedId);
        Assert.Equal(new ApiRouteUpdate("Нова назва", null), service.Saved);
        Assert.Equal(7, reloaded);
        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletingRouteRequiresConfirmation(bool confirmed)
    {
        using var http = new HttpClient();
        var service = new RouteService();
        var viewModel = new RoutesViewModel([], new PointDialog(), service, new RouteMapper());
        viewModel.SetRoutes([new TravelRoute("Маршрут", "", []) { Id = 7, OwnsRoute = true }], SessionApi(http));
        var reloadCount = 0;
        viewModel.ConnectWorkspace(new WorkspaceDialogStub(confirmed: confirmed), (_, _) =>
        {
            reloadCount++;
            return Task.CompletedTask;
        }, _ => { });

        Assert.True(viewModel.DeleteRouteCommand.CanExecute(null));
        await viewModel.DeleteRouteCommand.ExecuteAsync(null);

        Assert.Equal(confirmed ? 7 : (int?)null, service.DeletedId);
        Assert.Equal(confirmed ? 1 : 0, reloadCount);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public void PointSaveCommandFollowsValidationAndNotifiesWhenFieldsAreCorrected()
    {
        var editor = new RoutePointEditorViewModel(null);
        var notifications = 0;
        editor.SaveCommand.CanExecuteChanged += (_, _) => notifications++;
        RoutePoint? saved = null;
        editor.CloseRequested += point => saved = point;

        Assert.False(editor.SaveCommand.CanExecute(null));
        Assert.NotNull(editor.NameError);
        editor.Name = "Площа Ринок";
        Assert.True(editor.SaveCommand.CanExecute(null));

        editor.Start = "2027-01-16 12:00";
        editor.End = "2027-01-16 11:00";
        Assert.NotNull(editor.DateError);
        editor.SaveCommand.Execute(null);
        Assert.Null(saved);
        editor.End = "2027-01-16 13:00";
        Assert.True(editor.SaveCommand.CanExecute(null));

        editor.Latitude = "49,84";
        Assert.False(editor.SaveCommand.CanExecute(null));
        Assert.NotNull(editor.CoordinateError);
        editor.Longitude = "24.03";
        Assert.True(editor.SaveCommand.CanExecute(null));
        editor.SaveCommand.Execute(null);

        Assert.True(notifications > 0);
        Assert.Equal("Площа Ринок", saved?.Name);
        Assert.Equal(49.84m, saved?.Latitude);
    }

    [Fact]
    public async Task PendingPointSaveRejectsAnotherRequestAndRecoversAfterServiceFailure()
    {
        using var http = new HttpClient();
        var point = new RoutePoint("Початкова точка", "");
        var route = new TravelRoute("Маршрут", "", [point]) { Id = 7 };
        var service = new RouteService();
        var viewModel = new RoutesViewModel([], new PointDialog(), service, new RouteMapper());
        viewModel.SetRoutes([route], SessionApi(http));
        viewModel.SelectedPoint = point;

        var pending = viewModel.EditPointCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.AddPointCommand.CanExecute(null));
        await viewModel.AddPointCommand.ExecuteAsync(null);
        service.PointSave.SetException(new HttpRequestException("Сервіс відхилив збереження.", null, HttpStatusCode.BadRequest));
        await pending;

        Assert.Equal(1, service.PointSaveCalls);
        Assert.False(viewModel.IsBusy);
        Assert.Equal("Сервіс відхилив збереження.", viewModel.ErrorMessage);
        Assert.Same(route, Assert.Single(viewModel.Routes));
        Assert.Same(point, Assert.Single(route.Points));
        Assert.Same(point, viewModel.SelectedPoint);
        Assert.True(viewModel.EditPointCommand.CanExecute(null));
    }

    [Fact]
    public void RefreshPreservesAnExistingPointByIdAndClearsItWhenRemoved()
    {
        var point = new RoutePoint("Початкова назва", "")
        {
            ApiData = new ApiPoint(4, 1, "Початкова назва", null, default, default, null, null, null, 19),
        };
        var route = new TravelRoute("Маршрут", "", [point]) { Id = 7 };
        var viewModel = new RoutesViewModel([route], new PointDialog(), new RouteService(), new RouteMapper());
        viewModel.OpenRouteCommand.Execute(route);
        viewModel.SelectedPoint = point;
        var newPoint = new RoutePoint("Оновлена назва", "") { ApiData = point.ApiData };
        var updated = route with { Points = [newPoint] };

        viewModel.SetRoutes([updated], null);
        Assert.Same(updated, viewModel.SelectedRoute);
        Assert.Same(newPoint, viewModel.SelectedPoint);

        viewModel.SetRoutes([updated with { Points = [] }], null);
        Assert.True(viewModel.IsRouteOpen);
        Assert.Null(viewModel.SelectedPoint);
    }

    [Fact]
    public void TripSearchAndSortPreserveTheSelectionUntilTheTripDisappears()
    {
        var first = new Trip("Північ", "Україна", null, []) { Id = 1 };
        var second = new Trip("Альпи", "Австрія", null, []) { Id = 2 };
        var viewModel = new TripsViewModel([first, second]);
        viewModel.SelectedTrip = first;

        viewModel.SortOrder = viewModel.SortOptions[2];
        Assert.Equal(new[] { second, first }, viewModel.Trips);
        Assert.Same(first, viewModel.SelectedTrip);

        var updated = first with { Name = "На півночі" };
        viewModel.SetTrips([updated, second], null);
        Assert.Same(updated, viewModel.SelectedTrip);
        viewModel.Search = "австрія";
        Assert.Same(second, Assert.Single(viewModel.Trips));
        Assert.Same(second, viewModel.SelectedTrip);
        viewModel.Search = "Місця немає";
        Assert.Empty(viewModel.Trips);
        Assert.Null(viewModel.SelectedTrip);
    }

    private static TravelApi SessionApi(HttpClient http) => new(http,
        new TravelSettings(new Uri("https://auth.example/"), "test", "test", new Uri("https://api.example/api/")), "test");

    private sealed class PointDialog : IRoutePointDialog
    {
        public Task<RoutePoint?> EditAsync(RoutePoint? point) => Task.FromResult<RoutePoint?>(new RoutePoint("Оновлена точка", ""));
    }

    private sealed class RouteService : IRouteService
    {
        public int? SavedId { get; private set; }
        public int? DeletedId { get; private set; }
        public ApiRouteUpdate? Saved { get; private set; }
        public int PointSaveCalls { get; private set; }
        public TaskCompletionSource<TravelRoute> PointSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ApiRoute> ReadAsync(int id, CancellationToken cancellationToken) =>
            Task.FromResult(new ApiRoute(id, 3, "Назва з API", "Опис з API", true,
                [new ApiPoint(4, 1, "Точка", null, default, default, null, null, null)], null));

        public Task<int> SaveAsync(int? id, ApiRouteUpdate route)
        {
            SavedId = id;
            Saved = route;
            return Task.FromResult(id ?? 7);
        }

        public Task<int> SaveToMyRoutesAsync(int id) => throw new NotSupportedException();
        public Task DeleteAsync(int id)
        {
            DeletedId = id;
            return Task.CompletedTask;
        }
        public Task ShareAsync(int id, bool isShared) => throw new NotSupportedException();

        public Task<TravelRoute> SavePointAsync(TravelRoute route, RoutePoint? previous, RoutePoint? edited,
            CancellationToken cancellationToken)
        {
            PointSaveCalls++;
            return PointSave.Task;
        }
    }

    private sealed class WorkspaceDialogStub(Func<EditorViewModel, bool>? edit = null, bool confirmed = false) : IWorkspaceDialog
    {
        public Task<bool> EditAsync(EditorViewModel editor) => Task.FromResult(edit?.Invoke(editor) ?? false);
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(confirmed);
        public bool CanPreview(string? name) => throw new NotSupportedException();
        public Task SaveFileAsync(string name, byte[] contents, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task OpenFileAsync(string name, byte[] contents, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task CopyAsync(string text) => throw new NotSupportedException();
        public void ClearPreviews() => throw new NotSupportedException();
    }
}
