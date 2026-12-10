using System;
using System.Collections.Generic;
using System.Collections.Specialized;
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

public sealed class RoutePointCommandTests
{
    [Fact]
    public async Task AddPointPublishesTheSavedRouteAndLeavesOtherRoutesIntact()
    {
        using var http = new HttpClient(new NoNetworkHandler());
        var existing = new RoutePoint("Початкова точка", "");
        var entered = new RoutePoint("Нова точка", "");
        var stored = new RoutePoint("Нова точка", "Адреса після збереження");
        var route = new TravelRoute("Маршрут", "", [existing]) { Id = 7 };
        var otherRoute = new TravelRoute("Інший маршрут", "", []) { Id = 8 };
        var saved = route with { Points = [existing, stored] };
        var service = new PointService(Task.FromResult(saved));
        var viewModel = CreateViewModel(http, service, entered, route, otherRoute);
        var collectionChanges = new List<NotifyCollectionChangedAction>();
        viewModel.Routes.CollectionChanged += (_, args) => collectionChanges.Add(args.Action);

        Assert.True(viewModel.AddPointCommand.CanExecute(null));
        await viewModel.AddPointCommand.ExecuteAsync(null);

        var write = Assert.Single(service.Writes);
        Assert.Same(route, write.Route);
        Assert.Null(write.Previous);
        Assert.Same(entered, write.Edited);
        Assert.Same(saved, viewModel.SelectedRoute);
        Assert.Collection(viewModel.Routes, first => Assert.Same(saved, first), second => Assert.Same(otherRoute, second));
        Assert.Collection(saved.Points, first => Assert.Same(existing, first), second => Assert.Same(stored, second));
        Assert.Equal(NotifyCollectionChangedAction.Replace, Assert.Single(collectionChanges));
        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public void SavePointStaysDisabledUntilEveryInvalidFieldIsCorrected()
    {
        var editor = new RoutePointEditorViewModel(null) { Name = "Площа Ринок" };
        var category = Assert.IsType<EditorChoice>(editor.Category);
        var canSaveChanges = new List<bool>();
        RoutePoint? result = null;
        editor.SaveCommand.CanExecuteChanged += (_, _) => canSaveChanges.Add(editor.SaveCommand.CanExecute(null));
        editor.CloseRequested += point => result = point;

        Assert.True(editor.SaveCommand.CanExecute(null));
        editor.Category = null;
        editor.Name = new string('а', 201);
        editor.Address = new string('б', 401);
        Assert.NotNull(editor.CategoryError);
        Assert.NotNull(editor.NameError);
        Assert.NotNull(editor.AddressError);
        Assert.False(editor.SaveCommand.CanExecute(null));
        editor.SaveCommand.Execute(null);
        Assert.Null(result);

        editor.Category = category;
        editor.Name = "Площа Ринок";
        Assert.False(editor.SaveCommand.CanExecute(null));
        editor.Address = "Львів";
        Assert.True(editor.SaveCommand.CanExecute(null));
        Assert.False(canSaveChanges[0]);
        Assert.True(canSaveChanges[^1]);
        editor.SaveCommand.Execute(null);

        var saved = Assert.IsType<RoutePoint>(result);
        Assert.Equal("Площа Ринок", saved.Name);
        Assert.Equal("Львів", saved.Address);
    }

    [Fact]
    public async Task FailedEditKeepsTheDataAndTheSameCommandCanBeRetried()
    {
        using var http = new HttpClient(new NoNetworkHandler());
        var oldPoint = new RoutePoint("Початкова точка", "");
        var edited = new RoutePoint("Змінена точка", "");
        var route = new TravelRoute("Маршрут", "", [oldPoint]) { Id = 7 };
        var saved = route with { Points = [edited] };
        // Керуємо моментом завершення запиту, щоб перевірити IsBusy до відповіді сервісу.
        var response = new TaskCompletionSource<TravelRoute>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new PointService(response.Task, Task.FromResult(saved));
        var viewModel = CreateViewModel(http, service, edited, route);
        viewModel.SelectedPoint = oldPoint;

        var firstAttempt = viewModel.EditPointCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.EditPointCommand.CanExecute(null));
        response.SetException(new HttpRequestException("Не вдалося зберегти зміни.", null, HttpStatusCode.BadRequest));
        await firstAttempt.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(viewModel.IsBusy);
        Assert.Equal("Не вдалося зберегти зміни.", viewModel.ErrorMessage);
        Assert.Same(route, Assert.Single(viewModel.Routes));
        Assert.Same(oldPoint, Assert.Single(route.Points));
        Assert.Same(oldPoint, viewModel.SelectedPoint);
        Assert.True(viewModel.EditPointCommand.CanExecute(null));

        await viewModel.EditPointCommand.ExecuteAsync(null);

        Assert.Equal(2, service.Writes.Count);
        Assert.All(service.Writes, write => Assert.Same(oldPoint, write.Previous));
        Assert.Same(saved, Assert.Single(viewModel.Routes));
        Assert.Same(edited, Assert.Single(saved.Points));
        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    private static RoutesViewModel CreateViewModel(HttpClient http, IRouteService service, RoutePoint input,
        params TravelRoute[] routes)
    {
        var settings = new TravelSettings(new Uri("https://auth.example/"), "test", "test", new Uri("https://api.example/api/"));
        var viewModel = new RoutesViewModel([], new PointDialog(input), service, new RouteMapper());
        viewModel.SetRoutes(routes, new TravelApi(http, settings, "test"));
        return viewModel;
    }

    private sealed class PointDialog(RoutePoint input) : IRoutePointDialog
    {
        public Task<RoutePoint?> EditAsync(RoutePoint? point) => Task.FromResult<RoutePoint?>(input);
    }

    private sealed record PointWrite(TravelRoute Route, RoutePoint? Previous, RoutePoint? Edited);

    private sealed class PointService(params Task<TravelRoute>[] results) : IRouteService
    {
        private readonly Queue<Task<TravelRoute>> _results = new(results);
        public List<PointWrite> Writes { get; } = [];

        public Task<TravelRoute> SavePointAsync(TravelRoute route, RoutePoint? previous, RoutePoint? edited,
            CancellationToken cancellationToken)
        {
            Writes.Add(new PointWrite(route, previous, edited));
            return _results.Dequeue();
        }

        public Task<ApiRoute> ReadAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> SaveAsync(int? id, ApiRouteUpdate route) => throw new NotSupportedException();
        public Task<int> SaveToMyRoutesAsync(int id) => throw new NotSupportedException();
        public Task DeleteAsync(int id) => throw new NotSupportedException();
        public Task ShareAsync(int id, bool isShared) => throw new NotSupportedException();
    }

    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new NotSupportedException("A ViewModel unit test must not make an HTTP request.");
    }
}
