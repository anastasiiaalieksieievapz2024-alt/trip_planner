using System.Linq;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Mapping;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using TripPlanner.Avalonia.ViewModels;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class WorkspaceTests
{
    [Fact]
    public void OpeningATripShowsItsOwnPageAndBackPreservesTheTripList()
    {
        var data = new DemoTravelData();
        var workspace = new TripsViewModel(data.Trips);
        Assert.False(workspace.IsTripOpen);

        workspace.OpenTripCommand.Execute(data.Trips[1]);
        Assert.True(workspace.IsTripOpen);
        Assert.Same(data.Trips[1], workspace.SelectedTrip);
        workspace.ShowItineraryCommand.Execute(null);
        Assert.Equal(1, workspace.TripTab);

        workspace.ShowTripListCommand.Execute(null);
        Assert.False(workspace.IsTripOpen);
        Assert.Equal(2, workspace.Trips.Count);
    }

    [Fact]
    public async Task EditingReplacesOnlyTheSelectedPointAndKeepsItSelected()
    {
        var data = new DemoTravelData();
        var updated = new RoutePoint("Нова назва", "Нова адреса");
        var routes = new RoutesViewModel(data.Routes, new PointDialog(updated), new TravelSession(), new RouteMapper());
        var route = data.Routes[0];
        var first = route.Points[0];
        routes.SelectedPoint = route.Points[1];

        await routes.EditPointCommand.ExecuteAsync(null);

        Assert.Same(first, route.Points[0]);
        Assert.Same(updated, route.Points[1]);
        Assert.Same(updated, routes.SelectedPoint);
        Assert.False(routes.IsEditing);
    }

    [Fact]
    public async Task CancellingPointEditorLeavesCollectionIntact()
    {
        var data = new DemoTravelData();
        var original = data.Routes[0].Points.ToArray();
        var routes = new RoutesViewModel(data.Routes, new PointDialog(null), new TravelSession(), new RouteMapper());
        routes.SelectedPoint = original[0];

        await routes.EditPointCommand.ExecuteAsync(null);

        Assert.Equal<RoutePoint>(original, data.Routes[0].Points);
        Assert.Same(original[0], routes.SelectedPoint);
    }

    [Fact]
    public void SelectingAnotherTripReplacesItsDisplayedEvents()
    {
        var data = new DemoTravelData();
        var trips = new TripsViewModel(data.Trips);
        var second = data.Trips[1];

        trips.SelectedTrip = second;
        Assert.Same(second.Events, trips.Events);
        trips.SetTrips([], null);
        Assert.Null(trips.SelectedTrip);
        Assert.Empty(trips.Events);
    }

    [Fact]
    public void SwitchingRouteClearsTheSelectedPoint()
    {
        var data = new DemoTravelData();
        var routes = new RoutesViewModel(data.Routes, new PointDialog(null), new TravelSession(), new RouteMapper());
        routes.SelectedPoint = data.Routes[0].Points[0];

        routes.SelectedRoute = data.Routes[1];

        Assert.Null(routes.SelectedPoint);
        Assert.False(routes.EditPointCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("49,8417", "24.0316", true)]
    [InlineData("49.84", null, false)]
    [InlineData("91", "24", false)]
    [InlineData("49", "-181", false)]
    public void PointEditorAcceptsCoordinatesOnlyAsAValidPair(string? latitude, string? longitude, bool valid)
    {
        var editor = new RoutePointEditorViewModel(null)
        {
            Name = "Площа Ринок",
            Latitude = latitude,
            Longitude = longitude,
        };

        Assert.Equal(valid, editor.CanSave);
        Assert.Equal(valid, editor.CreateResult() is not null);
    }

    private sealed class PointDialog(RoutePoint? result) : IRoutePointDialog
    {
        public Task<RoutePoint?> EditAsync(RoutePoint? point) => Task.FromResult(result);
    }
}
