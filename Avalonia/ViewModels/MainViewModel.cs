using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly HttpClient _http;
    private readonly TravelSession _session;
    private readonly IWorkspaceDialog _dialog;
    private Uri? _activationUrl;

    internal MainViewModel(RoutesViewModel routes, TripsViewModel trips, IWorkspaceDialog dialog,
        TravelSession session, HttpClient http)
    {
        Routes = routes;
        Trips = trips;
        _dialog = dialog;
        _session = session;
        _http = http;
        Routes.ConnectWorkspace(dialog, ReloadAfterMutationAsync, OpenTrip);
        Trips.ConnectWorkspace(dialog, ReloadAfterMutationAsync, () => Routes.Routes, OpenRoute);
        Routes.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(RoutesViewModel.IsEditing))
            {
                RefreshCommand.NotifyCanExecuteChanged();
                SignInCommand.NotifyCanExecuteChanged();
                SignOutCommand.NotifyCanExecuteChanged();
            }
        };
        Trips.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(TripsViewModel.WorkspaceBusy))
            {
                RefreshCommand.NotifyCanExecuteChanged();
                SignOutCommand.NotifyCanExecuteChanged();
            }
        };
    }

    public RoutesViewModel Routes { get; }

    public TripsViewModel Trips { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTripsSection))]
    [NotifyPropertyChangedFor(nameof(IsRoutesSection))]
    public partial int ActiveSection { get; set; }

    public bool IsTripsSection => ActiveSection != 1;
    public bool IsRoutesSection => ActiveSection == 1;

    [RelayCommand]
    private void ShowTripsSection()
    {
        Trips.ShowTripList();
        ActiveSection = 0;
    }

    [RelayCommand]
    private void ShowRoutesSection()
    {
        Routes.ShowRoutesList();
        ActiveSection = 1;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsSignedIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileInitials))]
    public partial string ProfileName { get; set; } = "Ваш профіль";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfileEmail))]
    public partial string? ProfileEmail { get; set; }

    public bool HasProfileEmail => !string.IsNullOrWhiteSpace(ProfileEmail);

    public string ProfileInitials => string.Concat(ProfileName.Split(
        [' ', '.', '-', '@'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Take(2).Select(word => StringInfo.GetNextTextElement(word))).ToUpper(CultureInfo.CurrentCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActivationCode))]
    public partial string? ActivationCode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public bool HasActivationCode => ActivationCode is not null;
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    private bool CanSignIn() => !IsBusy && !IsSignedIn && !Routes.IsEditing;
    private bool CanSignOut() => !IsBusy && IsSignedIn && !Routes.IsEditing && !Trips.WorkspaceBusy;
    private bool CanRefresh() => CanSignOut();

    [RelayCommand(CanExecute = nameof(CanSignIn), IncludeCancelCommand = true)]
    private async Task SignInAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var settings = TravelSettings.FromEnvironment();
            var auth = new Auth0SignIn(_http, settings);
            var activation = await auth.StartAsync(cancellationToken);
            _activationUrl = activation.VerificationUrl;
            ActivationCode = activation.UserCode;
            OpenActivationPage();

            var token = await auth.FinishAsync(activation, cancellationToken);
            // Клієнт Web API створюється після отримання токена поточного користувача.
            var api = new TravelApi(_http, settings, token);
            var workspaceTask = api.LoadAsync(cancellationToken);
            var profileTask = auth.GetProfileAsync(token, cancellationToken);
            await Task.WhenAll(workspaceTask, profileTask);
            var workspace = await workspaceTask;
            var profile = await profileTask;
            if (profile is not null && (api.AccountSubject is null
                || StringComparer.Ordinal.Equals(profile.Subject, api.AccountSubject)))
            {
                ProfileEmail = string.IsNullOrWhiteSpace(profile.Email) ? null : profile.Email.Trim();
                ProfileName = new[] { profile.Name, profile.Nickname, ProfileEmail }
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "Ваш профіль";
            }
            _session.Api = api;
            Apply(workspace, api);
            IsSignedIn = true;
            ErrorMessage = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ErrorMessage = null;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            ShowError(error);
        }
        finally
        {
            ActivationCode = null;
            _activationUrl = null;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenActivationPage()
    {
        if (_activationUrl is null)
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(_activationUrl.AbsoluteUri) { UseShellExecute = true });
            ErrorMessage = null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            ErrorMessage = "Не вдалося відкрити браузер. Спробуйте ще раз.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanSignOut))]
    private void SignOut()
    {
        _session.Api = null;
        ProfileName = "Ваш профіль";
        ProfileEmail = null;
        _dialog.ClearPreviews();
        Apply(new([], []), null);
        IsSignedIn = false;
        ErrorMessage = null;
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (!CanRefresh() || _session.Api is not { } api)
        {
            return;
        }
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            Apply(await api.LoadAsync(cancellationToken), api);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            ShowError(error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Apply(TravelWorkspace workspace, TravelApi? api)
    {
        Routes.SetRoutes(workspace.Routes, api);
        Trips.SetTrips(workspace.Trips, api);
    }

    private async Task ReloadAfterMutationAsync(int? routeId, int? tripId)
    {
        if (_session.Api is not { } api)
        {
            return;
        }
        var workspace = await api.LoadAsync(CancellationToken.None);
        if (!ReferenceEquals(api, _session.Api))
        {
            return;
        }
        Apply(workspace, api);
        if (routeId is { } route)
        {
            OpenRoute(route);
        }
        if (tripId is { } trip)
        {
            OpenTrip(trip);
        }
    }

    private void OpenRoute(int routeId)
    {
        if (Routes.Routes.FirstOrDefault(route => route.Id == routeId) is { } route)
        {
            ActiveSection = 1;
            Routes.OpenRoute(route);
        }
    }

    private void OpenTrip(int tripId)
    {
        ActiveSection = 0;
        Trips.ShowTrip(tripId);
    }

    private void ShowError(Exception error)
    {
        if (error is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } && IsSignedIn)
        {
            SignOut();
        }
        ErrorMessage = error switch
        {
            HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Недостатньо прав доступу до Web API.",
            HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Сесія недійсна. Увійдіть повторно.",
            HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => "Сервер відхилив запит. Перевірте налаштування Auth0 і право Device Code.",
            InvalidOperationException => error.Message,
            _ => "Не вдалося з’єднатися з Auth0 або Web API. Перевірте мережу й адресу сервера.",
        };
    }
}
