using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using static TripPlanner.Avalonia.ViewModels.EditorViewModel;

namespace TripPlanner.Avalonia.ViewModels;

internal sealed class TripCollections(TravelApi api, WorkspaceDialog dialog, ApiTrip trip)
{
    internal WorkspaceCollectionViewModel Members() =>
        WorkspaceCollectionViewModel.Create("Учасники", dialog, async () =>
            (await api.MembersAsync(trip.TripId)).Select(member => new WorkspaceRow(member.UserId.ToString(CultureInfo.InvariantCulture),
                member.FullName, $"{member.Email} · {RoleName(member.Role)}", member,
                trip.CanManage && member.Role != "Owner", trip.CanManage && member.Role != "Owner")).ToArray(),
            trip.CanManage, trip.CanManage ? EditMemberAsync : null,
            trip.CanManage ? row => api.DeleteMemberAsync(trip.TripId, ((ApiMember)row.Data).UserId) : null);

    internal WorkspaceCollectionViewModel Documents() =>
        WorkspaceCollectionViewModel.Create("Документи", dialog, async () =>
            (await api.DocumentsAsync(trip.TripId)).Select(document => new WorkspaceRow(
                document.Id.ToString(CultureInfo.InvariantCulture), document.Name,
                string.Join(" · ", new[] { document.Category, document.Required ? "Обов’язковий" : "Необов’язковий",
                    document.Ready ? "Готовий" : "Потрібно підготувати", WorkspaceForms.Day(document.ExpiresOn), document.FileName }
                    .Where(value => !string.IsNullOrWhiteSpace(value))),
                document, true, true, document.FileName is not null, WorkspaceDialog.CanPreview(document.FileName))).ToArray(),
            true, EditDocumentAsync, row => api.DeleteDocumentAsync(trip.TripId, ((ApiDocument)row.Data).Id),
            row =>
            {
                var document = (ApiDocument)row.Data;
                return DownloadAsync(false, document.Id, document.FileName!);
            }, open: row =>
            {
                var document = (ApiDocument)row.Data;
                return OpenAsync(false, document.Id, document.FileName!);
            }, extra: row =>
            {
                var document = (ApiDocument)row.Data;
                return api.SaveDocumentAsync(trip.TripId, document.Id, new
                {
                    name = document.Name, category = document.Category, required = document.Required,
                    ready = !document.Ready, expiresOn = document.ExpiresOn,
                });
            }, extraLabel: "Змінити готовність");

    internal WorkspaceCollectionViewModel Bookings(Func<IReadOnlyList<TripEvent>> events, Func<Task> reloadEvents) =>
        WorkspaceCollectionViewModel.Create("Бронювання", dialog, async () =>
        {
            await reloadEvents();
            return events().Where(item => item.ApiData is not null).SelectMany(item =>
                (item.ApiData!.Bookings ?? []).Select(booking => new WorkspaceRow(booking.BookingId.ToString(CultureInfo.InvariantCulture),
                    $"{booking.Provider} · {booking.BookingNumber}",
                    $"{item.Title} · {BookingStatus(booking.Status)} · {booking.Price:G} {booking.Currency}",
                    new BookingContext(item.ApiData, booking), true, true, booking.FileName is not null,
                    WorkspaceDialog.CanPreview(booking.FileName)))).ToArray();
        }, true, async row =>
        {
            var available = events().Select(item => item.ApiData)
                .OfType<ApiEvent>().Where(item => item.Bookings is null or { Count: 0 }).ToArray();
            var context = row?.Data as BookingContext;
            if (context is null && available.Length == 0)
            {
                throw new InvalidOperationException("Спершу додайте подію без бронювання на вкладці «Маршрут».");
            }

            var booking = context?.Booking;
            var fields = new System.Collections.Generic.List<EditorField>();
            if (context is null)
            {
                fields.Add(Select("item", "Подія", null, available.Select(item => new EditorChoice(
                    item.ItemId.ToString(CultureInfo.InvariantCulture), item.Title)).ToArray()));
            }
            fields.AddRange(
            [
                Input("number", "Номер підтвердження", booking?.BookingNumber, true, 100),
                Input("provider", "Постачальник", booking?.Provider, true, 150),
                Input("price", "Вартість", booking?.Price.ToString(CultureInfo.InvariantCulture) ?? "0", true, 18),
                Select("currency", "Валюта", booking?.Currency ?? "EUR",
                    new[] { "UAH", "EUR", "USD", "JPY", "PLN", "GBP", "NOK", "SEK", "DKK", booking?.Currency }
                    .OfType<string>().Distinct().Select(currency => new EditorChoice(currency, currency)).ToArray()),
                Select("status", "Статус", booking?.Status ?? "pending", new("pending", "Очікує"),
                    new("confirmed", "Підтверджене"), new("cancelled", "Скасоване")),
                Input("details", "Деталі", booking?.ConfirmationDetails, max: 2000),
                Attachment(booking?.FileName),
            ]);
            var editor = new EditorViewModel(booking is null ? "Додати бронювання" : "Редагувати бронювання", fields,
                form => form.Decimal("price") is >= 0 and <= 999999999 ? null : "Вкажіть коректну невід’ємну вартість.");
            if (!await dialog.EditAsync(editor))
            {
                return false;
            }
            var item = context?.Event ?? available.Single(item => item.ItemId == editor.Integer("item"));
            var file = editor.Field("file");
            var request = new ApiBookingWrite(booking?.BookingId, editor.Text("number"), editor.Text("provider"),
                editor.Text("status"), editor.Decimal("price")!.Value, editor.Text("currency"),
                editor.Optional("details"), file.Value, file.FileContent, file.RemoveFile);
            var latest = await api.EventAsync(trip.TripId, item.ItemId);
            if (booking is null && latest.Bookings is { Count: > 0 })
            {
                throw new InvalidOperationException("До цієї події вже додано бронювання. Оновіть список.");
            }
            await api.SaveEventAsync(trip.TripId, item.ItemId, WorkspaceForms.ExistingEventRequest(latest, request));
            return true;
        }, row => api.DeleteBookingAsync(trip.TripId, ((BookingContext)row.Data).Booking.BookingId), row =>
        {
            var booking = ((BookingContext)row.Data).Booking;
            return DownloadAsync(true, booking.BookingId, booking.FileName!);
        }, open: row =>
        {
            var booking = ((BookingContext)row.Data).Booking;
            return OpenAsync(true, booking.BookingId, booking.FileName!);
        });

    private async Task<bool> EditMemberAsync(WorkspaceRow? row)
    {
        var member = row?.Data as ApiMember;
        var role = Select("role", "Роль", member?.Role ?? "Participant",
            new("Participant", "Учасник"), new("Observer", "Спостерігач"));
        var editor = new EditorViewModel(member is null ? "Додати учасника" : "Змінити роль",
            member is null ? [Input("email", "Email", required: true, max: 254), role] : [role],
            form => member is null && !new EmailAddressAttribute().IsValid(form.Text("email")) ? "Вкажіть дійсний email." : null);
        if (!await dialog.EditAsync(editor))
        {
            return false;
        }
        if (member is null)
        {
            await api.AddMemberAsync(trip.TripId, editor.Text("email"), editor.Text("role"));
        }
        else
        {
            await api.UpdateMemberAsync(trip.TripId, member.UserId, editor.Text("role"));
        }
        return true;
    }

    private async Task<bool> EditDocumentAsync(WorkspaceRow? row)
    {
        var document = row?.Data as ApiDocument;
        var editor = new EditorViewModel(document is null ? "Додати документ" : "Редагувати документ",
        [
            Input("name", "Назва", document?.Name, true),
            Input("category", "Категорія", document?.Category, true, 50),
            Flag("required", "Обов’язковий", document?.Required ?? true),
            Flag("ready", "Готовий", document?.Ready ?? false),
            Input("expiry", "Дійсний до (РРРР-ММ-ДД)", WorkspaceForms.Day(document?.ExpiresOn), max: 10),
            Attachment(document?.FileName),
        ], form => form.Optional("expiry") is not null && form.Date("expiry") is null
            ? "Дата має бути у форматі РРРР-ММ-ДД." : null);
        if (!await dialog.EditAsync(editor))
        {
            return false;
        }
        var file = editor.Field("file");
        await api.SaveDocumentAsync(trip.TripId, document?.Id, new
        {
            name = editor.Text("name"), category = editor.Text("category"), required = editor.True("required"),
            ready = editor.True("ready"), expiresOn = editor.Date("expiry"), fileName = file.Value,
            fileContent = file.FileContent, removeFile = file.RemoveFile,
        });
        return true;
    }

    private async Task DownloadAsync(bool booking, int id, string name) =>
        await dialog.SaveFileAsync(name, await api.FileAsync(trip.TripId, booking, id), CancellationToken.None);

    private async Task OpenAsync(bool booking, int id, string name) =>
        await dialog.OpenFileAsync(name, await api.FileAsync(trip.TripId, booking, id), CancellationToken.None);

    private static string RoleName(string role) => role switch
    {
        "Owner" => "Власник", "Participant" => "Учасник", "Observer" => "Спостерігач", _ => role,
    };

    private static string BookingStatus(string status) => status switch
    {
        "pending" => "Очікує", "confirmed" => "Підтверджене", "cancelled" => "Скасоване", _ => status,
    };

    private sealed record BookingContext(ApiEvent Event, ApiBooking Booking);
}
