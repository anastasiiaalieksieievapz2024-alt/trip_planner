using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TripPlanner.Avalonia.ViewModels;

namespace TripPlanner.Avalonia.Views;

public partial class EditorWindow : Window
{
    private const int MaxAttachmentBytes = 5 * 1024 * 1024;

    public EditorWindow() => InitializeComponent();

    internal EditorWindow(EditorViewModel editor) : this()
    {
        DataContext = editor;
        editor.CloseRequested += CloseWindow;
        Closed += (_, _) => editor.CloseRequested -= CloseWindow;
    }

    private void CloseWindow(bool submitted) => Close(submitted);

    private async void ChooseFile(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button { DataContext: EditorField field } || DataContext is not EditorViewModel editor)
        {
            return;
        }

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Вибрати вкладення" });
            if (files.Count == 0)
            {
                return;
            }
            var file = files[0];
            await using var stream = await file.OpenReadAsync();
            using var content = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer)) > 0)
            {
                if (content.Length + read > MaxAttachmentBytes)
                {
                    editor.Error = "Розмір вкладення має бути до 5 МБ.";
                    return;
                }
                content.Write(buffer, 0, read);
            }
            if (content.Length == 0 || file.Name.Length > 255)
            {
                editor.Error = "Виберіть непорожній файл із назвою до 255 символів.";
                return;
            }
            field.FileContent = content.ToArray();
            field.Value = file.Name;
            field.RemoveFile = false;
            editor.Error = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            editor.Error = "Не вдалося прочитати вибране вкладення.";
        }
    }

    private void RemoveFile(object? sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: EditorField field })
        {
            field.Value = null;
            field.FileContent = null;
            field.RemoveFile = true;
        }
    }
}
